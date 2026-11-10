namespace ProductOs.Application.Assistant;

/// <summary>
/// Grounded, read-only "Ask the Product OS" assistant (§5.5 feature #1). Implementations live in
/// Infrastructure: a Foundry/Azure OpenAI-backed one, and a disabled fallback that returns a clear
/// "not configured" message so the app runs locally with zero AI setup (graceful degradation).
/// </summary>
public interface IProductOsAssistant
{
    /// <summary>True when a live model is wired up; false for the disabled fallback.</summary>
    bool IsConfigured { get; }

    /// <summary>Reports provider/model wiring for the status endpoint and UI banner.</summary>
    AssistantStatus Status { get; }

    /// <summary>
    /// Answers a question grounded strictly on the ProductOS corpus (principles, ADRs, source-of-truth,
    /// decisions, OKRs, components). Never mutates data — output flows back through human review.
    /// <paramref name="overrides"/> carries optional client tuning (temperature/length); when null the
    /// server defaults apply. Implementations clamp overrides to safe ranges.
    /// </summary>
    Task<AssistantAnswer> AskAsync(string question, AskOverrides? overrides, CancellationToken ct);
}
