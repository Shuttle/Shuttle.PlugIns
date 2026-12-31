using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Shuttle.Plugins;

internal record PluginContext(IServiceCollection Services, IConfiguration Options, IConfiguration Configuration) : IPluginContext;
