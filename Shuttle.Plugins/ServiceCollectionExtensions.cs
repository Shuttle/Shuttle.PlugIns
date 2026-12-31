using System.Reflection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Shuttle.Contract;

namespace Shuttle.Plugins;

public static class ServiceCollectionExtensions
{
    private const string SettingsSuffix = ".settings.json";

    extension(IServiceCollection services)
    {
        /// <summary>
        ///     Loads each plugin that has a `{plugin-name}.settings.json` file, and has it register its services. The assembly
        ///     of the plugin is `{plugin-name}/{plugin-name}.dll` in the plugin folder.
        /// </summary>
        /// <param name="configuration">
        ///     The configuration of the application, which may override the options of a plugin using a
        ///     `Shuttle:Plugins:{plugin-name}:Options` section.
        /// </param>
        /// <param name="configureOptions">Configures the folders.</param>
        /// <exception cref="PluginException">There are no active plugins, or a plugin could not be loaded.</exception>
        public IServiceCollection AddPlugins(IConfiguration configuration, Action<PluginOptions>? configureOptions = null)
        {
            Guard.AgainstNull(services);
            Guard.AgainstNull(configuration);

            var options = new PluginOptions();

            configureOptions?.Invoke(options);

            var pluginFolder = GetFullPath(Guard.AgainstEmpty(options.PluginFolder));
            var settingsFolder = string.IsNullOrWhiteSpace(options.SettingsFolder) ? AppContext.BaseDirectory : GetFullPath(options.SettingsFolder);
            var settingsPaths = Directory.Exists(settingsFolder)
                ? Directory.GetFiles(settingsFolder, $"*{SettingsSuffix}").Order(StringComparer.Ordinal).ToList()
                : [];

            if (settingsPaths.Count == 0)
            {
                throw new PluginException(string.Format(Resources.NoPluginsException, settingsFolder));
            }

            foreach (var settingsPath in settingsPaths)
            {
                services.AddPlugin(configuration, pluginFolder, settingsPath);
            }

            return services;
        }

        private void AddPlugin(IConfiguration configuration, string pluginFolder, string settingsPath)
        {
            var name = Path.GetFileName(settingsPath)[..^SettingsSuffix.Length];
            var assemblyPath = Path.Combine(pluginFolder, name, $"{name}.dll");

            if (!File.Exists(assemblyPath))
            {
                throw new PluginException(string.Format(Resources.AssemblyNotFoundException, name, assemblyPath, settingsPath));
            }

            if (services.Any(descriptor => !descriptor.IsKeyedService &&
                                           descriptor.ImplementationInstance is PluginRegistration registration &&
                                           registration.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
            {
                throw new PluginException(string.Format(Resources.DuplicatePluginException, name));
            }

            try
            {
                var options = new ConfigurationBuilder()
                    .AddJsonFile(settingsPath)
                    .AddConfiguration(configuration.GetSection($"{PluginOptions.SectionName}:{name}"))
                    .Build()
                    .GetSection("Options");

                var loadContext = new PluginLoadContext(name, assemblyPath);
                var assembly = loadContext.LoadFromAssemblyPath(assemblyPath);

                loadContext.Validate(assembly);

                var attribute = assembly.GetCustomAttribute<PluginAttribute>()
                                ?? throw new PluginException(string.Format(Resources.AttributeMissingException, name, assemblyPath));

                var plugin = Activator.CreateInstance(attribute.Type) as IPlugin
                             ?? throw new PluginException(string.Format(Resources.PluginTypeException, name, attribute.Type.FullName));

                plugin.Configure(new PluginContext(services, options, configuration));

                services.AddSingleton(new PluginRegistration(name, assembly.GetName().Version!, assemblyPath));
            }
            catch (Exception ex) when (ex is not PluginException)
            {
                throw new PluginException(string.Format(Resources.LoadException, name, assemblyPath, ex.Message), ex);
            }
        }
    }

    private static string GetFullPath(string path)
    {
        return Path.GetFullPath(path, AppContext.BaseDirectory);
    }
}
