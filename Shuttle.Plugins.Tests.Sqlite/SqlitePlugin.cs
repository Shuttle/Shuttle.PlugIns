using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Shuttle.Plugins;
using Shuttle.Plugins.Tests.Contracts;
using Shuttle.Plugins.Tests.Sqlite;

[assembly: Plugin(typeof(SqlitePlugin))]
[assembly: PluginRequirement("Shuttle.Plugins.Tests.Contracts", "2.1.0")]

namespace Shuttle.Plugins.Tests.Sqlite;

public class SqlitePlugin : IPlugin
{
    public void Configure(IPluginContext context)
    {
        if (context.Options["Fail"] == "true")
        {
            throw new InvalidOperationException("The plugin has been told to fail.");
        }

        var values = context.Options.AsEnumerable(true).ToDictionary(item => item.Key, item => item.Value ?? string.Empty);

        if (context.Options["ConnectionStringName"] is { } connectionStringName)
        {
            values["ConnectionString"] = context.Configuration.GetConnectionString(connectionStringName) ?? string.Empty;
        }

        context.Services.AddSingleton<IDatabase>(new Database(values));
    }
}
