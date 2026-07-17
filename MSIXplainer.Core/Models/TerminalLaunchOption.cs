namespace MSIXplainer.Models;

/// <summary>
/// A single terminal launch candidate produced by
/// <see cref="Services.TerminalLauncher"/>. The UI layer maps this onto a
/// <c>ProcessStartInfo</c> with <c>UseShellExecute = true</c>.
/// </summary>
/// <param name="FileName">Executable to launch (e.g. <c>wt.exe</c>).</param>
/// <param name="Arguments">Command-line arguments, or <c>null</c> for none.</param>
/// <param name="WorkingDirectory">
/// Working directory to start in, or <c>null</c> when the folder is already
/// encoded in <paramref name="Arguments"/> (as it is for Windows Terminal).
/// </param>
public sealed record TerminalLaunchOption(string FileName, string? Arguments, string? WorkingDirectory);
