using Avalonia.Logging;
using PenShelf.App.Diagnostics;

namespace PenShelf.App.UnitTests;

public sealed class AvaloniaLogSinkTests
{
    [Fact]
    public void WarningsAreAlwaysEnabled_LowerLevelsOnlyWhenThePreviousSinkWantsThem()
    {
        Assert.True(new AvaloniaLogSink(null).IsEnabled(LogEventLevel.Warning, LogArea.Binding));
        Assert.False(new AvaloniaLogSink(null).IsEnabled(LogEventLevel.Debug, LogArea.Binding));
        Assert.True(new AvaloniaLogSink(new RecordingSink()).IsEnabled(LogEventLevel.Debug, LogArea.Binding));
    }

    [Fact]
    public void PassesMessagesOnToThePreviousSink()
    {
        var inner = new RecordingSink();
        var sink = new AvaloniaLogSink(inner);

        sink.Log(LogEventLevel.Debug, LogArea.Layout, this, "Measured {Control}", "Button");
        sink.Log(LogEventLevel.Error, LogArea.Binding, null, "Failed");

        Assert.Equal(["Debug Layout Measured {Control}", "Error Binding Failed"], inner.Messages);
    }

    private sealed class RecordingSink : ILogSink
    {
        public List<string> Messages { get; } = [];

        public bool IsEnabled(LogEventLevel level, string area) => true;

        public void Log(LogEventLevel level, string area, object? source, string messageTemplate) =>
            Messages.Add($"{level} {area} {messageTemplate}");

        public void Log(LogEventLevel level, string area, object? source, string messageTemplate,
            params object?[] propertyValues) =>
            Messages.Add($"{level} {area} {messageTemplate}");
    }
}
