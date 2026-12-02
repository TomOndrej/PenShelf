using Avalonia.Logging;

namespace PenShelf.App.Diagnostics;

/// <summary>
/// Sends Avalonia's own warnings and errors (e.g. failed bindings, errors it catches in timer callbacks) to the
/// application log as well, and keeps passing everything to the previous sink (trace output while debugging).
/// </summary>
public sealed class AvaloniaLogSink(ILogSink? inner) : ILogSink
{
    private const Avalonia.Logging.LogEventLevel MinLevel = Avalonia.Logging.LogEventLevel.Warning;

    /// <summary>Wraps the current sink; call after the app builder configured its logging.</summary>
    public static void Install() => Logger.Sink = new AvaloniaLogSink(Logger.Sink);

    public bool IsEnabled(Avalonia.Logging.LogEventLevel level, string area) =>
        level >= MinLevel || inner?.IsEnabled(level, area) == true;

    public void Log(Avalonia.Logging.LogEventLevel level, string area, object? source, string messageTemplate) =>
        Log(level, area, source, messageTemplate, []);

    public void Log(Avalonia.Logging.LogEventLevel level, string area, object? source, string messageTemplate,
        params object?[] propertyValues)
    {
        if (inner?.IsEnabled(level, area) == true)
            inner.Log(level, area, source, messageTemplate, propertyValues);
        if (level < MinLevel) return;

        Serilog.Log.Logger
            .ForContext("SourceContext", $"Avalonia.{area}")
            .ForContext("AvaloniaSource", source?.GetType().Name)
            // Avalonia's templates are positional like Serilog's, so they render the same way.
            .Write(ToSerilog(level), messageTemplate, propertyValues);
    }

    private static Serilog.Events.LogEventLevel ToSerilog(Avalonia.Logging.LogEventLevel level) => level switch
    {
        Avalonia.Logging.LogEventLevel.Verbose => Serilog.Events.LogEventLevel.Verbose,
        Avalonia.Logging.LogEventLevel.Debug => Serilog.Events.LogEventLevel.Debug,
        Avalonia.Logging.LogEventLevel.Information => Serilog.Events.LogEventLevel.Information,
        Avalonia.Logging.LogEventLevel.Warning => Serilog.Events.LogEventLevel.Warning,
        Avalonia.Logging.LogEventLevel.Error => Serilog.Events.LogEventLevel.Error,
        _ => Serilog.Events.LogEventLevel.Fatal,
    };
}
