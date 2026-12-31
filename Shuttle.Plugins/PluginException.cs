namespace Shuttle.Plugins;

public class PluginException(string message, Exception? innerException = null) : Exception(message, innerException);
