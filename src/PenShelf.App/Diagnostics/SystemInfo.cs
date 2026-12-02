using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;

namespace PenShelf.App.Diagnostics;

/// <summary>What a problem report needs to know about the installation; no personal data.</summary>
public static class SystemInfo
{
    public static string AppVersion { get; } =
        typeof(SystemInfo).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? typeof(SystemInfo).Assembly.GetName().Version?.ToString()
        ?? "?";

    public static IReadOnlyList<(string Name, string Value)> Items() =>
    [
        ("PenShelf", AppVersion),
        ("OS", $"{RuntimeInformation.OSDescription} ({RuntimeInformation.OSArchitecture})"),
        ("Runtime", RuntimeInformation.FrameworkDescription),
        ("UI", CultureInfo.CurrentUICulture.Name),
    ];

    public static string OneLine() => string.Join(", ", Items().Select(i => $"{i.Name} {i.Value}"));
}
