namespace ProductOs.Application.Assistant;

/// <summary>
/// Assembles the grounding corpus the assistant answers from. Provider-agnostic (no AI SDK here):
/// it just retrieves the relevant ProductOS records and turns them into cited text snippets. The
/// corpus is small (a dozen principles, ~10 ADRs, a handful of SoT/decision/OKR rows), so this is a
/// simple full retrieval rather than a vector store — grounded and fully explainable.
/// </summary>
public interface IGroundingService
{
    Task<GroundingCorpus> BuildAsync(string? question, CancellationToken ct);
}
