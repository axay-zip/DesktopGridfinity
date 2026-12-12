using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using DesktopGridfinity.Core.Models;

namespace DesktopGridfinity.CrossPlatform.Platform.MacOS;

/// <summary>Finder's icon for any path (or a custom image), rendered at the asked pixel size through AppKit.</summary>
[SupportedOSPlatform("macos")]
internal sealed class MacIcons
{
    private const nuint PngFileType = 4; // NSBitmapImageFileTypePNG

    private readonly ConcurrentDictionary<(string Path, int Size), Bitmap?> _cache = new();

    public async Task<Bitmap?> GetAsync(GridfinityItem item, int sizePx, CancellationToken ct)
    {
        var custom = item.CustomIconPath;
        var useCustom = !string.IsNullOrWhiteSpace(custom) && File.Exists(custom);
        var path = useCustom ? custom! : item.TargetPath;
        if (string.IsNullOrWhiteSpace(path)) return null;

        var key = ((useCustom ? "custom:" : "") + path, sizePx);
        if (_cache.TryGetValue(key, out var cached)) return cached;
        ct.ThrowIfCancellationRequested();

        // AppKit drawing must happen on the main thread, which is Avalonia's UI thread on macOS.
        var png = await Dispatcher.UIThread.InvokeAsync(() => RenderPng(path, sizePx, useCustom), DispatcherPriority.Background);
        Bitmap? bitmap = null;
        if (png is { Length: > 0 })
        {
            try { bitmap = new Bitmap(new MemoryStream(png)); }
            catch (Exception ex) { CrashLog.Write("MacIcons.Decode", ex); }
        }

        _cache[key] = bitmap;
        return bitmap;
    }

    private static byte[]? RenderPng(string path, int sizePx, bool fromImageFile)
    {
        var pool = ObjC.objc_autoreleasePoolPush();
        IntPtr ownedImage = IntPtr.Zero, rep = IntPtr.Zero;
        try
        {
            IntPtr image;
            if (fromImageFile)
            {
                ownedImage = ObjC.Send(ObjC.Send(ObjC.Class("NSImage"), ObjC.Sel("alloc")), ObjC.Sel("initWithContentsOfFile:"), ObjC.NSString(path));
                image = ownedImage;
            }
            else
            {
                var workspace = ObjC.Send(ObjC.Class("NSWorkspace"), ObjC.Sel("sharedWorkspace"));
                image = ObjC.Send(workspace, ObjC.Sel("iconForFile:"), ObjC.NSString(path));
            }

            if (image == IntPtr.Zero) return null;

            // Ask for a CGImage at the target size: AppKit picks the best representation (Retina sizes included).
            var rect = new CGRect(0, 0, sizePx, sizePx);
            var cgImage = ObjC.SendRect(image, ObjC.Sel("CGImageForProposedRect:context:hints:"), ref rect, IntPtr.Zero, IntPtr.Zero);
            if (cgImage == IntPtr.Zero) return null;

            rep = ObjC.Send(ObjC.Send(ObjC.Class("NSBitmapImageRep"), ObjC.Sel("alloc")), ObjC.Sel("initWithCGImage:"), cgImage);
            if (rep == IntPtr.Zero) return null;

            var props = ObjC.Send(ObjC.Class("NSDictionary"), ObjC.Sel("dictionary"));
            var data = ObjC.Send(rep, ObjC.Sel("representationUsingType:properties:"), PngFileType, props);
            if (data == IntPtr.Zero) return null;

            var length = (int)ObjC.SendNUInt(data, ObjC.Sel("length"));
            var bytes = ObjC.Send(data, ObjC.Sel("bytes"));
            if (length <= 0 || bytes == IntPtr.Zero) return null;

            var result = new byte[length];
            Marshal.Copy(bytes, result, 0, length);
            return result;
        }
        catch (Exception ex)
        {
            CrashLog.Write("MacIcons.Render", ex);
            return null;
        }
        finally
        {
            ObjC.Release(rep);
            ObjC.Release(ownedImage);
            ObjC.objc_autoreleasePoolPop(pool);
        }
    }
}
