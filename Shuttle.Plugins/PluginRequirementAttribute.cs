using Shuttle.Contract;

namespace Shuttle.Plugins;

/// <summary>
///     Declares the lowest version of a shared assembly, such as `Shuttle.Hopper`, that the application has to use in order
///     to load the plugin. Without a requirement any version with the same major version is accepted.
/// </summary>
/// <param name="assemblyName">The name of the shared assembly, without an extension.</param>
/// <param name="minimumVersion">The lowest assembly version, e.g. "24.1.0".</param>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public class PluginRequirementAttribute(string assemblyName, string minimumVersion) : Attribute
{
    public string AssemblyName { get; } = Guard.AgainstEmpty(assemblyName);
    public string MinimumVersion { get; } = Guard.AgainstEmpty(minimumVersion);
}
