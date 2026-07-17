using MSIXplainer.Services;
using Xunit;

namespace MSIXplainer.Core.Tests;

public class TerminalLauncherTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void GetLaunchOptions_BlankPath_ReturnsEmpty(string? path)
    {
        Assert.Empty(TerminalLauncher.GetLaunchOptions(path));
    }

    [Fact]
    public void GetLaunchOptions_OrdersWindowsTerminalFirstThenPowerShellThenCmd()
    {
        var options = TerminalLauncher.GetLaunchOptions(@"C:\apps\myapp");

        Assert.Equal(3, options.Count);
        Assert.Equal("wt.exe", options[0].FileName);
        Assert.Equal("powershell.exe", options[1].FileName);
        Assert.Equal("cmd.exe", options[2].FileName);
    }

    [Fact]
    public void GetLaunchOptions_WindowsTerminal_EncodesFolderInQuotedDArgument()
    {
        var wt = TerminalLauncher.GetLaunchOptions(@"C:\apps\my app").First();

        Assert.Equal("-d \"C:\\apps\\my app\"", wt.Arguments);
        Assert.Null(wt.WorkingDirectory);
    }

    [Fact]
    public void GetLaunchOptions_PowerShellAndCmd_UseWorkingDirectory()
    {
        var options = TerminalLauncher.GetLaunchOptions(@"C:\apps\myapp");

        Assert.Equal(@"C:\apps\myapp", options[1].WorkingDirectory);
        Assert.Equal("-NoExit", options[1].Arguments);

        Assert.Equal(@"C:\apps\myapp", options[2].WorkingDirectory);
        Assert.Null(options[2].Arguments);
    }

    [Fact]
    public void GetLaunchOptions_TrimsTrailingSeparator()
    {
        var wt = TerminalLauncher.GetLaunchOptions(@"C:\apps\myapp\").First();

        Assert.Equal("-d \"C:\\apps\\myapp\"", wt.Arguments);
    }
}
