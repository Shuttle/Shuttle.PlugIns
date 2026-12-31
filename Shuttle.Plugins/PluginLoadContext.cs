using System.Reflection;
using System.Runtime.Loader;

namespace Shuttle.Plugins;

/// <summary>
///     Isolates the dependencies of a plugin, except for the assemblies that it has to share with the application.
/// </summary>
internal class PluginLoadContext(string name, string assemblyPath) : AssemblyLoadContext(name)
{
    private readonly AssemblyDependencyResolver _resolver = new(GetComponentPath(assemblyPath));

    protected override Assembly? Load(AssemblyName assemblyName)
    {
        if (string.IsNullOrEmpty(assemblyName.CultureName))
        {
            var sharedAssembly = FindSharedAssembly(assemblyName);

            if (sharedAssembly != null)
            {
                return sharedAssembly;
            }
        }

        var path = _resolver.ResolveAssemblyToPath(assemblyName);

        return path == null ? null : LoadFromAssemblyPath(path);
    }

    protected override IntPtr LoadUnmanagedDll(string unmanagedDllName)
    {
        var path = _resolver.ResolveUnmanagedDllToPath(unmanagedDllName);

        return path == null ? IntPtr.Zero : LoadUnmanagedDllFromPath(path);
    }

    /// <summary>
    ///     Ensures that the assembly can use the versions of the shared assemblies that the application provides, rather than
    ///     failing at some point when it runs.
    /// </summary>
    public void Validate(Assembly assembly)
    {
        foreach (var reference in assembly.GetReferencedAssemblies())
        {
            FindSharedAssembly(reference);
        }

        foreach (var requirement in assembly.GetCustomAttributes<PluginRequirementAttribute>())
        {
            var version = FindApplicationAssembly(requirement.AssemblyName)?.GetName().Version;

            if (version == null)
            {
                throw new PluginException(string.Format(Resources.RequirementMissingException, Name, requirement.AssemblyName, requirement.MinimumVersion));
            }

            if (Version.Parse(requirement.MinimumVersion) > version)
            {
                throw new PluginException(string.Format(Resources.RequirementVersionException, Name, requirement.AssemblyName, requirement.MinimumVersion, version));
            }
        }
    }

    // The dependencies are described by a file that is named after the project that was published, which is not that of the
    // plugin assembly when the plugin folder was created by publishing a project that references the plugin's package.
    private static string GetComponentPath(string assemblyPath)
    {
        const string extension = ".deps.json";

        if (File.Exists(Path.ChangeExtension(assemblyPath, extension)))
        {
            return assemblyPath;
        }

        var componentPaths = Directory.GetFiles(Path.GetDirectoryName(assemblyPath)!, $"*{extension}")
            .Select(path => $"{path[..^extension.Length]}.dll")
            .Where(File.Exists)
            .ToList();

        return componentPaths.Count == 1 ? componentPaths[0] : assemblyPath;
    }

    private static Assembly? FindApplicationAssembly(string simpleName)
    {
        try
        {
            // The version is omitted since the runtime would otherwise reject an assembly with a lower minor version.
            return Default.LoadFromAssemblyName(new(simpleName));
        }
        catch (FileNotFoundException)
        {
            return null;
        }
    }

    private Assembly? FindSharedAssembly(AssemblyName assemblyName)
    {
        var simpleName = assemblyName.Name ?? string.Empty;
        var isShuttle = simpleName.StartsWith("Shuttle.", StringComparison.OrdinalIgnoreCase);
        var isExtension = simpleName.StartsWith("Microsoft.Extensions.", StringComparison.OrdinalIgnoreCase);

        if (!isShuttle && !isExtension && !simpleName.StartsWith("System.", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var applicationAssembly = FindApplicationAssembly(simpleName);
        var applicationVersion = applicationAssembly?.GetName().Version;

        if (applicationAssembly == null || applicationVersion == null || assemblyName.Version == null)
        {
            return applicationAssembly;
        }

        // The plugin's own copy of an extension or `Shuttle` assembly is never used in place of an unsuitable version, since
        // that would result in types that only appear to be the same.
        var isCompatible = isShuttle
            ? applicationVersion.Major == assemblyName.Version.Major
            : applicationVersion.Major >= assemblyName.Version.Major;

        if (isShuttle || isExtension)
        {
            return isCompatible
                ? applicationAssembly
                : throw new PluginException(string.Format(Resources.SharedAssemblyVersionException, Name, simpleName, assemblyName.Version, applicationVersion));
        }

        // The plugin's own copy of a `System` assembly is used when that of the application is too old.
        return applicationVersion >= assemblyName.Version ? applicationAssembly : null;
    }
}
