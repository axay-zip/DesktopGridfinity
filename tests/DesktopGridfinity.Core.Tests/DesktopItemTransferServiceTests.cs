using DesktopGridfinity.Core.Platform;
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

    [Fact]
    public void TryMoveEntry_FallsBackToCopyThenDelete_WhenMoveThrows()
    {
        var source = Path.Combine(_rootDir, "src", "Projects");
        Directory.CreateDirectory(Path.Combine(source, "sub"));
        File.WriteAllText(Path.Combine(source, "a.txt"), "A");
        File.WriteAllText(Path.Combine(source, "sub", "b.txt"), "B");
        var dest = Path.Combine(_rootDir, "dest", "Projects");

        var moved = DesktopItemTransferService.TryMoveEntry(source, dest, isFolder: true,
            directoryMove: (_, _) => throw CrossDevice());

        Assert.True(moved);
        Assert.False(Directory.Exists(source));
        Assert.Equal("A", File.ReadAllText(Path.Combine(dest, "a.txt")));
        Assert.Equal("B", File.ReadAllText(Path.Combine(dest, "sub", "b.txt")));
    }

    [Fact]
    public void TryMoveEntry_KeepsSource_WhenFallbackCopyFails()
    {
        var source = Path.Combine(_rootDir, "src", "Projects");
        Directory.CreateDirectory(source);
        File.WriteAllText(Path.Combine(source, "a.txt"), "A");
        File.WriteAllText(Path.Combine(source, "b.txt"), "B");
        var dest = Path.Combine(_rootDir, "dest", "Projects");

        var copies = 0;
        var moved = DesktopItemTransferService.TryMoveEntry(source, dest, isFolder: true,
            directoryMove: (_, _) => throw CrossDevice(),
            copyFile: (from, to) =>
            {
                if (++copies == 2) throw new IOException("Disk full");
                File.Copy(from, to);
            });

        Assert.False(moved);
        Assert.True(File.Exists(Path.Combine(source, "a.txt")));
        Assert.True(File.Exists(Path.Combine(source, "b.txt")));
        Assert.False(Directory.Exists(dest));
    }

    /// <summary>The exception <see cref="Directory.Move"/> throws for a cross-device move on the current OS.</summary>
    private static IOException CrossDevice() =>
        HostOsInfo.Current == HostOs.Windows
            ? new IOException("The system cannot move the file to a different disk drive.", unchecked((int)0x80070011))
            : new IOException("Invalid cross-device link", 18);

    [Fact]
    public void TryMoveEntry_LeavesEverythingInPlace_WhenMoveFailsForAnotherReason()
    {
        var source = Path.Combine(_rootDir, "src", "Projects");
        Directory.CreateDirectory(source);
        File.WriteAllText(Path.Combine(source, "open.docx"), "A");
        var dest = Path.Combine(_rootDir, "dest", "Projects");

        var copies = 0;
        var moved = DesktopItemTransferService.TryMoveEntry(source, dest, isFolder: true,
            directoryMove: (_, _) => throw new IOException("sharing violation", unchecked((int)0x80070020)),
            copyFile: (from, to) => { copies++; File.Copy(from, to); });

        Assert.False(moved);
        Assert.Equal(0, copies);
        Assert.True(File.Exists(Path.Combine(source, "open.docx")));
        Assert.False(Directory.Exists(dest));
    }

    [Fact]
    public void TryMoveEntry_Refuses_WhenDestinationIsInsideSource()
    {
        var source = Path.Combine(_rootDir, "src", "Projects");
        Directory.CreateDirectory(Path.Combine(source, "sub"));
        File.WriteAllText(Path.Combine(source, "a.txt"), "A");
        var dest = Path.Combine(source, "sub", "Projects");

        var copies = 0;
        var moved = DesktopItemTransferService.TryMoveEntry(source, dest, isFolder: true,
            directoryMove: (_, _) => throw CrossDevice(),
            copyFile: (from, to) => { copies++; File.Copy(from, to); });

        Assert.False(moved);
        Assert.Equal(0, copies);
        Assert.True(File.Exists(Path.Combine(source, "a.txt")));
        Assert.False(Directory.Exists(dest));
    }

    [Fact]
    public void TryMoveEntry_RestoresSource_WhenDeletingSourceFailsPartway()
    {
        var source = Path.Combine(_rootDir, "src", "Projects");
        Directory.CreateDirectory(Path.Combine(source, "sub"));
        File.WriteAllText(Path.Combine(source, "a.txt"), "A");
        File.WriteAllText(Path.Combine(source, "sub", "locked.txt"), "L");
        var dest = Path.Combine(_rootDir, "dest", "Projects");

        var moved = DesktopItemTransferService.TryMoveEntry(source, dest, isFolder: true,
            directoryMove: (_, _) => throw CrossDevice(),
            deleteDirectory: dir =>
            {
                File.Delete(Path.Combine(dir, "a.txt"));
                File.Delete(Path.Combine(dir, "sub", "locked.txt"));
                throw new IOException("locked");
            });

        Assert.False(moved);
        Assert.Equal("A", File.ReadAllText(Path.Combine(source, "a.txt")));
        Assert.Equal("L", File.ReadAllText(Path.Combine(source, "sub", "locked.txt")));
        Assert.False(Directory.Exists(dest));
    }

    [Theory]
    [InlineData(HostOs.Linux, 18, "/home/u/Desktop/a", "/media/usb/a", true)]
    [InlineData(HostOs.Linux, 13, "/home/u/Desktop/a", "/media/usb/a", false)]
    [InlineData(HostOs.MacOS, 18, "/Users/u/Desktop/a", "/Volumes/X/a", true)]
    [InlineData(HostOs.Windows, unchecked((int)0x80070011), @"C:\Users\u\Desktop\a", @"C:\data\a", true)]
    [InlineData(HostOs.Windows, unchecked((int)0x80131620), @"C:\Users\u\Desktop\a", @"D:\data\a", true)]
    [InlineData(HostOs.Windows, unchecked((int)0x80131620), @"C:\Users\u\Desktop\a", @"c:\data\a", false)]
    [InlineData(HostOs.Windows, unchecked((int)0x80070020), @"C:\Users\u\Desktop\a", @"C:\data\a", false)]
    [InlineData(HostOs.Windows, unchecked((int)0x80070005), @"C:\Users\u\Desktop\a", @"C:\data\a", false)]
    public void IsCrossDeviceFailure_OnlyMatchesRealCrossDeviceErrors(HostOs os, int hresult, string source, string dest, bool expected)
    {
        var ex = new IOException("x", hresult);
        Assert.Equal(expected, DesktopItemTransferService.IsCrossDeviceFailure(ex, source, dest, os));
    }

    public void Dispose()
    {
        if (Directory.Exists(_rootDir))
            Directory.Delete(_rootDir, recursive: true);
    }
}
