using System.Text.Json;
using System.Text.Json.Serialization;
using DesktopGridfinity.Core.Models;

namespace DesktopGridfinity.Core.Services;

/// <summary>
/// Persists application configuration atomically with backup fallback recovery.
/// </summary>
public sealed class ConfigManager
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    private readonly object _syncLock = new();

    public string ConfigDirectory { get; }
    public string ConfigFilePath { get; }
    public string BackupFilePath { get; }

    public ConfigManager(string? customDirectory = null)
    {
        ConfigDirectory = string.IsNullOrWhiteSpace(customDirectory)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DesktopGridfinity")
            : customDirectory;

        ConfigFilePath = Path.Combine(ConfigDirectory, "config.json");
        BackupFilePath = Path.Combine(ConfigDirectory, "config.json.bak");
    }

    public AppConfig Load()
    {
        lock (_syncLock)
        {
            if (TryDeserialize(ConfigFilePath, out var primary))
                return NormalizeLoadedConfig(primary);

            if (TryDeserialize(BackupFilePath, out var backup))
                return NormalizeLoadedConfig(backup);

            var fallback = CreateDefaultConfig();
            Save(fallback);
            return fallback;
        }
    }

    public void Save(AppConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);

        lock (_syncLock)
        {
            Directory.CreateDirectory(ConfigDirectory);
            var tempPath = Path.Combine(ConfigDirectory, $"config.json.{Guid.NewGuid():N}.tmp");

            try
            {
                var json = JsonSerializer.Serialize(config, JsonOptions);
                using (var fs = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
                using (var writer = new StreamWriter(fs))
                {
                    writer.Write(json);
                    writer.Flush();
                    fs.Flush(flushToDisk: true);
                }

                if (File.Exists(ConfigFilePath))
                {
                    File.Replace(tempPath, ConfigFilePath, BackupFilePath, ignoreMetadataErrors: true);
                }
                else
                {
                    File.Move(tempPath, ConfigFilePath);
                    File.Copy(ConfigFilePath, BackupFilePath, overwrite: true);
                }
            }
            finally
            {
                if (File.Exists(tempPath))
                {
                    try { File.Delete(tempPath); } catch { /* Best-effort temp cleanup */ }
                }
            }
        }
    }

    public static AppConfig CreateDefaultConfig()
    {
        var workspaceTabId = Guid.NewGuid().ToString("N");
        var toolsTabId = Guid.NewGuid().ToString("N");
        var downloadsPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        var desktopPath = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        var windowsDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var systemDir = Environment.SystemDirectory;
        var notepadPath = Path.Combine(systemDir, "notepad.exe");
        var explorerPath = Path.Combine(windowsDir, "explorer.exe");

        return new AppConfig
        {
            Gridfinities =
            [
                new GridfinityConfig
                {
                    Title = "Workspace & Quick Launch",
                    NormalizedBounds = new NormalizedRect(0.02, 0.04, 0.25, 0.44),
                    ActiveTabId = workspaceTabId,
                    ActiveResizeEdge = ResizeEdge.Right,
                    Tabs =
                    [
                        new GridfinityTab
                        {
                            Id = workspaceTabId,
                            Title = "Shortcuts",
                            Items =
                            [
                                new GridfinityItem
                                {
                                    Name = "Desktop Folder",
                                    TargetPath = desktopPath,
                                    IsFolder = true
                                }
                            ]
                        },
                        new GridfinityTab
                        {
                            Id = toolsTabId,
                            Title = "Utilities",
                            Items =
                            [
                                new GridfinityItem
                                {
                                    Name = "Notepad",
                                    TargetPath = File.Exists(notepadPath) ? notepadPath : "notepad.exe"
                                },
                                new GridfinityItem
                                {
                                    Name = "Explorer",
                                    TargetPath = File.Exists(explorerPath) ? explorerPath : "explorer.exe"
                                }
                            ]
                        }
                    ]
                },
                new GridfinityConfig
                {
                    Title = "Downloads Portal",
                    NormalizedBounds = new NormalizedRect(0.02, 0.52, 0.25, 0.40),
                    ActiveResizeEdge = ResizeEdge.Right,
                    Tabs =
                    [
                        new GridfinityTab
                        {
                            Title = "Downloads",
                            FolderPortalPath = Directory.Exists(downloadsPath) ? downloadsPath : null
                        }
                    ]
                }
            ]
        };
    }

    private static AppConfig NormalizeLoadedConfig(AppConfig cfg)
    {
        cfg.Gridfinities ??= [];
        cfg.MonitorProfiles ??= new();
        cfg.QuickHideHotkey ??= new();
        cfg.QuickHideButton ??= new();
        cfg.GlobalOpacity = Math.Clamp(cfg.GlobalOpacity, 0.05, 1.0);
        cfg.SnapDistanceDip = Math.Clamp(cfg.SnapDistanceDip, 0.0, 48.0);

        var systemDir = Environment.SystemDirectory;
        var windowsDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);

        foreach (var g in cfg.Gridfinities)
        {
            g.Tabs ??= [];
            if (g.Tabs.Count == 0)
                g.Tabs.Add(new GridfinityTab { Title = "General" });

            if (string.IsNullOrWhiteSpace(g.ActiveTabId) || !g.Tabs.Any(t => t.Id == g.ActiveTabId))
                g.ActiveTabId = g.Tabs[0].Id;
            g.Appearance ??= new GridfinityAppearance();

            foreach (var tab in g.Tabs)
            {
                tab.Items ??= [];
                foreach (var item in tab.Items)
                {
                    if (string.Equals(item.TargetPath, "notepad.exe", StringComparison.OrdinalIgnoreCase))
                    {
                        var full = Path.Combine(systemDir, "notepad.exe");
                        if (File.Exists(full)) item.TargetPath = full;
                    }
                    else if (string.Equals(item.TargetPath, "explorer.exe", StringComparison.OrdinalIgnoreCase))
                    {
                        var full = Path.Combine(windowsDir, "explorer.exe");
                        if (File.Exists(full)) item.TargetPath = full;
                    }
                }
            }
        }

        return cfg;
    }

    private static bool TryDeserialize(string path, out AppConfig config)
    {
        config = null!;
        if (!File.Exists(path))
            return false;

        try
        {
            var json = File.ReadAllText(path);
            var parsed = JsonSerializer.Deserialize<AppConfig>(json, JsonOptions);
            if (parsed is null)
                return false;

            config = parsed;
            return true;
        }
        catch
        {
            return false;
        }
    }
}
