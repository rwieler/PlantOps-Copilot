namespace PlantOps.Domain;

/// <summary>A piece of a manual, small enough to embed and to cite.</summary>
/// <param name="Document">File name, such as <c>filler.md</c>.</param>
/// <param name="Title">Title of the document.</param>
/// <param name="Section">Heading of the section the text comes from.</param>
public sealed record ManualChunk(string Document, string Title, string Section, string Text);

public sealed record EmbeddedChunk(ManualChunk Chunk, ReadOnlyMemory<float> Embedding);

/// <summary>A search result with its source.</summary>
/// <param name="Score">Cosine similarity to the query, at most 1.</param>
public sealed record ManualPassage(string Document, string Section, string Text, double Score);

public interface IManualSearch
{
    /// <summary>
    /// Finds the passages closest to the query, best first. The list is empty when nothing is
    /// similar enough. Throws <see cref="ManualSearchUnavailableException"/> when the embedding
    /// model cannot be used.
    /// </summary>
    Task<IReadOnlyList<ManualPassage>> SearchAsync(
        string query, int topK, CancellationToken cancellationToken = default);
}

/// <summary>Persists embeddings, so that they are computed only when the manuals or the model change.</summary>
public interface IManualIndexStore
{
    /// <summary>Loads the stored index, or null when none was saved with this fingerprint.</summary>
    Task<IReadOnlyList<EmbeddedChunk>?> LoadAsync(string fingerprint, CancellationToken cancellationToken = default);

    /// <summary>Replaces the whole index in one transaction.</summary>
    Task SaveAsync(
        string fingerprint, IReadOnlyList<EmbeddedChunk> chunks, CancellationToken cancellationToken = default);
}

/// <summary>The manuals could not be searched. Distinct from a search that found nothing.</summary>
public sealed class ManualSearchUnavailableException : Exception
{
    public ManualSearchUnavailableException()
    {
    }

    public ManualSearchUnavailableException(string message)
        : base(message)
    {
    }

    public ManualSearchUnavailableException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
