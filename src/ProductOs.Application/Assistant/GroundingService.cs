using System.Text;
using ProductOs.Application.Abstractions;
using ProductOs.Domain.Common;
using ProductOs.Domain.Entities;

namespace ProductOs.Application.Assistant;

/// <summary>
/// Builds the grounding corpus from the governance-heavy registers that encode "how we decide":
/// principles, ADRs, decisions, source-of-truth, OKRs, components and lessons. Retrieval is a full
/// scan (the corpus is tiny) with light keyword ranking so the most relevant snippets lead.
/// </summary>
public sealed class GroundingService(IRegisterRepository repo, IProductOsStore store) : IGroundingService
{
    public async Task<GroundingCorpus> BuildAsync(string? question, CancellationToken ct)
    {
        var items = new List<GroundingItem>();

        foreach (var p in await LoadAsync<Principle>(ct))
        {
            items.Add(new GroundingItem
            {
                Kind = "Principle",
                Label = Truncate(p.Statement, 100),
                Reference = "principles",
                Text = Join($"Principle: {p.Statement}", p.Rationale is null ? null : $"Rationale: {p.Rationale}")
            });
        }

        foreach (var a in await LoadAsync<Adr>(ct))
        {
            items.Add(new GroundingItem
            {
                Kind = "ADR",
                Label = a.Title,
                Reference = string.IsNullOrWhiteSpace(a.Code) ? "adrs" : a.Code!,
                Text = Join(
                    $"ADR {a.Code}: {a.Title} [{a.Status}]",
                    a.Context is null ? null : $"Context: {a.Context}",
                    a.DecisionMade is null ? null : $"Decision: {a.DecisionMade}",
                    a.Consequences is null ? null : $"Consequences: {a.Consequences}")
            });
        }

        foreach (var d in await LoadAsync<Decision>(ct))
        {
            items.Add(new GroundingItem
            {
                Kind = "Decision",
                Label = d.Title,
                Reference = "decisions",
                Text = Join(
                    $"Decision {d.Code}: {d.Title} [{d.Status}, {d.Type}]",
                    d.Context is null ? null : $"Context: {d.Context}",
                    d.DecisionMade is null ? null : $"Decision: {d.DecisionMade}",
                    d.Consequences is null ? null : $"Consequences: {d.Consequences}")
            });
        }

        foreach (var s in await LoadAsync<SourceOfTruthEntry>(ct))
        {
            items.Add(new GroundingItem
            {
                Kind = "Source of Truth",
                Label = s.DataDomain,
                Reference = "source-of-truth",
                Text = Join(
                    $"Data domain '{s.DataDomain}': authoritative system = {s.AuthoritativeSystem ?? "(unset)"}",
                    string.IsNullOrWhiteSpace(s.DownstreamConsumers) ? null : $"Downstream consumers: {s.DownstreamConsumers}",
                    string.IsNullOrWhiteSpace(s.Notes) ? null : $"Notes: {s.Notes}")
            });
        }

        foreach (var o in await store.ObjectivesWithKeyResultsAsync(ct))
        {
            var krs = o.KeyResults.Count == 0
                ? null
                : "Key results: " + string.Join("; ", o.KeyResults.Select(k => k.Description));
            items.Add(new GroundingItem
            {
                Kind = "OKR",
                Label = o.Title,
                Reference = "objectives",
                Text = Join(
                    $"Objective: {o.Title} [{o.Status}]{(string.IsNullOrWhiteSpace(o.Timeframe) ? "" : $" ({o.Timeframe})")}",
                    o.Description, krs)
            });
        }

        foreach (var c in await LoadAsync<Component>(ct))
        {
            items.Add(new GroundingItem
            {
                Kind = "Component",
                Label = c.Name,
                Reference = "components",
                Text = Join(
                    $"Component {c.Name} [{c.Status ?? "status unset"}]",
                    c.Stack is null ? null : $"Stack: {c.Stack}",
                    c.ModernizationStage is null ? null : $"Modernization stage: {c.ModernizationStage}",
                    c.Description)
            });
        }

        foreach (var l in await LoadAsync<Lesson>(ct))
        {
            items.Add(new GroundingItem
            {
                Kind = "Lesson",
                Label = l.Title,
                Reference = "lessons",
                Text = Join(
                    $"Lesson: {l.Title} [{l.Status}]",
                    l.WhatHappened is null ? null : $"What happened: {l.WhatHappened}",
                    l.Action is null ? null : $"Action: {l.Action}")
            });
        }

        var ranked = Rank(items, question);
        return new GroundingCorpus { Items = ranked };
    }

    private async Task<List<T>> LoadAsync<T>(CancellationToken ct) where T : BaseEntity
    {
        var rows = await repo.AllAsync(typeof(T), includeDeleted: false, ct);
        return rows.Cast<T>().ToList();
    }

    /// <summary>
    /// Lightweight keyword ranking: items sharing more words with the question sort first. Principles
    /// always stay in the mix (they are the "how we decide" backbone). No external dependency.
    /// </summary>
    private static IReadOnlyList<GroundingItem> Rank(List<GroundingItem> items, string? question)
    {
        if (string.IsNullOrWhiteSpace(question)) return items;

        var terms = Tokenize(question);
        if (terms.Count == 0) return items;

        return items
            .Select(i => new { Item = i, Score = Score(i, terms) })
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.Item.Kind == "Principle" ? 0 : 1)
            .Select(x => x.Item)
            .ToList();
    }

    private static int Score(GroundingItem item, HashSet<string> terms)
    {
        var haystack = Tokenize($"{item.Label} {item.Text}");
        var overlap = haystack.Count(terms.Contains);
        // Principles get a small floor so they're never dropped from context.
        return item.Kind == "Principle" ? overlap + 1 : overlap;
    }

    private static HashSet<string> Tokenize(string text)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var raw in text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            var token = new string(raw.Where(char.IsLetterOrDigit).ToArray());
            if (token.Length >= 3) set.Add(token);
        }
        return set;
    }

    private static string Join(params string?[] parts) =>
        string.Join(" ", parts.Where(p => !string.IsNullOrWhiteSpace(p)));

    private static string Truncate(string value, int max) =>
        value.Length <= max ? value : value[..max] + "…";
}
