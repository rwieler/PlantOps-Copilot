using PlantOps.Domain;

namespace PlantOps.Rag;

/// <summary>Finds the chunks closest to a vector.</summary>
public interface IVectorIndex
{
    /// <summary>Replaces the content of the index.</summary>
    void Load(IReadOnlyList<EmbeddedChunk> chunks);

    /// <summary>Returns up to <paramref name="count"/> chunks with their similarity, best first.</summary>
    IReadOnlyList<(ManualChunk Chunk, double Score)> Search(ReadOnlySpan<float> query, int count);
}

/// <summary>
/// Compares the query with every chunk. With a few dozen chunks this is instant, and a vector
/// database would only add moving parts.
/// </summary>
public sealed class InMemoryCosineIndex : IVectorIndex
{
    private IReadOnlyList<EmbeddedChunk> _chunks = [];

    public void Load(IReadOnlyList<EmbeddedChunk> chunks) => _chunks = [.. chunks];

    public IReadOnlyList<(ManualChunk Chunk, double Score)> Search(ReadOnlySpan<float> query, int count)
    {
        var results = new List<(ManualChunk Chunk, double Score)>();
        foreach (var item in _chunks)
        {
            results.Add((item.Chunk, CosineSimilarity(query, item.Embedding.Span)));
        }

        return [.. results.OrderByDescending(r => r.Score).Take(count)];
    }

    /// <summary>1 for the same direction, 0 for unrelated vectors. A zero vector is similar to nothing.</summary>
    public static double CosineSimilarity(ReadOnlySpan<float> a, ReadOnlySpan<float> b)
    {
        if (a.Length != b.Length)
        {
            throw new ArgumentException($"Vectors have different sizes: {a.Length} and {b.Length}.");
        }

        double dot = 0, squaredA = 0, squaredB = 0;
        for (var i = 0; i < a.Length; i++)
        {
            dot += (double)a[i] * b[i];
            squaredA += (double)a[i] * a[i];
            squaredB += (double)b[i] * b[i];
        }

        return squaredA == 0 || squaredB == 0 ? 0 : dot / Math.Sqrt(squaredA * squaredB);
    }
}
