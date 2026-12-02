using System.Globalization;
using Microsoft.Data.Sqlite;
using StickyNotes.Core.Abstractions;
using StickyNotes.Core.Entities;
using StickyNotes.Core.IO;

namespace StickyNotes.Infrastructure.Storage;

public sealed class SqliteNoteStore : INoteStore
{
    private readonly string _connectionString;

    public SqliteNoteStore(string databasePath)
    {
        var directory = Path.GetDirectoryName(databasePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate
        }.ToString();

        Initialize();
    }

    private void Initialize()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using (var command = connection.CreateCommand())
        {
            command.CommandText =
                """
                CREATE TABLE IF NOT EXISTS notes (
                    id            TEXT PRIMARY KEY,
                    title         TEXT NOT NULL,
                    content       TEXT NOT NULL,
                    is_pinned     INTEGER NOT NULL DEFAULT 0,
                    created_at    TEXT NOT NULL,
                    updated_at    TEXT NOT NULL,
                    file_path     TEXT NULL,
                    file_encoding TEXT NULL,
                    sort_order    INTEGER NOT NULL DEFAULT 0
                );
                CREATE INDEX IF NOT EXISTS ix_notes_updated_at ON notes(updated_at DESC);
                """;
            command.ExecuteNonQuery();
        }

        EnsureColumn(connection, "file_path", "TEXT NULL");
        EnsureColumn(connection, "file_encoding", "TEXT NULL");
        EnsureColumn(connection, "sort_order", "INTEGER NOT NULL DEFAULT 0");
    }

    private static void EnsureColumn(SqliteConnection connection, string column, string definition)
    {
        using var probe = connection.CreateCommand();
        probe.CommandText = "PRAGMA table_info(notes);";

        using (var reader = probe.ExecuteReader())
        {
            while (reader.Read())
            {
                if (string.Equals(reader.GetString(1), column, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }
            }
        }

        using var alter = connection.CreateCommand();
        alter.CommandText = $"ALTER TABLE notes ADD COLUMN {column} {definition};";
        alter.ExecuteNonQuery();
    }

    public async Task<IReadOnlyList<Note>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var notes = new List<Note>();

        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        await using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT id, title, content, is_pinned, created_at, updated_at, file_path, file_encoding, sort_order " +
            "FROM notes ORDER BY is_pinned DESC, sort_order ASC, updated_at DESC;";

        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            notes.Add(new Note
            {
                Id = Guid.Parse(reader.GetString(0)),
                Title = reader.GetString(1),
                Content = reader.GetString(2),
                IsPinned = reader.GetInt64(3) != 0,
                CreatedAt = ParseTime(reader.GetString(4)),
                UpdatedAt = ParseTime(reader.GetString(5)),
                FilePath = reader.IsDBNull(6) ? null : reader.GetString(6),
                FileEncoding = reader.IsDBNull(7) ? "utf-8" : reader.GetString(7),
                SortOrder = reader.IsDBNull(8) ? 0 : reader.GetInt32(8)
            });
        }

        return notes;
    }

    public async Task UpsertAsync(Note note, CancellationToken cancellationToken = default)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            INSERT INTO notes (id, title, content, is_pinned, created_at, updated_at, file_path, file_encoding, sort_order)
            VALUES ($id, $title, $content, $pinned, $created, $updated, $file, $encoding, $order)
            ON CONFLICT(id) DO UPDATE SET
                title = excluded.title,
                content = excluded.content,
                is_pinned = excluded.is_pinned,
                updated_at = excluded.updated_at,
                file_path = excluded.file_path,
                file_encoding = excluded.file_encoding,
                sort_order = excluded.sort_order;
            """;

        command.Parameters.AddWithValue("$id", note.Id.ToString());
        command.Parameters.AddWithValue("$title", note.Title);
        command.Parameters.AddWithValue("$content", note.Content);
        command.Parameters.AddWithValue("$pinned", note.IsPinned ? 1 : 0);
        command.Parameters.AddWithValue("$created", note.CreatedAt.ToString("O", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$updated", note.UpdatedAt.ToString("O", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$file", (object?)note.FilePath ?? DBNull.Value);
        command.Parameters.AddWithValue("$encoding", (object?)note.FileEncoding ?? FileEncodings.Utf8);
        command.Parameters.AddWithValue("$order", note.SortOrder);

        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        await using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM notes WHERE id = $id;";
        command.Parameters.AddWithValue("$id", id.ToString());

        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static DateTimeOffset ParseTime(string value)
        => DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var result)
            ? result
            : DateTimeOffset.Now;
}
