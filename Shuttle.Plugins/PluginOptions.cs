namespace Shuttle.Plugins;

public class PluginOptions
{
    public const string DefaultFolder = "plugins";

    /// <summary>
    ///     The section of the application's configuration that contains the overrides, with a child section for each plugin
    ///     name.
    /// </summary>
    public const string SectionName = "Shuttle:Plugins";

    /// <summary>
    ///     The folder that contains a sub-folder, with the name of the plugin, for the published output of each plugin. A
    ///     relative path is relative to the application's base directory.
    /// </summary>
    public string PluginFolder { get; set; } = DefaultFolder;

    /// <summary>
    ///     The folder that contains the `{plugin-name}.settings.json` file of each active plugin. The application's base
    ///     directory is used when this is empty. A relative path is relative to the application's base directory.
    /// </summary>
    public string SettingsFolder { get; set; } = string.Empty;
}
