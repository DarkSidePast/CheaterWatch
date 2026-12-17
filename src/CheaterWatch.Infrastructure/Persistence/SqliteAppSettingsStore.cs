using CheaterWatch.Core.Abstractions;

namespace CheaterWatch.Infrastructure.Persistence;

public sealed class SqliteAppSettingsStore(SqliteDatabase database) : IAppSettingsStore
{
    public async Task<bool> GetBooleanAsync(
        string key,
        bool defaultValue,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        await using var connection = await database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT Value FROM AppSettings WHERE Key = $key;";
        command.Parameters.AddWithValue("$key", key);
        var storedValue = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        if (storedValue is null)
        {
            return defaultValue;
        }

        if (storedValue is string value && bool.TryParse(value, out var result))
        {
            return result;
        }

        throw new InvalidDataException($"The stored value for setting '{key}' is not a valid boolean.");
    }

    public async Task SetBooleanAsync(
        string key,
        bool value,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        await using var connection = await database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            INSERT INTO AppSettings (Key, Value)
            VALUES ($key, $value)
            ON CONFLICT (Key) DO UPDATE SET Value = excluded.Value;
            """;
        command.Parameters.AddWithValue("$key", key);
        command.Parameters.AddWithValue("$value", value.ToString());
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }
}
