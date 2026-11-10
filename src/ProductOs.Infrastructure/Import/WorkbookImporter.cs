using System.Globalization;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ProductOs.Application.Import;
using ProductOs.Domain.Common;
using ProductOs.Domain.Entities;
using ProductOs.Infrastructure.Persistence;

namespace ProductOs.Infrastructure.Import;

/// <summary>
/// ClosedXML-based importer that reads a Product OS workbook and upserts every sheet
/// into the register model (§4, §9). Design goals:
/// <list type="bullet">
///   <item>Idempotent — natural-key upsert per register, so re-importing yields updates, not dupes.</item>
///   <item>Marker-preserving — <c>[assign]/[confirm]/[set]</c> tokens in owner cells leave the FK
///   null (lighting a <c>MissingRequired</c> gap) while free-text notes keep their raw markers
///   (lighting <c>OpenMarker</c> gaps). The workbook's own open items become the live backlog.</item>
///   <item>Roster-building — real names in owner/SME cells become <see cref="Person"/> rows.</item>
/// </list>
/// The importer never invents data: absent values (e.g. emails, which the workbook does not carry)
/// stay null for later directory resolution.
/// </summary>
public sealed class WorkbookImporter(ProductOsDbContext db, ILogger<WorkbookImporter> logger) : IWorkbookImporter
{
    private ImportReport _report = new();
    private Dictionary<string, Person> _people = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, Component> _componentsByName = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Objective> _objectivesByCode = new(StringComparer.OrdinalIgnoreCase);

    public async Task<ImportReport> ImportAsync(Stream workbook, CancellationToken ct = default)
    {
        _report = new ImportReport();
        _objectivesByCode.Clear();
        _people = (await db.People.ToListAsync(ct))
            .GroupBy(p => NameKey(p.DisplayName))
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        using var wb = new XLWorkbook(workbook);

        // Order matters: components + objectives are referenced by later sheets' cross-links.
        await ImportOwnershipAsync(wb, ct);
        await ImportSourceOfTruthAsync(wb, ct);
        await ImportOkrsAsync(wb, ct);
        await ImportOpportunitiesAsync(wb, ct);
        await ImportReferenceCustomersAsync(wb, ct);
        await ImportRoadmapAsync(wb, ct);
        await ImportDecisionsAsync(wb, ct);
        await ImportDoDAsync(wb, ct);
        await ImportLessonsAsync(wb, ct);
        await ImportAdrsAsync(wb, ct);

        await db.SaveChangesAsync(ct);
        _report.CompletedAt = DateTimeOffset.UtcNow;
        logger.LogInformation(
            "Workbook import complete: {Ins} inserted, {Upd} updated, {Skip} skipped, {People} people created.",
            _report.TotalInserted, _report.TotalUpdated, _report.TotalSkipped, _report.PeopleCreated);
        return _report;
    }

    // ---------------------------------------------------------------- sheet importers

    private async Task ImportOwnershipAsync(XLWorkbook wb, CancellationToken ct)
    {
        var s = OpenSheet(wb, "Ownership RACI", "Ownership");
        if (s is null) { Missing("Ownership RACI"); return; }

        var compRes = _report.ForSheet("Ownership RACI", "components");
        var ownRes = _report.ForSheet("Ownership RACI", "ownership");
        _componentsByName = Index(await db.Components.ToListAsync(ct), c => c.Name);
        var ownIndex = Index(await db.Ownership.ToListAsync(ct), o => o.Area);

        var inRoster = false;
        for (var r = s.HeaderRow + 1; r <= s.LastRow; r++)
        {
            var name = Cell(s, r, "component / capability", "component");

            // The Ownership sheet embeds a "Team roster" sub-table below the RACI matrix.
            // From that separator onward the rows list *people*, not components: harvest them
            // into the directory (with the emails the main matrix lacks) but never mint a
            // component/ownership row for a person.
            if (!inRoster && !IsBlank(name) && Norm(name!).Contains("teamroster"))
            {
                inRoster = true;
                compRes.Skipped++; ownRes.Skipped++;
                continue;
            }
            if (inRoster)
            {
                compRes.Skipped++; ownRes.Skipped++;
                if (IsBlank(name) || IsAddPlaceholder(name) || Norm(name!) == "name") continue;
                var rosterPerson = GetOrCreatePerson(name!.Trim(), null);
                var rosterEmail = FindEmail(s, r);
                if (rosterEmail is not null && string.IsNullOrWhiteSpace(rosterPerson.Email))
                    rosterPerson.Email = Trunc(rosterEmail, 256);
                continue;
            }

            if (IsBlank(name) || IsAddPlaceholder(name)) { compRes.Skipped++; ownRes.Skipped++; continue; }
            name = name!.Trim();

            var today = Cell(s, r, "today's accountable", "todays accountable");
            var notes = Cell(s, r, "notes");
            var primary = Cell(s, r, "primary (responsible)", "primary");
            var backup = Cell(s, r, "backup");
            var consulted = Cell(s, r, "sme / consulted", "sme consulted", "consulted");
            var informed = Cell(s, r, "informed");

            // Component (the product being tracked). Accountable owner is the *delegation target*
            // An [assign] marker becomes an ownership gap. Current
            // reality is preserved in the description so nothing is lost.
            var newComp = !_componentsByName.TryGetValue(name, out var comp);
            comp ??= new Component { Name = Trunc(name, 200)! };
            comp.Description = Compose(
                IsBlank(today) ? null : $"Today's accountable: {today}.",
                notes);
            comp.OwnerId = ResolveOwnerId(Cell(s, r, "target owner (delegate to)", "target owner"), name);
            comp.BackupOwnerId = ResolveOwnerId(backup, name);
            if (newComp) { db.Components.Add(comp); _componentsByName[name] = comp; compRes.Inserted++; }
            else compRes.Updated++;

            // Ownership (RACI-lite) row for the same area.
            var newOwn = !ownIndex.TryGetValue(name, out var own);
            own ??= new OwnershipAssignment { Area = Trunc(name, 200)! };
            own.ComponentId = comp.Id;
            own.PrimaryOwnerId = ResolveOwnerId(primary, name);
            own.BackupOwnerId = ResolveOwnerId(backup, name);
            own.Consulted = consulted;   // raw — markers preserved for the Gaps view
            own.Informed = informed;
            own.Cadence = "Quarterly";   // operating rhythm: RACI reviewed quarterly (plan §4.7)
            if (newOwn) { db.Ownership.Add(own); ownIndex[name] = own; ownRes.Inserted++; }
            else ownRes.Updated++;

            // Enrich the people directory with everyone named in this row.
            ExtractRoster(today, name);
            ExtractRoster(consulted, name);
            ExtractRoster(informed, name);
        }
    }

    private async Task ImportSourceOfTruthAsync(XLWorkbook wb, CancellationToken ct)
    {
        var s = OpenSheet(wb, "Source-of-Truth", "Source of Truth");
        if (s is null) { Missing("Source-of-Truth"); return; }

        var res = _report.ForSheet("Source-of-Truth", "source-of-truth");
        var idx = Index(await db.SourceOfTruth.ToListAsync(ct), e => e.DataDomain);

        for (var r = s.HeaderRow + 1; r <= s.LastRow; r++)
        {
            var domain = Cell(s, r, "data domain / entity", "data domain");
            if (IsBlank(domain) || IsAddPlaceholder(domain)) { res.Skipped++; continue; }
            domain = domain!.Trim();

            var system = Cell(s, r, "system of record (authoritative)", "system of record");
            var store = Cell(s, r, "store / tech");
            var access = Cell(s, r, "access method");
            var rule = Cell(s, r, "rule / notes", "notes");

            var isNew = !idx.TryGetValue(domain, out var sot);
            sot ??= new SourceOfTruthEntry { DataDomain = Trunc(domain, 200)! };
            sot.AuthoritativeSystem = Trunc(ValueOrNullIfMarker(system), 200);
            sot.SystemOfRecordComponentId = MatchComponentId(system);
            sot.DownstreamConsumers = Cell(s, r, "downstream consumers");
            sot.OwnerId = ResolveOwnerId(Cell(s, r, "owner (team)", "owner"), domain);
            sot.Notes = Compose(
                IsBlank(store) ? null : $"Store: {store}.",
                IsBlank(access) ? null : $"Access: {access}.",
                rule);
            if (isNew) { db.SourceOfTruth.Add(sot); idx[domain] = sot; res.Inserted++; }
            else res.Updated++;
        }
    }

    private async Task ImportOkrsAsync(XLWorkbook wb, CancellationToken ct)
    {
        var s = OpenSheet(wb, "OKRs");
        if (s is null) { Missing("OKRs"); return; }

        var res = _report.ForSheet("OKRs", "objectives");
        var objIndex = Index(await db.Objectives.ToListAsync(ct), o => o.Title);
        var krList = await db.KeyResults.ToListAsync(ct);
        var krCount = 0;

        for (var r = s.HeaderRow + 1; r <= s.LastRow; r++)
        {
            var objText = Cell(s, r, "objective");
            if (IsBlank(objText) || IsAddPlaceholder(objText)) { res.Skipped++; continue; }
            var title = Trunc(objText!.Trim(), 300)!;

            var newObj = !objIndex.TryGetValue(title, out var obj);
            obj ??= new Objective { Title = title };
            var tf = ValueOrNullIfMarker(Cell(s, r, "timeframe"));
            if (!IsBlank(tf)) obj.Timeframe = Trunc(tf, 60);
            obj.OwnerId ??= ResolveOwnerId(Cell(s, r, "owner"), title);
            obj.Status = MapOkr(Cell(s, r, "status"));
            if (newObj) { db.Objectives.Add(obj); objIndex[title] = obj; res.Inserted++; }
            else res.Updated++;

            var code = Regex.Match(title, @"\bO(\d+)\b", RegexOptions.IgnoreCase);
            if (code.Success) _objectivesByCode["o" + code.Groups[1].Value] = obj;

            var krDesc = Cell(s, r, "key result (measurable)", "key result");
            if (IsBlank(krDesc)) continue;
            var kr = krList.FirstOrDefault(k => k.ObjectiveId == obj.Id && NameKey(k.Description) == NameKey(krDesc!));
            var newKr = kr is null;
            kr ??= new KeyResult { ObjectiveId = obj.Id, Description = Trunc(krDesc!.Trim(), 400)! };
            kr.Baseline = Trunc(ValueOrNullIfMarker(Cell(s, r, "baseline")), 120);
            kr.Target = Trunc(ValueOrNullIfMarker(Cell(s, r, "target")), 120);
            kr.LinkedOutcome = Trunc(ValueOrNullIfMarker(Cell(s, r, "linked outcome")), 200);
            kr.OwnerId = ResolveOwnerId(Cell(s, r, "owner"), title);
            kr.Status = MapOkr(Cell(s, r, "status"));
            if (newKr) { db.KeyResults.Add(kr); krList.Add(kr); krCount++; }
        }

        if (krCount > 0) _report.Warnings.Add($"OKRs: {krCount} key result(s) imported under their objectives.");
    }

    private async Task ImportOpportunitiesAsync(XLWorkbook wb, CancellationToken ct)
    {
        var s = OpenSheet(wb, "Opportunity Assessments", "Opportunities");
        if (s is null) { Missing("Opportunity Assessments"); return; }

        var res = _report.ForSheet("Opportunity Assessments", "opportunities");
        var idx = Index(await db.Opportunities.ToListAsync(ct), o => o.Title);

        for (var r = s.HeaderRow + 1; r <= s.LastRow; r++)
        {
            var title = Cell(s, r, "initiative");
            if (IsBlank(title) || IsAddPlaceholder(title)) { res.Skipped++; continue; }
            title = Trunc(title!.Trim(), 300)!;

            var businessObj = Cell(s, r, "1) business objective", "business objective");
            var metric = Cell(s, r, "2) success metric (kr)", "success metric");

            var isNew = !idx.TryGetValue(title, out var opp);
            opp ??= new OpportunityAssessment { Title = title };
            opp.ProblemStatement = ValueOrNullIfMarker(Cell(s, r, "3) customer problem", "customer problem"));
            opp.WhyUsWhyNow = ValueOrNullIfMarker(businessObj);
            opp.HowWeWin = ValueOrNullIfMarker(metric);
            opp.WhatHasToBeTrue = ValueOrNullIfMarker(Cell(s, r, "4) target market", "target market"));
            opp.Decision = MapOppDecision(Cell(s, r, "decision"));
            opp.OwnerId = ResolveOwnerId(Cell(s, r, "owner"), title);
            opp.ObjectiveId = LinkObjective(businessObj, metric, title);
            if (isNew) { db.Opportunities.Add(opp); idx[title] = opp; res.Inserted++; }
            else res.Updated++;
        }

        _report.Warnings.Add(
            "Opportunity 4-question columns mapped approximately: customer-problem->Q1, business-objective->Q2, success-metric->Q3, target-market->Q4.");
    }

    private async Task ImportReferenceCustomersAsync(XLWorkbook wb, CancellationToken ct)
    {
        var s = OpenSheet(wb, "Reference Customers");
        if (s is null) { Missing("Reference Customers"); return; }

        var res = _report.ForSheet("Reference Customers", "reference-customers");
        var idx = Index(await db.ReferenceCustomers.ToListAsync(ct), e => e.Name ?? SlotOf(e.Notes));

        for (var r = s.HeaderRow + 1; r <= s.LastRow; r++)
        {
            var raw = Cell(s, r, "customer");
            if (IsBlank(raw)) { res.Skipped++; continue; }
            raw = raw!.Trim();
            var name = CleanName(raw);                 // null for an "[identify #N]" open slot
            var key = name ?? raw;

            var statusPhrase = Cell(s, r, "status");
            var whatTest = Cell(s, r, "what they test");
            var advocate = Cell(s, r, "advocate-ready?", "advocate ready");
            var notes = Cell(s, r, "notes");

            var isNew = !idx.TryGetValue(key, out var rc);
            rc ??= new ReferenceCustomer();
            rc.Name = Trunc(name, 200);
            rc.Segment = Trunc(ValueOrNullIfMarker(Cell(s, r, "market / segment")), 200);
            rc.Status = MapRefStatus(statusPhrase);
            rc.ProductFocus = Trunc(ValueOrNullIfMarker(whatTest), 200);
            rc.OwnerId = ResolveOwnerId(Cell(s, r, "primary contact"), name ?? raw);
            rc.Notes = Compose(
                name is null ? $"Slot: {raw}." : null,      // keeps the [identify #N] marker as the stable key
                IsBlank(statusPhrase) ? null : $"Status: {statusPhrase}.",
                IsBlank(advocate) ? null : $"Advocate-ready: {advocate}.",
                notes);
            if (isNew) { db.ReferenceCustomers.Add(rc); idx[key] = rc; res.Inserted++; }
            else res.Updated++;
        }
    }

    private async Task ImportRoadmapAsync(XLWorkbook wb, CancellationToken ct)
    {
        var s = OpenSheet(wb, "Product Roadmap", "Roadmap");
        if (s is null) { Missing("Product Roadmap"); return; }

        var res = _report.ForSheet("Product Roadmap", "roadmap-items");
        var idx = Index(await db.RoadmapItems.ToListAsync(ct), i => i.Title);
        var order = 0;

        for (var r = s.HeaderRow + 1; r <= s.LastRow; r++)
        {
            var title = Cell(s, r, "business problem / outcome", "business problem");
            if (IsBlank(title) || IsAddPlaceholder(title)) { res.Skipped++; continue; }
            title = Trunc(title!.Trim(), 300)!;

            var isNew = !idx.TryGetValue(title, out var item);
            item ??= new RoadmapItem { Title = title };
            item.Outcome = Cell(s, r, "why it matters");
            item.Horizon = MapHorizon(Cell(s, r, "now / next / later", "now next later", "horizon"));
            item.ObjectiveId = LinkObjectiveByCode(Cell(s, r, "linked okr"));
            item.OwnerId = ResolveOwnerId(Cell(s, r, "owner"), title);
            item.SortOrder = order++;
            if (isNew) { db.RoadmapItems.Add(item); idx[title] = item; res.Inserted++; }
            else res.Updated++;
        }
    }

    private async Task ImportDecisionsAsync(XLWorkbook wb, CancellationToken ct)
    {
        var s = OpenSheet(wb, "Decision Log", "Decisions");
        if (s is null) { Missing("Decision Log"); return; }

        var res = _report.ForSheet("Decision Log", "decisions");
        var idx = Index(await db.Decisions.ToListAsync(ct), d => d.Code);

        for (var r = s.HeaderRow + 1; r <= s.LastRow; r++)
        {
            var code = Cell(s, r, "id");
            var title = Cell(s, r, "decision");
            if (IsAddPlaceholder(code) || IsBlank(title) || IsAddPlaceholder(title)) { res.Skipped++; continue; }
            code = code!.Trim();

            var isNew = !idx.TryGetValue(code, out var dec);
            dec ??= new Decision { Code = Trunc(code, 40) };
            dec.Title = Trunc(title!.Trim(), 300)!;
            dec.Type = MapDecisionType(Cell(s, r, "type"));
            dec.Context = Compose(Cell(s, r, "context"), OptionsSuffix(Cell(s, r, "options considered")));
            dec.DecisionMade = ValueOrNullIfMarker(Cell(s, r, "decision & rationale", "decision rationale"));
            dec.Consequences = Cell(s, r, "impact");
            dec.Status = MapDecisionStatus(Cell(s, r, "status"));
            dec.DecidedById = ResolveOwnerId(Cell(s, r, "decider"), dec.Title);
            dec.DecidedOn = ParseDate(Cell(s, r, "date"));
            if (isNew) { db.Decisions.Add(dec); idx[code] = dec; res.Inserted++; }
            else res.Updated++;
        }
    }

    private async Task ImportDoDAsync(XLWorkbook wb, CancellationToken ct)
    {
        var s = OpenSheet(wb, "Definition of Done", "DoD");
        if (s is null) { Missing("Definition of Done"); return; }

        var res = _report.ForSheet("Definition of Done", "dod-criteria");
        var idx = Index(await db.DoDCriteria.ToListAsync(ct), c => c.Criterion);
        var order = 0;

        for (var r = s.HeaderRow + 1; r <= s.LastRow; r++)
        {
            var crit = Cell(s, r, "criterion");
            if (IsBlank(crit) || IsAddPlaceholder(crit)) { res.Skipped++; continue; }
            crit = Trunc(crit!.Trim(), 300)!;

            var appliesTo = Cell(s, r, "applies to");
            var isNew = !idx.TryGetValue(crit, out var dod);
            dod ??= new DoDCriterion { Criterion = crit };
            dod.Category = Trunc(Cell(s, r, "category"), 120);
            dod.Guidance = Compose(IsBlank(appliesTo) ? null : $"Applies to: {appliesTo}.", Cell(s, r, "notes"));
            dod.IsMandatory = true;
            dod.SortOrder = order++;
            if (isNew) { db.DoDCriteria.Add(dod); idx[crit] = dod; res.Inserted++; }
            else res.Updated++;
        }
    }

    private async Task ImportLessonsAsync(XLWorkbook wb, CancellationToken ct)
    {
        var s = OpenSheet(wb, "Lessons Learned", "Lessons");
        if (s is null) { Missing("Lessons Learned"); return; }

        var res = _report.ForSheet("Lessons Learned", "lessons");
        var idx = Index(await db.Lessons.ToListAsync(ct), l => l.Title);

        for (var r = s.HeaderRow + 1; r <= s.LastRow; r++)
        {
            var title = Cell(s, r, "initiative / event", "initiative event", "initiative");
            if (IsBlank(title) || IsAddPlaceholder(title)) { res.Skipped++; continue; }
            title = Trunc(title!.Trim(), 300)!;

            var well = Cell(s, r, "what went well");
            var root = Cell(s, r, "root cause");
            var isNew = !idx.TryGetValue(title, out var lesson);
            lesson ??= new Lesson { Title = title };
            lesson.Context = Compose(
                IsBlank(well) ? null : $"Went well: {well}.",
                IsBlank(root) ? null : $"Root cause: {root}.");
            lesson.WhatHappened = Cell(s, r, "what went wrong");
            lesson.Action = ValueOrNullIfMarker(Cell(s, r, "action / change", "action change", "action"));
            lesson.Status = MapLessonStatus(Cell(s, r, "status"));
            lesson.OwnerId = ResolveOwnerId(Cell(s, r, "owner"), title);
            if (isNew) { db.Lessons.Add(lesson); idx[title] = lesson; res.Inserted++; }
            else res.Updated++;
        }
    }

    private async Task ImportAdrsAsync(XLWorkbook wb, CancellationToken ct)
    {
        var s = OpenSheet(wb, "ADR Log", "ADRs");
        if (s is null) { Missing("ADR Log"); return; }

        var res = _report.ForSheet("ADR Log", "adrs");
        var idx = Index(await db.Adrs.ToListAsync(ct), a => a.Code);

        for (var r = s.HeaderRow + 1; r <= s.LastRow; r++)
        {
            var code = Cell(s, r, "adr id", "id");
            var title = Cell(s, r, "title");
            if (IsAddPlaceholder(code) || IsBlank(title) || IsAddPlaceholder(title)) { res.Skipped++; continue; }
            code = code!.Trim();

            var isNew = !idx.TryGetValue(code, out var adr);
            adr ??= new Adr { Code = Trunc(code, 40) };
            adr.Title = Trunc(title!.Trim(), 300)!;
            adr.Status = MapAdrStatus(Cell(s, r, "status"));
            adr.Context = Compose(Cell(s, r, "context / problem", "context"), OptionsSuffix(Cell(s, r, "options considered")));
            adr.DecisionMade = ValueOrNullIfMarker(Cell(s, r, "decision"));
            adr.Consequences = Cell(s, r, "consequences / trade-offs", "consequences");
            adr.DecidedOn = ParseDate(Cell(s, r, "date"));
            adr.OwnerId = ResolveOwnerId(Cell(s, r, "owner"), adr.Title);
            if (isNew) { db.Adrs.Add(adr); idx[code] = adr; res.Inserted++; }
            else res.Updated++;
        }

        _report.Warnings.Add("ADR 'Related' self-links are not imported yet (typed cross-links deferred to a later pass).");
    }

    // ---------------------------------------------------------------- people / linking

    private Person GetOrCreatePerson(string name, string? area)
    {
        var key = NameKey(name);
        if (_people.TryGetValue(key, out var existing))
        {
            if (string.IsNullOrWhiteSpace(existing.SuggestedArea) && !string.IsNullOrWhiteSpace(area))
                existing.SuggestedArea = Trunc(area, 400);
            return existing;
        }
        var person = new Person { DisplayName = Trunc(name.Trim(), 200)!, SuggestedArea = Trunc(area, 400) };
        db.People.Add(person);
        _people[key] = person;
        _report.PeopleCreated++;
        return person;
    }

    /// <summary>Resolves a single owner cell to a person id, or null (noting the marker) when it is unassigned.</summary>
    private Guid? ResolveOwnerId(string? cell, string? area)
    {
        if (IsBlank(cell)) return null;
        var clean = CleanName(cell);
        if (clean is null) { _report.NoteUnresolvedOwner(cell!.Trim()); return null; }
        var first = clean.Split(',', ';', '/')[0].Trim();
        if (first.Length == 0) { _report.NoteUnresolvedOwner(cell!.Trim()); return null; }
        return GetOrCreatePerson(first, area).Id;
    }

    /// <summary>Adds every real name in a free-text (SME / Informed) cell to the roster without setting an FK.</summary>
    private void ExtractRoster(string? cell, string? area)
    {
        var clean = CleanName(cell);
        if (clean is null) return;
        foreach (var raw in clean.Split(',', ';', '/'))
        {
            var candidate = raw.Trim();
            if (candidate.Length >= 3 && candidate.Any(char.IsLetter))
                GetOrCreatePerson(candidate, area);
        }
    }

    private Guid? MatchComponentId(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var t = Norm(text);
        if (t.Length < 4) return null;
        foreach (var c in _componentsByName.Values)
        {
            var cn = Norm(c.Name);
            if (cn.Length >= 4 && (t.Contains(cn) || cn.Contains(t))) return c.Id;
        }
        return null;
    }

    private Guid? LinkObjectiveByCode(string? cell)
    {
        if (IsBlank(cell)) return null;
        var m = Regex.Match(cell!, @"O\s*(\d+)", RegexOptions.IgnoreCase);
        return m.Success && _objectivesByCode.TryGetValue("o" + m.Groups[1].Value, out var o) ? o.Id : null;
    }

    private Guid? LinkObjective(string? a, string? b, string? c)
    {
        foreach (var text in new[] { a, b, c })
        {
            var id = LinkObjectiveByCode(text);
            if (id is not null) return id;
        }
        return null;
    }

    // ---------------------------------------------------------------- worksheet plumbing

    private sealed record SheetCtx(IXLWorksheet Ws, Dictionary<string, int> Headers, int HeaderRow, int LastRow);

    private static SheetCtx? OpenSheet(XLWorkbook wb, params string[] names)
    {
        IXLWorksheet? ws = null;
        foreach (var n in names)
            if (wb.Worksheets.TryGetWorksheet(n, out ws)) break;
        if (ws is null) return null;

        var headerRow = FindHeaderRow(ws);
        var headers = new Dictionary<string, int>();
        foreach (var cell in ws.Row(headerRow).CellsUsed())
        {
            var norm = Norm(cell.GetString());
            if (norm.Length > 0 && !headers.ContainsKey(norm)) headers[norm] = cell.Address.ColumnNumber;
        }
        var last = ws.LastRowUsed()?.RowNumber() ?? headerRow;
        return new SheetCtx(ws, headers, headerRow, last);
    }

    private static int FindHeaderRow(IXLWorksheet ws)
    {
        int best = 4, bestCount = 1;
        for (var r = 1; r <= 8; r++)
        {
            var count = ws.Row(r).CellsUsed().Count();
            if (count > bestCount) { bestCount = count; best = r; }
        }
        return best;
    }

    private static string? Cell(SheetCtx s, int row, params string[] aliases)
    {
        foreach (var alias in aliases)
            if (s.Headers.TryGetValue(Norm(alias), out var col))
                return Clean(s.Ws.Cell(row, col).GetString());

        foreach (var alias in aliases)
        {
            var key = Norm(alias);
            foreach (var kv in s.Headers)
                if (kv.Key.Contains(key) || key.Contains(kv.Key))
                    return Clean(s.Ws.Cell(row, kv.Value).GetString());
        }
        return null;
    }

    private static readonly Regex EmailRx =
        new(@"[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+\.[A-Za-z]{2,}", RegexOptions.Compiled);

    /// <summary>Returns the first email-looking token anywhere in the row, or null.</summary>
    private static string? FindEmail(SheetCtx s, int row)
    {
        foreach (var cell in s.Ws.Row(row).CellsUsed())
        {
            var m = EmailRx.Match(cell.GetString());
            if (m.Success) return m.Value;
        }
        return null;
    }

    private void Missing(string sheet) => _report.Warnings.Add($"Sheet '{sheet}' not found in workbook; skipped.");

    private static Dictionary<string, T> Index<T>(IEnumerable<T> items, Func<T, string?> key)
    {
        var d = new Dictionary<string, T>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in items)
        {
            var k = key(item);
            if (!string.IsNullOrWhiteSpace(k)) d[k!.Trim()] = item;
        }
        return d;
    }

    // ---------------------------------------------------------------- string / value helpers

    private static readonly Regex MarkerRx = new(@"\[[^\]\r\n]{1,80}\]", RegexOptions.Compiled);
    private static readonly Regex SlotRx = new(@"\[identify\s*#?\d+\]", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static string Norm(string s) => new(s.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    private static string NameKey(string s) => Regex.Replace(s.Trim().ToLowerInvariant(), @"\s+", " ");

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private static bool IsBlank(string? s) => string.IsNullOrWhiteSpace(s) || s.Trim() == "-";

    private static bool IsPureMarker(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return false;
        var t = s.Trim();
        return t.Length >= 2 && t[0] == '[' && t[^1] == ']' && t.IndexOf('[', 1) < 0;
    }

    /// <summary>A blank / template row key we skip entirely (e.g. "[add initiative]", "DL-0__").</summary>
    private static bool IsAddPlaceholder(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return true;
        var t = s.Trim().ToLowerInvariant();
        return t.Contains("[add ") || Regex.IsMatch(t, @"^(dl|adr)-0[_x]+$");
    }

    /// <summary>Strips <c>[confirm]/[assign]</c> markers and returns a clean human name, or null if only a marker remained.</summary>
    private static string? CleanName(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        var noMarkers = MarkerRx.Replace(s, " ");
        noMarkers = Regex.Replace(noMarkers, @"\s+", " ").Trim().Trim(',', ';', '/').Trim();
        return string.IsNullOrWhiteSpace(noMarkers) ? null : noMarkers;
    }

    /// <summary>For [Gap] scalar fields: null when the cell is only a marker, so the MissingRequired gap fires.</summary>
    private static string? ValueOrNullIfMarker(string? s) => IsBlank(s) || IsPureMarker(s) ? null : s!.Trim();

    private static string? SlotOf(string? notes)
    {
        if (string.IsNullOrWhiteSpace(notes)) return null;
        var m = SlotRx.Match(notes);
        return m.Success ? m.Value : null;
    }

    private static string? Compose(params string?[] parts)
    {
        var kept = parts.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p!.Trim());
        var joined = string.Join(" ", kept);
        return string.IsNullOrWhiteSpace(joined) ? null : joined;
    }

    private static string? OptionsSuffix(string? options) =>
        IsBlank(options) ? null : $"Options considered: {options!.Trim()}";

    private static string? Trunc(string? s, int max) =>
        s is null ? null : s.Length <= max ? s : s[..max];

    private static DateTimeOffset? ParseDate(string? s)
    {
        if (IsBlank(s) || IsPureMarker(s)) return null;
        var t = s!.Trim();
        if (Regex.IsMatch(t, @"^\d{4}$"))
            return new DateTimeOffset(int.Parse(t), 1, 1, 0, 0, 0, TimeSpan.Zero);
        if (Regex.IsMatch(t, @"^\d{4}-\d{1,2}$"))
        {
            var p = t.Split('-');
            return new DateTimeOffset(int.Parse(p[0]), int.Parse(p[1]), 1, 0, 0, 0, TimeSpan.Zero);
        }
        return DateTimeOffset.TryParse(t, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var dto)
            ? dto : null;
    }

    // ---------------------------------------------------------------- enum mappers

    private static T MapKw<T>(string? s, T fallback, params (string kw, T val)[] map)
    {
        if (string.IsNullOrWhiteSpace(s)) return fallback;
        var t = s.ToLowerInvariant();
        foreach (var (kw, val) in map)
            if (t.Contains(kw)) return val;
        return fallback;
    }

    private static OkrStatus MapOkr(string? s) => MapKw(s, OkrStatus.NotStarted,
        ("not started", OkrStatus.NotStarted), ("on track", OkrStatus.OnTrack), ("at risk", OkrStatus.AtRisk),
        ("done", OkrStatus.Done), ("planned", OkrStatus.Planned), ("plan", OkrStatus.Planned),
        ("in progress", OkrStatus.InProgress), ("progress", OkrStatus.InProgress));

    private static DecisionStatus MapDecisionStatus(string? s) => MapKw(s, DecisionStatus.Proposed,
        ("supersed", DecisionStatus.Superseded), ("accept", DecisionStatus.Accepted), ("reject", DecisionStatus.Rejected));

    private static AdrStatus MapAdrStatus(string? s) => MapKw(s, AdrStatus.Proposed,
        ("supersed", AdrStatus.Superseded), ("accept", AdrStatus.Accepted));

    private static DecisionType MapDecisionType(string? s) => MapKw(s, DecisionType.Scope,
        ("timeline", DecisionType.Timeline), ("scope", DecisionType.Scope), ("quality", DecisionType.Quality),
        ("cost", DecisionType.Cost), ("vendor", DecisionType.Vendor), ("process", DecisionType.Process));

    private static OpportunityDecision MapOppDecision(string? s) => MapKw(s, OpportunityDecision.Assess,
        ("pursu", OpportunityDecision.Pursue), ("kill", OpportunityDecision.Kill), ("park", OpportunityDecision.Park),
        ("plan", OpportunityDecision.Pursue), ("assess", OpportunityDecision.Assess));

    private static ReferenceCustomerStatus MapRefStatus(string? s) => MapKw(s, ReferenceCustomerStatus.Target,
        ("advoc", ReferenceCustomerStatus.Advocate), ("uat", ReferenceCustomerStatus.Testing),
        ("test", ReferenceCustomerStatus.Testing), ("migration", ReferenceCustomerStatus.Testing),
        ("parallel", ReferenceCustomerStatus.Testing), ("engage", ReferenceCustomerStatus.Engaged),
        ("production", ReferenceCustomerStatus.Advocate), ("target", ReferenceCustomerStatus.Target));

    private static Horizon MapHorizon(string? s) => MapKw(s, Horizon.Next,
        ("now", Horizon.Now), ("next", Horizon.Next), ("later", Horizon.Later));

    private static LessonStatus MapLessonStatus(string? s) => MapKw(s, LessonStatus.Open,
        ("in progress", LessonStatus.InProgress), ("progress", LessonStatus.InProgress),
        ("action", LessonStatus.Actioned), ("closed", LessonStatus.Closed), ("open", LessonStatus.Open));
}
