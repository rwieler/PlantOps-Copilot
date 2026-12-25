namespace PlantOps.Rag;

/// <summary>
/// What depends on the embedding model. Prefixes and threshold are specific to each model, so they
/// are kept together instead of letting configuration change only the name.
/// </summary>
/// <param name="DocumentPrefix">Text the model expects before a document.</param>
/// <param name="QueryPrefix">Text the model expects before a query.</param>
/// <param name="MinScore">Results below this similarity are dropped.</param>
public sealed record EmbeddingProfile(string Model, string DocumentPrefix, string QueryPrefix, double MinScore)
{
    /// <summary>The threshold comes from <c>docs/retrieval.md</c>.</summary>
    public static EmbeddingProfile NomicEmbedText { get; } =
        new("nomic-embed-text", "search_document: ", "search_query: ", 0.64);
}
