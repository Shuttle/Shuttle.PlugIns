using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Shuttle.Plugins;

/// <summary>
///     Provides a plugin with everything that it requires to register itself. It is only implemented by this package, so
///     members may be added without affecting existing plugins.
/// </summary>
public interface IPluginContext
{
    /// <summary>
    ///     The configuration of the application, e.g. to obtain a connection string by name.
    /// </summary>
    IConfiguration Configuration { get; }

    /// <summary>
    ///     The `Options` section of the plugin's settings file, including any overrides in the configuration of the
    ///     application. The section is empty when there are no options.
    /// </summary>
    IConfiguration Options { get; }

    /// <summary>
    ///     The services of the application.
    /// </summary>
    IServiceCollection Services { get; }
}
