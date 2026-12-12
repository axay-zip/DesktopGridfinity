using DesktopGridfinity.Core.Platform;
using DesktopGridfinity.CrossPlatform.Platform;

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
    public void BuildOpen_Linux_DesktopFile_UsesGioLaunch()
    {
        var psi = ProcessCommands.BuildOpen(HostOs.Linux, "/home/u/Desktop/firefox.desktop", null, isExecutable: false);

        Assert.Equal("gio", psi.FileName);
        Assert.Equal(new[] { "launch", "/home/u/Desktop/firefox.desktop" }, psi.ArgumentList);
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
            "--session", "--dest=org.freedesktop.FileManager1", "--type=method_call",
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
