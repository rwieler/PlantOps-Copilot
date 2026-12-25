using System.Runtime.InteropServices;
using Microsoft.Data.Sqlite;
using PlantOps.Domain;

namespace PlantOps.Storage;

/// <summary>Stores embeddings as the raw bytes of their 32-bit floats.</summary>
public sealed class SqliteManualIndexStore(PlantDatabase database) : IManualIndexStore
{
    public async Task<IReadOnlyList<EmbeddedChunk>?> LoadAsync(
        string fingerprint, CancellationToken cancellationToken = default)
    {
        await using var connection = database.Connect();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT document, title, section, text, embedding FROM manual_chunks
            WHERE fingerprint = $fingerprint ORDER BY position;
            """;
        command.Parameters.AddWithValue("$fingerprint", fingerprint);

        var chunks = new List<EmbeddedChunk>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var chunk = new ManualChunk(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3));
            chunks.Add(new(chunk, MemoryMarshal.Cast<byte, float>(reader.GetFieldValue<byte[]>(4)).ToArray()));
        }

        return chunks.Count > 0 ? chunks : null;
    }

    public async Task SaveAsync(
        string fingerprint, IReadOnlyList<EmbeddedChunk> chunks, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(chunks);

        await using var connection = database.Connect();
        await using var transaction = connection.BeginTransaction();
        await using (var delete = connection.CreateCommand())
        {
            delete.Transaction = transaction;
            delete.CommandText = "DELETE FROM manual_chunks;";
            await delete.ExecuteNonQueryAsync(cancellationToken);
        }

        for (var position = 0; position < chunks.Count; position++)
        {
            await InsertAsync(connection, transaction, fingerprint, position, chunks[position], cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }

    private static async Task InsertAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string fingerprint,
        int position,
        EmbeddedChunk item,
        CancellationToken cancellationToken)
    {
        await using var insert = connection.CreateCommand();
        insert.Transaction = transaction;
        insert.CommandText = """
            INSERT INTO manual_chunks (position, fingerprint, document, title, section, text, embedding)
            VALUES ($position, $fingerprint, $document, $title, $section, $text, $embedding);
            """;
        insert.Parameters.AddWithValue("$position", position);
        insert.Parameters.AddWithValue("$fingerprint", fingerprint);
        insert.Parameters.AddWithValue("$document", item.Chunk.Document);
        insert.Parameters.AddWithValue("$title", item.Chunk.Title);
        insert.Parameters.AddWithValue("$section", item.Chunk.Section);
        insert.Parameters.AddWithValue("$text", item.Chunk.Text);
        insert.Parameters.AddWithValue("$embedding", MemoryMarshal.AsBytes(item.Embedding.Span).ToArray());
        await insert.ExecuteNonQueryAsync(cancellationToken);
    }
}
