using DesktopGridfinity.Core.Services;

namespace DesktopGridfinity.Core.Tests.Services;

public sealed class InstallFilesTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"InstallFilesTests_{Guid.NewGuid():N}");

    public InstallFilesTests() => Directory.CreateDirectory(_dir);

    /// <summary>Copies the way Windows CopyFile does: overwriting a read-only file is refused.</summary>
    private static void WindowsLikeCopy(string from, string to)
    {
        if (File.Exists(to) && File.GetAttributes(to).HasFlag(FileAttributes.ReadOnly))
            throw new UnauthorizedAccessException($"Access to the path '{to}' is denied.");
        File.Copy(from, to, overwrite: true);
    }

    private string Write(string name, string content)
    {
        var path = Path.Combine(_dir, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
        return path;
    }

    private static bool IsReadOnly(string path) => File.GetAttributes(path).HasFlag(FileAttributes.ReadOnly);

    [Fact]
    public void ReplaceFile_OverwritesAReadOnlyCopy()
    {
        var source = Write("new/Setup.exe", "v2");
        var dest = Write("install/Setup.exe", "v1");
        File.SetAttributes(dest, FileAttributes.ReadOnly);

        var result = InstallFiles.ReplaceFile(source, dest, WindowsLikeCopy);

        Assert.Equal(ReplaceResult.Replaced, result);
        Assert.Equal("v2", File.ReadAllText(dest));
        Assert.False(IsReadOnly(dest));
    }

    [Fact]
    public void ReplaceFile_LeavesTheNewCopyWritable_SoTheNextUpgradeWorks()
    {
        var source = Write("new/Setup.exe", "v2");
        File.SetAttributes(source, FileAttributes.ReadOnly);
        var dest = Path.Combine(_dir, "install", "Setup.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(dest)!);

        InstallFiles.ReplaceFile(source, dest, WindowsLikeCopy);

        Assert.False(IsReadOnly(dest));
        File.SetAttributes(source, FileAttributes.Normal);
    }

    [Fact]
    public void ReplaceFile_MovesALockedCopyAside()
    {
        var source = Write("new/Setup.exe", "v2");
        var dest = Write("install/Setup.exe", "v1");
        var locked = dest;

        var result = InstallFiles.ReplaceFile(source, dest, (from, to) =>
        {
            if (to == locked && File.Exists(to)) throw new IOException("The file is in use.");
            File.Copy(from, to, overwrite: true);
        });

        Assert.Equal(ReplaceResult.ReplacedAfterMovingOldAside, result);
        Assert.Equal("v2", File.ReadAllText(dest));
        var aside = Assert.Single(Directory.GetFiles(Path.GetDirectoryName(dest)!, "Setup.exe.*.old"));
        Assert.Equal("v1", File.ReadAllText(aside));
    }

    [Fact]
    public void ReplaceFile_ReportsFailure_AndKeepsTheOldCopy_WhenNothingWorks()
    {
        var source = Write("new/Setup.exe", "v2");
        var dest = Write("install/Setup.exe", "v1");

        var result = InstallFiles.ReplaceFile(source, dest, (_, _) => throw new UnauthorizedAccessException("denied"));

        Assert.Equal(ReplaceResult.Failed, result);
        Assert.Equal("v1", File.ReadAllText(dest));
        Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(dest)!, "*.old"));
    }

    [Fact]
    public void ReplaceFile_RemovesOldCopiesLeftByAnEarlierUpgrade()
    {
        var source = Write("new/Setup.exe", "v2");
        var dest = Write("install/Setup.exe", "v1");
        var stale = Write("install/Setup.exe.0123abcd.old", "v0");

        InstallFiles.ReplaceFile(source, dest, WindowsLikeCopy);

        Assert.False(File.Exists(stale));
    }

    [Fact]
    public void ClearBlockingAttributes_MakesEveryFileInTheTreeWritable()
    {
        var a = Write("install/DesktopGridfinity.exe", "a");
        var b = Write("install/runtimes/win-x64/native/x.dll", "b");
        File.SetAttributes(a, FileAttributes.ReadOnly);
        File.SetAttributes(b, FileAttributes.ReadOnly);

        InstallFiles.ClearBlockingAttributes(Path.Combine(_dir, "install"));

        Assert.False(IsReadOnly(a));
        Assert.False(IsReadOnly(b));
    }

    [Fact]
    public void ClearBlockingAttributes_IgnoresAMissingFolder() =>
        InstallFiles.ClearBlockingAttributes(Path.Combine(_dir, "does-not-exist"));

    public void Dispose()
    {
        foreach (var f in Directory.EnumerateFiles(_dir, "*", SearchOption.AllDirectories))
            File.SetAttributes(f, FileAttributes.Normal);
        Directory.Delete(_dir, recursive: true);
    }
}
