using System.Text.Json;
using System.Text.Json.Serialization;
using DesktopGridfinity.Core.Models;
using DesktopGridfinity.Core.Platform;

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
            ? AppPaths.DataRoot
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

    public static AppConfig CreateDefaultConfig() =>
        DefaultConfigFactory.Create(HostOsInfo.Current, SystemFolders.Current(), p => File.Exists(p) || Directory.Exists(p));

    private static AppConfig NormalizeLoadedConfig(AppConfig cfg)
    {
        cfg.Gridfinities ??= [];
        cfg.MonitorProfiles ??= new();
        cfg.QuickHideHotkey ??= new();
        cfg.QuickHideButton ??= new();
        cfg.GlobalOpacity = Math.Clamp(cfg.GlobalOpacity, 0.05, 1.0);
        cfg.SnapDistanceDip = Math.Clamp(cfg.SnapDistanceDip, 0.0, 48.0);

        // Bare "notepad.exe"/"explorer.exe" from a first run without full paths: Windows-only fix-up.
        var isWindows = HostOsInfo.Current == HostOs.Windows;
        var systemDir = isWindows ? Environment.SystemDirectory : "";
        var windowsDir = isWindows ? Environment.GetFolderPath(Environment.SpecialFolder.Windows) : "";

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
                    if (!isWindows)
                        continue;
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
