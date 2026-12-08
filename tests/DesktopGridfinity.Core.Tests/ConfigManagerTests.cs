using DesktopGridfinity.Core.Models;
using DesktopGridfinity.Core.Services;

namespace DesktopGridfinity.Core.Tests;

public sealed class ConfigManagerTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"DesktopGridfinityTests_{Guid.NewGuid():N}");

    [Fact]
    public void SaveAndLoad_RoundTripsConfigAtomicallyWithBackup()
    {
        var manager = new ConfigManager(_tempDir);
        var config = ConfigManager.CreateDefaultConfig();
        config.ThemeMode = AppThemeMode.Dark;
        config.GlobalBackdrop = BackdropMaterial.Mica;
        config.QuickHideHotkey.DisplayText = "Ctrl + Shift + H";
        config.QuickHideButton.IsVisible = true;
        config.Gridfinities[0].ActiveResizeEdge = ResizeEdge.Bottom;

        manager.Save(config);
        manager.Save(config);

        Assert.True(File.Exists(manager.ConfigFilePath));
        Assert.True(File.Exists(manager.BackupFilePath));

        var loaded = manager.Load();
        Assert.Equal(AppThemeMode.Dark, loaded.ThemeMode);
        Assert.Equal(BackdropMaterial.Mica, loaded.GlobalBackdrop);
        Assert.Equal("Ctrl + Shift + H", loaded.QuickHideHotkey.DisplayText);
        Assert.Equal(ResizeEdge.Bottom, loaded.Gridfinities[0].ActiveResizeEdge);
        Assert.NotEmpty(loaded.Gridfinities);
    }

    [Fact]
    public void Load_RecoversFromBackupWhenPrimaryConfigIsCorrupted()
    {
        var manager = new ConfigManager(_tempDir);
        var config = ConfigManager.CreateDefaultConfig();
        config.CustomAccentHex = "#00B7C3";
        manager.Save(config);

        File.WriteAllText(manager.ConfigFilePath, "{ corrupted json !!!");

        var recovered = manager.Load();
        Assert.Equal("#00B7C3", recovered.CustomAccentHex);
    }

    [Fact]
    public void Load_CreatesDefaultConfigWhenPrimaryAndBackupAreBothCorrupted()
    {
        Directory.CreateDirectory(_tempDir);
        var manager = new ConfigManager(_tempDir);
        File.WriteAllText(manager.ConfigFilePath, "{ bad");
        File.WriteAllText(manager.BackupFilePath, "{ also bad");

        var loaded = manager.Load();

        Assert.NotEmpty(loaded.Gridfinities);
        Assert.True(File.Exists(manager.ConfigFilePath));
    }

    [Fact]
    public void Load_NormalizesInvalidActiveTabIdAndNullCollections()
    {
        Directory.CreateDirectory(_tempDir);
        var manager = new ConfigManager(_tempDir);
        File.WriteAllText(manager.ConfigFilePath, """
        {
          "gridfinities": [
            {
              "title": "Sample",
              "activeTabId": "nonexistent-tab-id",
              "tabs": [
                { "id": "tab-1", "title": "Main", "items": null }
              ]
            }
          ]
        }
        """);

        var loaded = manager.Load();

        Assert.Single(loaded.Gridfinities);
        Assert.Equal("tab-1", loaded.Gridfinities[0].ActiveTabId);
        Assert.NotNull(loaded.Gridfinities[0].Tabs[0].Items);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }
}
