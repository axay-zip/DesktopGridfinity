using DesktopGridfinity.Core.Platform;
using DesktopGridfinity.CrossPlatform.Platform;
using DesktopGridfinity.CrossPlatform.Platform.Linux;

namespace DesktopGridfinity.CrossPlatform.Tests.Platform;

public sealed class ProcessCommandsTests
{
    private const string TrickyPath = "/home/u/My \"Docs\"/résumé.pdf";

    [Theory]
    [InlineData(HostOs.Linux, "xdg-open")]
    [InlineData(HostOs.MacOS, "open")]
    public void BuildOpen_PassesPathAsSingleArgument(HostOs os, string program)
    {
        var psi = ProcessCommands.BuildOpen(os, TrickyPath, null, isExecutable: false);

        Assert.Equal(program, psi.FileName);
        Assert.Equal(new[] { TrickyPath }, psi.ArgumentList);
        Assert.Equal(string.Empty, psi.Arguments);
        Assert.False(psi.UseShellExecute);
    }

    [Fact]
    public void BuildOpen_MacOS_WithArguments_UsesArgsSeparator()
    {
        var psi = ProcessCommands.BuildOpen(HostOs.MacOS, "/Applications/Tool.app", "--verbose \"two words\"", isExecutable: false);

        Assert.Equal("open", psi.FileName);
        Assert.Equal(new[] { "/Applications/Tool.app", "--args", "--verbose", "two words" }, psi.ArgumentList);
    }

    [Fact]
    public void BuildOpen_Linux_TrustedDesktopFile_UsesGioLaunch()
    {
        var psi = ProcessCommands.BuildOpen(HostOs.Linux, "/home/u/Desktop/firefox.desktop", null, isExecutable: true);

        Assert.Equal("gio", psi.FileName);
        Assert.Equal(new[] { "launch", "/home/u/Desktop/firefox.desktop" }, psi.ArgumentList);
    }

    [Fact]
    public void BuildOpen_Linux_UntrustedDesktopFile_IsOpenedNotRun()
    {
        var psi = ProcessCommands.BuildOpen(HostOs.Linux, "/home/u/Downloads/invoice.pdf.desktop", null, isExecutable: false);

        Assert.Equal("xdg-open", psi.FileName);
        Assert.Equal(new[] { "/home/u/Downloads/invoice.pdf.desktop" }, psi.ArgumentList);
    }

    [Theory]
    [InlineData("/home/u/Downloads/invoice.pdf.desktop", false, false)]
    [InlineData("/home/u/Downloads/invoice.pdf.desktop", true, true)]
    [InlineData("/usr/share/applications/firefox.desktop", false, true)]
    [InlineData("/home/u/.local/share/applications/tool.desktop", false, true)]
    [InlineData("/usr/share/applications-evil/x.desktop", false, false)]
    public void IsTrustedDesktopEntry_RequiresExecBitOrApplicationsDir(string path, bool userExec, bool expected)
    {
        var mode = UnixFileMode.UserRead | UnixFileMode.UserWrite | (userExec ? UnixFileMode.UserExecute : 0);
        var appDirs = new[] { "/usr/share/applications", "/home/u/.local/share/applications" };

        Assert.Equal(expected, LinuxPlatformServices.IsTrustedDesktopEntry(path, mode, appDirs));
    }

    [Fact]
    public void BuildReveal_Linux_EscapesCommasSoDbusSendKeepsOneItem()
    {
        var psi = ProcessCommands.BuildReveal(HostOs.Linux, "/home/u/Smith, J.pdf");

        Assert.Contains("array:string:file:///home/u/Smith%2C%20J.pdf", psi.ArgumentList);
    }

    [Fact]
    public void BuildReveal_Linux_AsksForAReplySoAMissingFileManagerFails()
    {
        var psi = ProcessCommands.BuildReveal(HostOs.Linux, "/home/u/a.txt");

        Assert.Contains("--print-reply", psi.ArgumentList);
    }

    [Fact]
    public void BuildOpen_Linux_Executable_RunsItWithSplitArguments()
    {
        var psi = ProcessCommands.BuildOpen(HostOs.Linux, "/opt/tool/run me", "-a 'b c'", isExecutable: true);

        Assert.Equal("/opt/tool/run me", psi.FileName);
        Assert.Equal(new[] { "-a", "b c" }, psi.ArgumentList);
    }

    [Fact]
    public void BuildReveal_Linux_EncodesFileUri()
    {
        var psi = ProcessCommands.BuildReveal(HostOs.Linux, "/home/u/My Files/a.txt");

        Assert.Equal("dbus-send", psi.FileName);
        Assert.Equal(new[]
        {
            "--session", "--print-reply", "--dest=org.freedesktop.FileManager1", "--type=method_call",
            "/org/freedesktop/FileManager1", "org.freedesktop.FileManager1.ShowItems",
            "array:string:file:///home/u/My%20Files/a.txt", "string:"
        }, psi.ArgumentList);
    }

    [Fact]
    public void BuildReveal_MacOS_UsesOpenR()
    {
        var psi = ProcessCommands.BuildReveal(HostOs.MacOS, TrickyPath);
        Assert.Equal("open", psi.FileName);
        Assert.Equal(new[] { "-R", TrickyPath }, psi.ArgumentList);
    }

    [Theory]
    [InlineData(null, new string[0])]
    [InlineData("  ", new string[0])]
    [InlineData("a b", new[] { "a", "b" })]
    [InlineData("\"a b\" c", new[] { "a b", "c" })]
    [InlineData("'it''s'", new[] { "its" })]
    public void SplitArguments_HandlesQuotes(string? input, string[] expected) =>
        Assert.Equal(expected, ProcessCommands.SplitArguments(input));
}
