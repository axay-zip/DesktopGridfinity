using DesktopGridfinity.Core.Services;

namespace DesktopGridfinity.Core.Tests;

public sealed class FolderPortalReaderTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"DesktopGridfinityPortal_{Guid.NewGuid():N}");

    public FolderPortalReaderTests() => Directory.CreateDirectory(_dir);

    private string Touch(string name)
    {
        var path = Path.Combine(_dir, name);
        File.WriteAllText(path, "x");
        return path;
    }

    [Fact]
    public void Read_ListsFoldersFirstThenFiles_EachSortedCaseInsensitively()
    {
        Touch("b.txt");
        Touch("A.txt");
        Directory.CreateDirectory(Path.Combine(_dir, "zdir"));
        Directory.CreateDirectory(Path.Combine(_dir, "Cdir"));

        var items = FolderPortalReader.Read(_dir);

        Assert.Equal(new[] { "Cdir", "zdir", "A.txt", "b.txt" }, items.Select(i => i.Name));
        Assert.Equal(new[] { true, true, false, false }, items.Select(i => i.IsFolder));
        Assert.Equal(Path.Combine(_dir, "Cdir"), items[0].TargetPath);
    }

    [Fact]
    public void Read_SkipsHiddenEntries()
    {
        Touch("visible.txt");
        var hidden = Touch(".secret");
        File.SetAttributes(hidden, File.GetAttributes(hidden) | FileAttributes.Hidden);

        var items = FolderPortalReader.Read(_dir);

        Assert.Equal(new[] { "visible.txt" }, items.Select(i => i.Name));
    }

    [Fact]
    public void Read_AppliesCaps()
    {
        for (var i = 0; i < 5; i++)
            Touch($"f{i}.txt");
        for (var i = 0; i < 4; i++)
            Directory.CreateDirectory(Path.Combine(_dir, $"d{i}"));

        var items = FolderPortalReader.Read(_dir, maxFolders: 2, maxFiles: 3);

        Assert.Equal(2, items.Count(i => i.IsFolder));
        Assert.Equal(3, items.Count(i => !i.IsFolder));
    }

    [Fact]
    public void Read_MissingFolder_ReturnsEmpty()
    {
        Assert.Empty(FolderPortalReader.Read(Path.Combine(_dir, "does-not-exist")));
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { /* best effort */ }
    }
}
