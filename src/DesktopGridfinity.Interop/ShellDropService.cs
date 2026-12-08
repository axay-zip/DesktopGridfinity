using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using DataFormats = System.Windows.DataFormats;
using IDataObject = System.Windows.IDataObject;

namespace DesktopGridfinity.Interop;

public sealed record DroppedShellEntry(string Path, bool IsFolder, bool IsFromDesktop);

/// <summary>
/// Extracts dropped filesystem paths and desktop shortcuts from FileDrop,
/// Shell IDList Array (CFSTR_SHELLIDLIST), and URL drag payloads.
/// </summary>
public static class ShellDropService
{
    private const string ShellIdListFormat = "Shell IDList Array";

    public static bool CanAcceptDrop(IDataObject data)
    {
        return data.GetDataPresent(DataFormats.FileDrop) ||
               data.GetDataPresent(ShellIdListFormat);
    }

    public static IReadOnlyList<DroppedShellEntry> ExtractDroppedEntries(IDataObject data)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var entries = new List<DroppedShellEntry>();

        if (data.GetDataPresent(DataFormats.FileDrop) &&
            data.GetData(DataFormats.FileDrop) is string[] filePaths)
        {
            foreach (var raw in filePaths)
                AddIfValid(raw, seen, entries);
        }

        if (entries.Count == 0 && data.GetDataPresent(ShellIdListFormat))
        {
            foreach (var path in ExtractPathsFromShellIdList(data))
                AddIfValid(path, seen, entries);
        }

        return entries;
    }

    public static bool IsDesktopPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return false;

        var parent = Path.GetDirectoryName(path.TrimEnd(Path.DirectorySeparatorChar));
        if (string.IsNullOrWhiteSpace(parent))
            return false;

        var userDesktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        var publicDesktop = Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);

        return string.Equals(parent, userDesktop, StringComparison.OrdinalIgnoreCase) ||
               string.Equals(parent, publicDesktop, StringComparison.OrdinalIgnoreCase);
    }

    private static void AddIfValid(string? rawPath, HashSet<string> seen, List<DroppedShellEntry> entries)
    {
        if (string.IsNullOrWhiteSpace(rawPath))
            return;

        var trimmed = rawPath.Trim();
        if (!File.Exists(trimmed) && !Directory.Exists(trimmed))
            return;

        if (!seen.Add(trimmed))
            return;

        entries.Add(new DroppedShellEntry(
            trimmed,
            Directory.Exists(trimmed),
            IsDesktopPath(trimmed)));
    }

    private static IReadOnlyList<string> ExtractPathsFromShellIdList(IDataObject data)
    {
        var results = new List<string>();
        if (data.GetData(ShellIdListFormat) is not MemoryStream ms)
            return results;

        var bytes = ms.ToArray();
        if (bytes.Length < 8)
            return results;

        var handle = GCHandle.Alloc(bytes, GCHandleType.Pinned);
        try
        {
            var basePtr = handle.AddrOfPinnedObject();
            var count = Marshal.ReadInt32(basePtr, 0);
            if (count <= 0 || count > 512)
                return results;

            var parentOffset = Marshal.ReadInt32(basePtr, 4);
            var parentPidl = IntPtr.Add(basePtr, parentOffset);

            for (var i = 1; i <= count; i++)
            {
                var childOffset = Marshal.ReadInt32(basePtr, 4 + (i * 4));
                if (childOffset <= 0 || childOffset >= bytes.Length)
                    continue;

                var childPidl = IntPtr.Add(basePtr, childOffset);
                var combined = NativeMethods.ILCombine(parentPidl, childPidl);
                if (combined == IntPtr.Zero)
                    continue;

                try
                {
                    var sb = new StringBuilder(1024);
                    if (NativeMethods.SHGetPathFromIDListW(combined, sb) && sb.Length > 0)
                        results.Add(sb.ToString());
                }
                finally
                {
                    NativeMethods.ILFree(combined);
                }
            }
        }
        finally
        {
            handle.Free();
        }

        return results;
    }
}
