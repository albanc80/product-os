using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProductOs.Api.Auth;
using ProductOs.Application.Assistant;

namespace ProductOs.Api.Controllers;

/// <summary>
/// The agentic layer (§5): grounded, read-only "Ask the Product OS" Q&A plus the rule-based
/// consistency linter. Everything here is advisory and human-in-the-loop — no autonomous edits.
/// The assistant degrades gracefully: when no model is configured, <c>status</c> reports that and
/// <c>ask</c> returns a clear message, while <c>lint</c> keeps working fully offline.
/// </summary>
[ApiController]
[Route("api/assistant")]
[Authorize(Policy = AuthConstants.Policies.Read)]
public sealed class AssistantController(
    IProductOsAssistant assistant,
    IConsistencyLinter linter) : ControllerBase
{
    /// <summary>Reports whether the AI assistant is wired to a live model (drives the UI banner).</summary>
    [HttpGet("status")]
    public ActionResult<AssistantStatus> Status() => Ok(assistant.Status);

    /// <summary>Answers a question grounded strictly on the ProductOS corpus, with citations.</summary>
    [HttpPost("ask")]
    public async Task<ActionResult<AssistantAnswer>> Ask([FromBody] AskRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request?.Question) || request.Question.Length > 4000)
            return ValidationProblem("Enter a question between 1 and 4000 characters.");

        var overrides = (request.Temperature is null && request.MaxOutputTokens is null)
            ? null
            : new AskOverrides { Temperature = request.Temperature, MaxOutputTokens = request.MaxOutputTokens };

        return Ok(await assistant.AskAsync(request.Question, overrides, ct));
    }

    /// <summary>Runs the offline consistency linter (broken OKR links, bus-factor ownership, 2nd source of truth, …).</summary>
    [HttpGet("lint")]
    public async Task<ActionResult<IReadOnlyList<LintFinding>>> Lint(CancellationToken ct) =>
        Ok(await linter.LintAsync(ct));
}

/// <summary>
/// Request body for <c>POST /api/assistant/ask</c>. Temperature/MaxOutputTokens are optional client
/// tuning (from the Settings surface); when omitted the server defaults apply. Values are clamped
/// server-side. Model endpoint/deployment/key are never accepted here — they stay server secrets.
/// </summary>
public sealed record AskRequest(string Question, float? Temperature = null, int? MaxOutputTokens = null);
