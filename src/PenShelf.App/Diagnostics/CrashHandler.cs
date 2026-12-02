using System.Globalization;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using Microsoft.Extensions.Logging;
using PenShelf.App.Services;
using PenShelf.App.ViewModels;
using PenShelf.App.Views;

namespace PenShelf.App.Diagnostics;

/// <summary>
/// Catches errors nothing else handled: logs them, saves a report next to the log and offers it to the user.
/// Nothing is sent automatically.
/// </summary>
public static class CrashHandler
{
    /// <summary>Written when the process is dying; offered to the user at the next start.</summary>
    private const string PendingFile = "last-crash.txt";
    private const int KeptReports = 10;

    private static int _dialogShown;

    private static ILogger Log => AppLog.For("PenShelf.Crash");

    /// <summary>Errors outside the UI thread. Call as early as possible.</summary>
    public static void InstallProcessHandlers()
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            var ex = e.ExceptionObject as Exception ?? new Exception(Convert.ToString(e.ExceptionObject));
            Log.LogCritical(ex, "Unhandled exception; the application ends");
            SaveReport(BuildReport(ex), PendingFile);
            AppLog.Stop();
        };

        // A forgotten task's error would otherwise vanish without a trace.
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            Log.LogError(e.Exception, "Unobserved task exception");
            e.SetObserved();
        };
    }

    /// <summary>Errors on the UI thread: shows the report, then quits, so the app does not go on in a broken state.</summary>
    public static void InstallUiHandler(IClassicDesktopStyleApplicationLifetime desktop)
    {
        Dispatcher.UIThread.UnhandledException += (_, e) =>
        {
            Log.LogCritical(e.Exception, "Unhandled exception on the UI thread");
            e.Handled = true;
            // One window is enough; errors that follow from the first one are only logged.
            if (Interlocked.Exchange(ref _dialogShown, 1) == 1) return;

            var report = BuildReport(e.Exception);
            SaveReport(report, $"crash-{DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)}.txt");
            _ = ShowThenQuitAsync(desktop, e.Exception, report);
        };
    }

    /// <summary>The report of a crash from the previous run, or null; each one is offered only once.</summary>
    public static string? TakePendingReport()
    {
        if (AppLog.Directory is not { } dir) return null;
        var path = Path.Combine(dir, PendingFile);
        try
        {
            if (!File.Exists(path)) return null;
            var report = File.ReadAllText(path);
            File.Move(path, Path.Combine(dir, $"crash-{File.GetLastWriteTime(path).ToString(
                "yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)}.txt"), overwrite: true);
            return report;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.LogWarning(ex, "Could not read the report of the previous crash");
            return null;
        }
    }

    /// <summary>The report of the current state (version, system, end of the log) and of the error, if any.</summary>
    public static string BuildReport(Exception? error) =>
        ProblemReport.Build(error, ProblemReport.ReadLogTail(AppLog.Directory), DateTimeOffset.Now);

    private static async Task ShowThenQuitAsync(IClassicDesktopStyleApplicationLifetime desktop, Exception error,
        string report)
    {
        try
        {
            // Its own window, not an overlay: the main window may be what is broken.
            var window = new ProblemReportWindow();
            window.DataContext = new ProblemReportViewModel(ProblemReportKind.Crash, report,
                ProblemReport.IssueUrl(error), AppLog.Directory, new AvaloniaUrlLauncher(() => window),
                new TopLevelShell(() => window), window.Close);
            var closed = new TaskCompletionSource();
            window.Closed += (_, _) => closed.TrySetResult();
            window.Show();
            await closed.Task;
        }
        catch (Exception ex)
        {
            Log.LogError(ex, "The crash report window failed");
        }
        finally
        {
            desktop.Shutdown(1);
        }
    }

    private static void SaveReport(string report, string fileName)
    {
        if (AppLog.Directory is not { } dir) return;
        try
        {
            File.WriteAllText(Path.Combine(dir, fileName), report);
            foreach (var old in new DirectoryInfo(dir).EnumerateFiles("crash-*.txt")
                         .OrderByDescending(f => f.LastWriteTimeUtc).Skip(KeptReports))
                old.Delete();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Nowhere to write; the log has the error.
        }
    }
}
