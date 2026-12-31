namespace Shuttle.Plugins;

/// <summary>
///     Describes a plugin that has been loaded. An instance is registered as a singleton for each plugin.
/// </summary>
/// <param name="Name">The name of the plugin, which is that of its assembly.</param>
/// <param name="Version">The version of the plugin's assembly.</param>
/// <param name="AssemblyPath">The path of the plugin's assembly.</param>
public record PluginRegistration(string Name, Version Version, string AssemblyPath);
