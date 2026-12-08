using DesktopGridfinity.Core.Services;

namespace DesktopGridfinity.Core.Tests;

public sealed class DesktopItemTransferServiceTests : IDisposable
{
    private readonly string _rootDir = Path.Combine(Path.GetTempPath(), $"GridfinityTransferTests_{Guid.NewGuid():N}");

    [Fact]
    public void MoveAndRestore_RelocatesFileAndRestoresBackToDesktop()
    {
        var fakeDesktop = Path.Combine(_rootDir, "Desktop");
        var storage = Path.Combine(_rootDir, "Items", "panel1");
        Directory.CreateDirectory(fakeDesktop);

        var desktopShortcut = Path.Combine(fakeDesktop, "SampleTool.lnk");
        File.WriteAllText(desktopShortcut, "placeholder-shortcut-data");

        var imported = DesktopItemTransferService.ImportEntry(
            desktopShortcut,
            isFolder: false,
            isFromDesktop: true,
            moveFromDesktop: true,
            storageDir: storage);

        Assert.NotNull(imported);
        Assert.False(File.Exists(desktopShortcut));
        Assert.True(File.Exists(imported.TargetPath));
        Assert.Equal(desktopShortcut, imported.OriginalDesktopPath);
        Assert.Equal("SampleTool", imported.Name);

        var restored = DesktopItemTransferService.TryRestoreToDesktop(imported);

        Assert.True(restored);
        Assert.True(File.Exists(desktopShortcut));
        Assert.False(File.Exists(imported.TargetPath));
    }

    [Fact]
    public void CopyShortcut_LeavesDesktopIntactAndCopiesIntoStorage()
    {
        var fakeDesktop = Path.Combine(_rootDir, "Desktop");
        var storage = Path.Combine(_rootDir, "Items", "panel1");
        Directory.CreateDirectory(fakeDesktop);

        var desktopShortcut = Path.Combine(fakeDesktop, "Notes.lnk");
        File.WriteAllText(desktopShortcut, "placeholder-shortcut-data");

        var copied = DesktopItemTransferService.ImportEntry(
            desktopShortcut,
            isFolder: false,
            isFromDesktop: true,
            moveFromDesktop: false,
            storageDir: storage);

        Assert.NotNull(copied);
        Assert.True(File.Exists(desktopShortcut));
        Assert.True(File.Exists(copied.TargetPath));
        Assert.NotEqual(desktopShortcut, copied.TargetPath);
        Assert.Null(copied.OriginalDesktopPath);
    }

    [Fact]
    public void GetUniqueDestinationPath_AppendsCounterOnCollision()
    {
        Directory.CreateDirectory(_rootDir);
        var existing = Path.Combine(_rootDir, "App.lnk");
        File.WriteAllText(existing, "1");

        var next = DesktopItemTransferService.GetUniqueDestinationPath(_rootDir, "App.lnk");

        Assert.Equal(Path.Combine(_rootDir, "App (2).lnk"), next);
    }

    public void Dispose()
    {
        if (Directory.Exists(_rootDir))
            Directory.Delete(_rootDir, recursive: true);
    }
}
