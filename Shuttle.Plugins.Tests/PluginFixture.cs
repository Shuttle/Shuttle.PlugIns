using System.Reflection;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Runtime.Loader;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Shuttle.Plugins.Tests.Contracts;

namespace Shuttle.Plugins.Tests;

[TestFixture]
public class PluginFixture
{
    private const string Contracts = "Shuttle.Plugins.Tests.Contracts";
    private const string Sqlite = "Shuttle.Plugins.Tests.Sqlite";

    // Loaded plugin assemblies remain locked on Windows until the process ends, so each test uses a new folder in the
    // build output, which is removed by the next run.
    private string _root = string.Empty;

    private static Version ContractsVersion => typeof(IDatabase).Assembly.GetName().Version!;
    private static string FixtureFolder => Path.Combine(AppContext.BaseDirectory, "fixtures");
    private string PluginFolder => Path.Combine(_root, "plugins");
    private string SettingsFolder => Path.Combine(_root, "settings");

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        if (Directory.Exists(FixtureFolder))
        {
            Directory.Delete(FixtureFolder, true);
        }
    }

    [SetUp]
    public void SetUp()
    {
        _root = Path.Combine(FixtureFolder, Guid.NewGuid().ToString("n"));

        Directory.CreateDirectory(PluginFolder);
        Directory.CreateDirectory(SettingsFolder);
    }

    private void AddSqlite()
    {
        var source = Path.Combine(AppContext.BaseDirectory, "published");

        foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            var path = Path.Combine(PluginFolder, Sqlite, Path.GetRelativePath(source, file));

            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.Copy(file, path);
        }
    }

    private void AddSettings(string name = Sqlite, object? options = null)
    {
        AddFile($"{name}.settings.json", JsonSerializer.Serialize(new { Options = options ?? new { Name = "file", Folder = "file-folder" } }));
    }

    private void AddFile(string name, string content)
    {
        File.WriteAllText(Path.Combine(SettingsFolder, name), content);
    }

    // Emits an assembly that only contains the given assembly attributes.
    private void AddGenerated(string name, params CustomAttributeBuilder[] attributes)
    {
        var assembly = new PersistedAssemblyBuilder(new(name) { Version = new(1, 0, 0, 0) }, typeof(object).Assembly);

        assembly.DefineDynamicModule(name).DefineType("Placeholder", TypeAttributes.Public).CreateType();

        foreach (var attribute in attributes)
        {
            assembly.SetCustomAttribute(attribute);
        }

        Directory.CreateDirectory(Path.Combine(PluginFolder, name));
        assembly.Save(Path.Combine(PluginFolder, name, $"{name}.dll"));

        AddSettings(name);
    }

    private static CustomAttributeBuilder Requirement(string assemblyName, string minimumVersion)
    {
        return new(typeof(PluginRequirementAttribute).GetConstructor([typeof(string), typeof(string)])!, [assemblyName, minimumVersion]);
    }

    private static CustomAttributeBuilder PluginType(Type type)
    {
        return new(typeof(PluginAttribute).GetConstructor([typeof(Type)])!, [type]);
    }

    // Changes the version of the contracts that the plugin references, as if it were built against it.
    private void SetReferencedContractsVersion(int major, int minor)
    {
        var path = Path.Combine(PluginFolder, Sqlite, $"{Sqlite}.dll");
        var bytes = File.ReadAllBytes(path);

        using var peReader = new PEReader(new MemoryStream(bytes));

        var reader = peReader.GetMetadataReader();
        var handle = reader.AssemblyReferences.Single(item => reader.GetString(reader.GetAssemblyReference(item).Name) == Contracts);
        var offset = peReader.PEHeaders.MetadataStartOffset
                     + reader.GetTableMetadataOffset(TableIndex.AssemblyRef)
                     + (MetadataTokens.GetRowNumber(handle) - 1) * reader.GetTableRowSize(TableIndex.AssemblyRef);

        BitConverter.GetBytes((ushort)major).CopyTo(bytes, offset);
        BitConverter.GetBytes((ushort)minor).CopyTo(bytes, offset + 2);

        File.WriteAllBytes(path, bytes);
    }

    private IServiceCollection AddPlugins(IServiceCollection services, Dictionary<string, string?>? configuration = null)
    {
        return services.AddPlugins(new ConfigurationBuilder().AddInMemoryCollection(configuration ?? []).Build(), options =>
        {
            options.PluginFolder = PluginFolder;
            options.SettingsFolder = SettingsFolder;
        });
    }

    private ServiceProvider Build(Dictionary<string, string?>? configuration = null)
    {
        return AddPlugins(new ServiceCollection(), configuration).BuildServiceProvider();
    }

    // The test runner has `Assembly.Load` use the default load context, even when it is called by a plugin. SQLite would then
    // not find its provider, so the behaviour of an application is restored.
    private static string GetEngineVersion(IDatabase database)
    {
        using (AssemblyLoadContext.EnterContextualReflection((Assembly?)null))
        {
            return database.GetEngineVersion();
        }
    }

    private void AssertFails(string expectedMessage)
    {
        var exception = Assert.Throws<PluginException>(() => Build())!;

        Assert.That(exception.Message, Does.Contain(expectedMessage));
    }

    [Test]
    public void Should_be_able_to_use_a_service_of_an_isolated_plugin()
    {
        AddSqlite();
        AddSettings();

        using var serviceProvider = Build();

        var database = serviceProvider.GetRequiredService<IDatabase>();
        var loadContext = AssemblyLoadContext.GetLoadContext(database.GetType().Assembly)!;

        // Requires the native library of the plugin.
        Assert.That(GetEngineVersion(database), Does.StartWith("3."));
        Assert.That(loadContext, Is.Not.SameAs(AssemblyLoadContext.Default));
        Assert.That(loadContext.LoadFromAssemblyName(new("Microsoft.Data.Sqlite")).Location, Does.StartWith(PluginFolder));
        Assert.That(AssemblyLoadContext.Default.Assemblies.Select(item => item.GetName().Name), Does.Not.Contain("Microsoft.Data.Sqlite").And.Not.Contain(Sqlite));

        var registration = serviceProvider.GetRequiredService<PluginRegistration>();

        Assert.That(registration.Name, Is.EqualTo(Sqlite));
        Assert.That(registration.Version, Is.EqualTo(database.GetType().Assembly.GetName().Version));
        Assert.That(registration.AssemblyPath, Is.EqualTo(Path.Combine(PluginFolder, Sqlite, $"{Sqlite}.dll")));
    }

    [Test]
    public void Should_resolve_dependencies_when_published_from_another_project()
    {
        AddSqlite();
        AddSettings();

        // The output of publishing a project, called `Wrapper`, that references the plugin's package.
        var folder = Path.Combine(PluginFolder, Sqlite);

        File.Move(Path.Combine(folder, $"{Sqlite}.deps.json"), Path.Combine(folder, "Wrapper.deps.json"));
        File.Copy(Path.Combine(folder, $"{Sqlite}.dll"), Path.Combine(folder, "Wrapper.dll"));

        using var serviceProvider = Build();

        Assert.That(GetEngineVersion(serviceProvider.GetRequiredService<IDatabase>()), Does.StartWith("3."));
    }

    [Test]
    public void Should_override_options_with_the_configuration_of_the_application()
    {
        AddSqlite();
        AddSettings();

        using var serviceProvider = Build(new()
        {
            [$"Shuttle:Plugins:{Sqlite}:Options:Name"] = "application",
            [$"Shuttle:Plugins:{Sqlite}:Options:Other"] = "added",
            ["Shuttle:Plugins:Another.Plugin:Options:Folder"] = "another"
        });

        var database = serviceProvider.GetRequiredService<IDatabase>();

        Assert.That(database.Get("Name"), Is.EqualTo("application"));
        Assert.That(database.Get("Other"), Is.EqualTo("added"));
        Assert.That(database.Get("Folder"), Is.EqualTo("file-folder"));
    }

    [Test]
    public void Should_provide_the_configuration_of_the_application()
    {
        AddSqlite();
        AddSettings(options: new { ConnectionStringName = "Main" });

        using var serviceProvider = Build(new() { ["ConnectionStrings:Main"] = "main-connection" });

        Assert.That(serviceProvider.GetRequiredService<IDatabase>().Get("ConnectionString"), Is.EqualTo("main-connection"));
    }

    [Test]
    public void Should_not_require_options()
    {
        AddSqlite();
        AddFile($"{Sqlite}.settings.json", "{}");

        using var serviceProvider = Build();

        Assert.That(serviceProvider.GetRequiredService<IDatabase>().Get("Name"), Is.Empty);
    }

    [Test]
    public void Should_only_load_plugins_that_have_a_settings_file()
    {
        AddSqlite();
        AddGenerated("Inactive");
        AddSettings();

        File.Delete(Path.Combine(SettingsFolder, "Inactive.settings.json"));

        AddFile("appsettings.json", "{}");
        AddFile("Other.settings.inactive.json", "{}");

        using var serviceProvider = Build();

        Assert.That(serviceProvider.GetServices<PluginRegistration>().Single().Name, Is.EqualTo(Sqlite));
    }

    [Test]
    public void Should_accept_a_plugin_built_against_a_newer_minor_version()
    {
        AddSqlite();
        AddSettings();
        SetReferencedContractsVersion(ContractsVersion.Major, ContractsVersion.Minor + 10);

        using var serviceProvider = Build();

        Assert.That(serviceProvider.GetRequiredService<IDatabase>().Get("Name"), Is.EqualTo("file"));
    }

    [TestCase(-1)]
    [TestCase(1)]
    public void Should_reject_a_plugin_built_against_another_major_version(int difference)
    {
        AddSqlite();
        AddSettings();
        SetReferencedContractsVersion(ContractsVersion.Major + difference, 0);

        AssertFails($"has been built for '{Contracts}' version '{ContractsVersion.Major + difference}.0");
    }

    [Test]
    public void Should_reject_a_plugin_that_requires_a_newer_version()
    {
        AddGenerated("Generated", Requirement(Contracts, "2.1.0"), Requirement(Contracts, "2.2.0"));

        AssertFails($"requires at least version '2.2.0' of '{Contracts}', but the application uses version '2.1.0.0'");
    }

    [Test]
    public void Should_reject_a_plugin_that_requires_an_assembly_that_is_not_used()
    {
        AddGenerated("Generated", Requirement("Shuttle.Unknown", "1.0.0"));

        AssertFails("of 'Shuttle.Unknown', which the application does not use");
    }

    [Test]
    public void Should_reject_a_type_that_is_not_a_plugin()
    {
        AddGenerated("Generated", PluginType(typeof(object)));

        AssertFails("does not implement 'IPlugin'");
    }

    [Test]
    public void Should_reject_an_assembly_without_the_plugin_attribute()
    {
        AddGenerated("Generated");

        AssertFails("has no 'Plugin' assembly attribute");
    }

    [Test]
    public void Should_fail_when_there_are_no_active_plugins()
    {
        AddSqlite();

        AssertFails("No plugins have been configured. At least one '{plugin-name}.settings.json' file is required");
    }

    [Test]
    public void Should_fail_when_the_assembly_does_not_exist()
    {
        AddSettings();

        AssertFails("could not be found");
    }

    [Test]
    public void Should_fail_when_the_settings_file_is_invalid()
    {
        AddSqlite();
        AddFile($"{Sqlite}.settings.json", "{ invalid");

        AssertFails($"Plugin '{Sqlite}' could not be loaded");
    }

    [Test]
    public void Should_report_the_plugin_that_fails()
    {
        AddSqlite();
        AddSettings(options: new { Fail = "true" });

        AssertFails("The plugin has been told to fail.");
    }

    [Test]
    public void Should_fail_when_plugins_are_added_more_than_once()
    {
        AddSqlite();
        AddSettings();

        var services = AddPlugins(new ServiceCollection());

        Assert.That(Assert.Throws<PluginException>(() => AddPlugins(services))!.Message, Does.Contain("has already been added"));
    }
}
