namespace Shuttle.Plugins;

/// <summary>
///     The entry point of a component that is loaded at runtime. The implementation is identified by the
///     <see cref="PluginAttribute" /> of its assembly and requires a public parameterless constructor.
/// </summary>
public interface IPlugin
{
    /// <summary>
    ///     Registers the services of the plugin.
    /// </summary>
    /// <param name="context">The services to register with, and the configuration of the plugin.</param>
    void Configure(IPluginContext context);
}
