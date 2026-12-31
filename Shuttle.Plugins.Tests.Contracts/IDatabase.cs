namespace Shuttle.Plugins.Tests.Contracts;

/// <summary>
///     The contract that is shared by the application, which is the test project, and the plugin.
/// </summary>
public interface IDatabase
{
    string Get(string name);
    string GetEngineVersion();
}
