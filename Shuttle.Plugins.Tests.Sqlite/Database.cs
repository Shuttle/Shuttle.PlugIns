using Microsoft.Data.Sqlite;
using Shuttle.Plugins.Tests.Contracts;

namespace Shuttle.Plugins.Tests.Sqlite;

public class Database(IReadOnlyDictionary<string, string> values) : IDatabase
{
    public string Get(string name)
    {
        return values.GetValueOrDefault(name, string.Empty);
    }

    public string GetEngineVersion()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");

        connection.Open();

        using var command = connection.CreateCommand();

        command.CommandText = "select sqlite_version()";

        return (string)command.ExecuteScalar()!;
    }
}
