namespace DesktopGridfinity.Core.Services;

public enum ReplaceResult
{
    Replaced,
    ReplacedAfterMovingOldAside,
    Failed
}

/// <summary>
/// File steps of an upgrade install that must not fail just because an old file is read-only or in use.
/// Windows refuses to overwrite a read-only file even for its owner, and refuses to overwrite a running exe; it does
/// allow renaming a running exe.
/// </summary>
public static class InstallFiles
{
    private const FileAttributes Blocking = FileAttributes.ReadOnly | FileAttributes.Hidden | FileAttributes.System;

    /// <summary>
    /// Puts <paramref name="source"/> at <paramref name="destination"/>: clears read-only/hidden/system on the old
    /// copy, moves it aside if it is in use, and never throws. The new copy is left writable. On failure the old copy
    /// stays where it was.
    /// </summary>
    public static ReplaceResult ReplaceFile(string source, string destination, Action<string, string>? copy = null)
    {
        copy ??= (from, to) => File.Copy(from, to, overwrite: true);
        RemoveStaleAsideCopies(destination);

        try
        {
            ClearFile(destination);
            copy(source, destination);
            ClearFile(destination);
            return ReplaceResult.Replaced;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }

        string aside;
        try
        {
            aside = $"{destination}.{Guid.NewGuid().ToString("N")[..8]}.old";
            File.Move(destination, aside);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ReplaceResult.Failed;
        }

        try
        {
            copy(source, destination);
            ClearFile(destination);
            return ReplaceResult.ReplacedAfterMovingOldAside;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Put the old copy back so the install folder is as it was.
            try
            {
                if (File.Exists(destination)) File.Delete(destination);
                File.Move(aside, destination);
            }
            catch (Exception restoreEx) when (restoreEx is IOException or UnauthorizedAccessException)
            {
            }
            return ReplaceResult.Failed;
        }
    }

    /// <summary>Clears read-only/hidden/system on every file under <paramref name="folder"/> so they can be overwritten.</summary>
    public static void ClearBlockingAttributes(string folder)
    {
        if (!Directory.Exists(folder))
            return;

        foreach (var file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
        {
            try { ClearFile(file); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }

    private static void ClearFile(string path)
    {
        if (!File.Exists(path))
            return;
        var attributes = File.GetAttributes(path);
        if ((attributes & Blocking) != 0)
            File.SetAttributes(path, attributes & ~Blocking);
    }

    /// <summary>Old copies moved aside by an earlier upgrade; still locked ones are left for next time.</summary>
    private static void RemoveStaleAsideCopies(string destination)
    {
        var dir = Path.GetDirectoryName(destination);
        if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
            return;

        foreach (var stale in Directory.EnumerateFiles(dir, Path.GetFileName(destination) + ".*.old"))
        {
            try
            {
                ClearFile(stale);
                File.Delete(stale);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }
}
