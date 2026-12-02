using PenShelf.App.Diagnostics;

namespace PenShelf.App.UnitTests;

public sealed class ProblemReportTests
{
    private const string Profile = @"C:\Users\Jana Novakova";

    [Fact]
    public void Redact_HidesTheProfileFolder_InBothSlashStyles_IgnoringCase()
    {
        var text = @"Could not read 'c:\users\jana novakova\AppData\Local\PenShelf\catalog.json' (C:/Users/Jana Novakova/x)";

        var redacted = ProblemReport.Redact(text, Profile);

        Assert.DoesNotContain("Jana", redacted, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(@"%USERPROFILE%\AppData\Local\PenShelf\catalog.json", redacted);
        Assert.Contains("%USERPROFILE%/x", redacted);
    }

    [Fact]
    public void Build_ContainsSystemErrorAndLog_WithoutTheUserName()
    {
        var error = Throw(new IOException($@"Access to '{Profile}\AppData\Local\PenShelf\books' is denied."));

        var report = ProblemReport.Build(error, ["line 1", $@"line 2 {Profile}\x"],
            new DateTimeOffset(2026, 12, 2, 10, 0, 0, TimeSpan.FromHours(1)), Profile);

        Assert.StartsWith("PenShelf problem report", report);
        Assert.Contains("Created: 2026-12-02 10:00:00 +01:00", report);
        Assert.Contains("OS: ", report);
        Assert.Contains("== Error ==", report);
        Assert.Contains("System.IO.IOException", report);
        Assert.Contains(nameof(Throw), report); // stack trace
        Assert.Contains("== Log (last 2 lines) ==", report);
        Assert.Contains(@"line 2 %USERPROFILE%\x", report);
        Assert.DoesNotContain("Jana", report);
    }

    [Fact]
    public void Build_WithoutErrorOrLog_HasOnlyTheSystem()
    {
        var report = ProblemReport.Build(null, [], DateTimeOffset.Now, Profile);

        Assert.DoesNotContain("== Error ==", report);
        Assert.DoesNotContain("== Log", report);
        Assert.Contains("PenShelf: ", report);
    }

    [Fact]
    public void IssueUrl_IsPrefilled_AndFitsTheLimit_EvenWithAHugeError()
    {
        var error = Throw(new InvalidOperationException("Boom in " + Profile + new string('x', 20_000)));

        var url = ProblemReport.IssueUrl(error, Profile, maxLength: 3000);

        Assert.StartsWith(ProblemReport.NewIssueUrl + "?title=Crash%3A%20InvalidOperationException", url);
        Assert.True(url.Length <= 3000, $"length {url.Length}");
        Assert.DoesNotContain("Jana", Uri.UnescapeDataString(url));
        Assert.Contains("body=", url);
    }

    [Fact]
    public void IssueUrl_WithoutError_HasAnEmptyTitle_AndNoErrorSection()
    {
        var url = ProblemReport.IssueUrl(null, Profile, culture: English);

        Assert.StartsWith(ProblemReport.NewIssueUrl + "?title=&body=", url);
        Assert.DoesNotContain("**Error**", Body(url));
    }

    [Fact]
    public void IssueUrl_IsInTheUiLanguage_WithAHiddenHintWhereToWrite()
    {
        var error = Throw(new InvalidOperationException("Boom"));

        var czech = Body(ProblemReport.IssueUrl(error, Profile, culture: Czech));
        var english = Body(ProblemReport.IssueUrl(error, Profile, culture: English));

        Assert.StartsWith("**Co se stalo:**\n\n<!-- Popište, co jste dělali", czech.ReplaceLineEndings("\n"));
        Assert.Contains("**Systém**", czech);
        Assert.Contains("**Chyba**", czech);
        Assert.Contains("„Zkopírovat report“", czech); // the button the user sees
        Assert.StartsWith("**What happened:**\n\n<!-- Describe what you were doing", english.ReplaceLineEndings("\n"));
        Assert.Contains("**Error**", english);
        Assert.Contains("“Copy report”", english);
        // The hint must stay one HTML comment, or GitHub would show the rest of the body as part of it.
        Assert.Equal(1, czech.Split("-->").Length - 1);
    }

    private static readonly System.Globalization.CultureInfo Czech = new("cs-CZ");
    private static readonly System.Globalization.CultureInfo English = new("en-US");

    private static string Body(string url) =>
        Uri.UnescapeDataString(url[(url.IndexOf("&body=", StringComparison.Ordinal) + 6)..]);

    [Fact]
    public void ReadLogTail_ReturnsTheLastLinesOfTheNewestLog()
    {
        var dir = Path.Combine(AppContext.BaseDirectory, "logs-tmp", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var old = Path.Combine(dir, AppLog.FilePrefix + "20261201.log");
            File.WriteAllLines(old, ["old"]);
            File.SetLastWriteTimeUtc(old, DateTime.UtcNow.AddDays(-1));
            File.WriteAllLines(Path.Combine(dir, AppLog.FilePrefix + "20261202.log"),
                Enumerable.Range(1, 10).Select(i => $"line {i}"));

            Assert.Equal(["line 8", "line 9", "line 10"], ProblemReport.ReadLogTail(dir, lines: 3));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void ReadLogTail_WithoutLogs_IsEmpty()
    {
        Assert.Empty(ProblemReport.ReadLogTail(null));
        Assert.Empty(ProblemReport.ReadLogTail(Path.Combine(AppContext.BaseDirectory, "no-such-folder")));
    }

    /// <summary>A real throw, so the exception has a stack trace.</summary>
    private static Exception Throw(Exception ex)
    {
        try
        {
            throw ex;
        }
        catch (Exception caught)
        {
            return caught;
        }
    }
}
