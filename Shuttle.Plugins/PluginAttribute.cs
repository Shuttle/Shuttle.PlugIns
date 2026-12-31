using Shuttle.Contract;

namespace Shuttle.Plugins;

/// <summary>
///     Identifies the <see cref="IPlugin" /> implementation in an assembly.
/// </summary>
[AttributeUsage(AttributeTargets.Assembly)]
public class PluginAttribute(Type type) : Attribute
{
    public Type Type { get; } = Guard.AgainstNull(type);
}
