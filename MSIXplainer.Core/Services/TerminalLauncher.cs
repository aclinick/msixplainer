using MSIXplainer.Models;

namespace MSIXplainer.Services;

/// <summary>
/// Builds an ordered list of terminal launch candidates for a folder. The UI
/// layer tries each candidate in turn until one starts, so a machine without
/// Windows Terminal still falls back to PowerShell and finally cmd.exe (both
/// of which ship with every supported Windows release).
/// </summary>
public static class TerminalLauncher
{
    /// <summary>
    /// Returns the terminals to try, most-preferred first, for opening
    /// <paramref name="folderPath"/>. Returns an empty list when the path is
    /// null/blank so callers can skip launching entirely.
    /// </summary>
    public static IReadOnlyList<TerminalLaunchOption> GetLaunchOptions(string? folderPath)
    {
        if (string.IsNullOrWhiteSpace(folderPath))
            return [];

        var path = folderPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        return
        [
            // Windows Terminal opens directly in the folder via -d.
            new TerminalLaunchOption("wt.exe", $"-d \"{path}\"", WorkingDirectory: null),
            // PowerShell always ships with Windows; -NoExit keeps the window open.
            new TerminalLaunchOption("powershell.exe", "-NoExit", WorkingDirectory: path),
            // cmd.exe is the last-resort fallback.
            new TerminalLaunchOption("cmd.exe", Arguments: null, WorkingDirectory: path),
        ];
    }
}
