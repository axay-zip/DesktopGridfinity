using System.Xml.Linq;

namespace DesktopGridfinity.CrossPlatform.Platform.MacOS;

/// <summary>Start at login through a per-user LaunchAgent (~/Library/LaunchAgents), which needs no permission prompt.</summary>
public sealed class MacAutostart : IAutostart
{
    public const string Label = "io.github.desktopgridfinity";

    private readonly string _plistPath;
    private readonly string _executablePath;

    public MacAutostart(string launchAgentsDirectory, string executablePath)
    {
        ArgumentException.ThrowIfNullOrEmpty(launchAgentsDirectory);
        ArgumentException.ThrowIfNullOrEmpty(executablePath);
        _plistPath = Path.Combine(launchAgentsDirectory, Label + ".plist");
        _executablePath = executablePath;
    }

    /// <summary>The real LaunchAgents folder and the running executable (inside the .app bundle when packaged).</summary>
    public static MacAutostart ForCurrentUser() => new(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "LaunchAgents"),
        Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "DesktopGridfinity"));

    public bool IsEnabled() => File.Exists(_plistPath);

    public void SetEnabled(bool enabled)
    {
        if (!enabled)
        {
            if (File.Exists(_plistPath)) File.Delete(_plistPath);
            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(_plistPath)!);
        var doc = new XDocument(
            new XDocumentType("plist", "-//Apple//DTD PLIST 1.0//EN", "http://www.apple.com/DTDs/PropertyList-1.0.dtd", null),
            new XElement("plist", new XAttribute("version", "1.0"),
                new XElement("dict",
                    new XElement("key", "Label"), new XElement("string", Label),
                    new XElement("key", "ProgramArguments"),
                    new XElement("array", new XElement("string", _executablePath), new XElement("string", "--minimized")),
                    new XElement("key", "RunAtLoad"), new XElement("true"),
                    new XElement("key", "ProcessType"), new XElement("string", "Interactive"))));
        var temp = _plistPath + ".tmp";
        doc.Save(temp);
        File.Move(temp, _plistPath, overwrite: true);
    }
}
