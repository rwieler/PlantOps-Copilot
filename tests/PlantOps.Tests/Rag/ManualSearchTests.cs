using Microsoft.Data.Sqlite;
using Microsoft.Extensions.AI;
using PlantOps.Domain;
using PlantOps.Rag;
using PlantOps.Storage;
using PlantOps.Tests.Shared;

namespace PlantOps.Tests.Rag;

public sealed class ManualSearchTests : IDisposable
{
    private static readonly EmbeddingProfile Profile = new("fake", "search_document: ", "search_query: ", 0.2);

    private static readonly IReadOnlyList<ManualChunk> Manuals =
    [
        new("filler.md", "Filler", "Clogged filter", "High differential pressure means the product filter is clogged."),
        new("capper.md", "Capper", "Worn clutch", "Torque variation with a clutch that runs hot."),
    ];

    private readonly string _directory = Directory.CreateTempSubdirectory("plantops-").FullName;
    private readonly FakeGenerator _generator = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _generator.Dispose();
        SqliteConnection.ClearAllPools();
        Directory.Delete(_directory, recursive: true);
    }

    [Fact]
    public async Task Result_carries_its_source()
    {
        using var search = Create();

        var passage = (await search.SearchAsync("differential pressure of the product filter", 1, Token)).Single();

        Assert.Equal(("filler.md", "Clogged filter", Manuals[0].Text), (passage.Document, passage.Section, passage.Text));
        Assert.InRange(passage.Score, Profile.MinScore, 1);
    }

    [Fact]
    public async Task Question_outside_the_manuals_finds_nothing()
    {
        using var search = Create();

        Assert.Empty(await search.SearchAsync("cafeteria lunch menu", 5, Token));
    }

    [Fact]
    public async Task Model_prefixes_are_applied()
    {
        using var search = Create();
        await search.SearchAsync("torque", 1, Token);

        Assert.Equal(2, _generator.Inputs.Count(i => i.StartsWith("search_document: ", StringComparison.Ordinal)));
        Assert.Equal("search_query: torque", _generator.Inputs[^1]);
    }

    [Fact]
    public async Task Embeddings_are_reused_until_the_manuals_or_the_model_change()
    {
        await SearchOnceAsync(Manuals, Profile);
        Assert.Equal(3, _generator.Inputs.Count); // two chunks and the query

        await SearchOnceAsync(Manuals, Profile);
        Assert.Equal(4, _generator.Inputs.Count); // only the query

        await SearchOnceAsync([Manuals[0] with { Text = "Edited" }, Manuals[1]], Profile);
        Assert.Equal(7, _generator.Inputs.Count);

        await SearchOnceAsync(Manuals, Profile with { Model = "other" });
        Assert.Equal(10, _generator.Inputs.Count);
    }

    [Fact]
    public async Task Concurrent_first_searches_build_the_index_once()
    {
        using var search = Create();

        await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => search.SearchAsync("torque", 1, Token)));

        Assert.Equal(2 + 8, _generator.Inputs.Count);
    }

    [Fact]
    public async Task Model_failure_is_reported_and_the_next_search_recovers()
    {
        using var search = Create();
        _generator.Failure = new HttpRequestException("connection refused");
        await Assert.ThrowsAsync<ManualSearchUnavailableException>(() => search.SearchAsync("torque", 1, Token));

        // A client-side timeout looks like a cancellation, although nobody cancelled.
        _generator.Failure = new TaskCanceledException("timeout");
        await Assert.ThrowsAsync<ManualSearchUnavailableException>(() => search.SearchAsync("torque", 1, Token));

        _generator.Failure = null;
        Assert.NotEmpty(await search.SearchAsync("clutch torque variation", 1, Token));
    }

    [Fact]
    public async Task Caller_cancellation_is_not_reported_as_a_failure()
    {
        using var search = Create();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => search.SearchAsync("torque", 1, new CancellationToken(canceled: true)));
    }

    private async Task SearchOnceAsync(IReadOnlyList<ManualChunk> manuals, EmbeddingProfile profile)
    {
        using var search = Create(manuals, profile);
        await search.SearchAsync("torque", 1, Token);
    }

    private ManualSearch Create(IReadOnlyList<ManualChunk>? manuals = null, EmbeddingProfile? profile = null) => new(
        manuals ?? Manuals,
        _generator,
        profile ?? Profile,
        new SqliteManualIndexStore(PlantDatabase.Open(Path.Combine(_directory, "test.db"))),
        new InMemoryCosineIndex());

    private sealed class FakeGenerator : IEmbeddingGenerator<string, Embedding<float>>
    {
        private readonly Lock _lock = new();

        public List<string> Inputs { get; } = [];

        public Exception? Failure { get; set; }

        public Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(
            IEnumerable<string> values, EmbeddingGenerationOptions? options, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (Failure is not null)
            {
                throw Failure;
            }

            var inputs = values.ToList();
            lock (_lock)
            {
                Inputs.AddRange(inputs);
            }

            return Task.FromResult(new GeneratedEmbeddings<Embedding<float>>(
                inputs.Select(i => new Embedding<float>(BagOfWords.Embed(i)))));
        }

        public object? GetService(Type serviceType, object? serviceKey) => null;

        public void Dispose()
        {
        }
    }
}
