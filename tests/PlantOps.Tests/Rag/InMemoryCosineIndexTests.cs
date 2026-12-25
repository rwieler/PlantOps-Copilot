using PlantOps.Domain;
using PlantOps.Rag;

namespace PlantOps.Tests.Rag;

public class InMemoryCosineIndexTests
{
    [Theory]
    [InlineData(new float[] { 1, 0 }, new float[] { 5, 0 }, 1)]
    [InlineData(new float[] { 1, 0 }, new float[] { 0, 1 }, 0)]
    [InlineData(new float[] { 1, 0 }, new float[] { -2, 0 }, -1)]
    [InlineData(new float[] { 1, 1 }, new float[] { 1, 0 }, 0.7071)]
    [InlineData(new float[] { 0, 0 }, new float[] { 1, 0 }, 0)]
    public void Cosine_ignores_length_and_handles_zero(float[] a, float[] b, double expected) =>
        Assert.Equal(expected, InMemoryCosineIndex.CosineSimilarity(a, b), precision: 4);

    [Fact]
    public void Different_sizes_are_rejected() =>
        Assert.Throws<ArgumentException>(() => InMemoryCosineIndex.CosineSimilarity(new float[2], new float[3]));

    [Fact]
    public void Best_matches_come_first_and_reloading_replaces_the_content()
    {
        var index = new InMemoryCosineIndex();
        index.Load([Chunk("far", 0, 1), Chunk("near", 1, 0.1f), Chunk("middle", 1, 1)]);

        Assert.Equal(["near", "middle"], index.Search(new float[] { 1, 0 }, 2).Select(r => r.Chunk.Section));

        index.Load([Chunk("only", 1, 0)]);
        Assert.Equal("only", Assert.Single(index.Search(new float[] { 1, 0 }, 2)).Chunk.Section);
    }

    private static EmbeddedChunk Chunk(string section, float x, float y) =>
        new(new("a.md", "A", section, "text"), new[] { x, y });
}
