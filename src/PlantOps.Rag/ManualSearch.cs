using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.AI;
using PlantOps.Domain;

namespace PlantOps.Rag;

/// <summary>
/// Searches the manuals by meaning. The index is prepared on the first search, so the rest of the
/// system works without an embedding model; if preparing it fails, the next search tries again.
/// </summary>
public sealed class ManualSearch(
    IReadOnlyList<ManualChunk> manuals,
    IEmbeddingGenerator<string, Embedding<float>> generator,
    EmbeddingProfile profile,
    IManualIndexStore store,
    IVectorIndex index) : IManualSearch, IDisposable
{
    private const int BatchSize = 16;

    private readonly SemaphoreSlim _preparing = new(1, 1);
    private volatile bool _ready;

    public async Task<IReadOnlyList<ManualPassage>> SearchAsync(
        string query, int topK, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(query);
        ArgumentOutOfRangeException.ThrowIfLessThan(topK, 1);

        await PrepareAsync(cancellationToken);
        var vector = (await EmbedAsync([profile.QueryPrefix + query], cancellationToken))[0];
        return [.. index.Search(vector.Span, topK)
            .Where(r => r.Score >= profile.MinScore)
            .Select(r => new ManualPassage(r.Chunk.Document, r.Chunk.Section, r.Chunk.Text, Math.Round(r.Score, 3)))];
    }

    public void Dispose() => _preparing.Dispose();

    private async Task PrepareAsync(CancellationToken cancellationToken)
    {
        if (_ready)
        {
            return;
        }

        await _preparing.WaitAsync(cancellationToken);
        try
        {
            if (_ready)
            {
                return;
            }

            var inputs = manuals.Select(c => $"{profile.DocumentPrefix}{c.Title} - {c.Section}\n{c.Text}").ToList();
            var fingerprint = Fingerprint(inputs);
            var chunks = await store.LoadAsync(fingerprint, cancellationToken);
            if (chunks is null)
            {
                var vectors = new List<ReadOnlyMemory<float>>();
                foreach (var batch in inputs.Chunk(BatchSize))
                {
                    vectors.AddRange(await EmbedAsync(batch, cancellationToken));
                }

                chunks = [.. manuals.Zip(vectors, (chunk, vector) => new EmbeddedChunk(chunk, vector))];
                await store.SaveAsync(fingerprint, chunks, cancellationToken);
            }

            index.Load(chunks);
            _ready = true;
        }
        finally
        {
            _preparing.Release();
        }
    }

    private async Task<ReadOnlyMemory<float>[]> EmbedAsync(
        string[] inputs, CancellationToken cancellationToken)
    {
        try
        {
            var embeddings = await generator.GenerateAsync(inputs, cancellationToken: cancellationToken);
            return embeddings.Count == inputs.Length
                ? [.. embeddings.Select(e => e.Vector)]
                : throw new InvalidDataException("The model returned an unexpected number of embeddings.");
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            // Providers fail in different ways: network errors, timeouts, a model that is not installed.
            throw new ManualSearchUnavailableException($"The embedding model '{profile.Model}' did not answer.", ex);
        }
    }

    /// <summary>Changes with the model, the text, the headings or the way they are combined.</summary>
    private string Fingerprint(IReadOnlyList<string> inputs) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(
            new { profile.Model, Documents = manuals.Select(m => m.Document), Inputs = inputs })));
}
