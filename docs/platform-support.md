# Platform support

DesktopGridfinity ships as two apps that share `DesktopGridfinity.Core`:

- **Windows:** the WPF app (`src/DesktopGridfinity.App`). Full support; unchanged by the macOS/Linux work.
- **macOS and Linux:** the Avalonia app (`src/DesktopGridfinity.CrossPlatform`).

Features a platform can't support are **hidden** in Settings and menus, never shown broken.

## Status of this table

| Mark | Meaning |
|---|---|
| ✅ | Supported and verified |
| ✅* | Supported by design, **not yet verified on real hardware** |
| ⚠️ | Best effort: may not work on every setup |
| ❌ | Not supported: hidden in the app |

Columns marked *expected* were written before testing on that system. Please update this table after
testing on a real Mac or Linux desktop.

## Desktop features

| Feature | Windows | macOS 13+ (expected) | GNOME X11 (expected) | KDE X11 (expected) | GNOME Wayland (expected) | KDE Wayland (expected) |
|---|---|---|---|---|---|---|
| Pin to desktop layer (below app windows) | ✅ | ✅* `NSWindow` level above desktop icons | ✅* `_NET_WM_STATE_BELOW` | ✅* `_NET_WM_STATE_BELOW` | ⚠️ through XWayland; may float as a normal window | ⚠️ through XWayland |
| Visible on all workspaces / Spaces | ✅ | ✅* `CanJoinAllSpaces` | ✅* `_NET_WM_STATE_STICKY` | ✅* `_NET_WM_STATE_STICKY` | ⚠️ | ⚠️ |
| Hidden from taskbar / Dock / app switcher | ✅ | ✅* `LSUIElement`, `IgnoresCycle` | ✅* `SKIP_TASKBAR`, `SKIP_PAGER` | ✅* | ⚠️ | ⚠️ |
| Global hotkey for Quick-Hide | ✅ | ✅* Carbon `RegisterEventHotKey` | ✅* `XGrabKey` | ✅* `XGrabKey` | ❌ hidden | ❌ hidden |
| Tray icon | ✅ | ✅* menu-bar item | ❌ needs the AppIndicator extension; the Quick-Hide pill is always shown instead | ✅* | ❌ (as GNOME X11) | ✅* |
| Blur backdrops (Mica, Acrylic, Tabbed) | ✅ | ✅* vibrancy (`AcrylicBlur`) | ❌ only Clear Glass offered | ✅* KWin blur | ❌ only Clear Glass offered | ❌ only Clear Glass offered |
| Double-click empty desktop to Quick-Hide | ✅ | ❌ hidden | ❌ hidden | ❌ hidden | ❌ hidden | ❌ hidden |
| Shell context menu ("Windows Explorer Menu…") | ✅ | ❌ replaced by "Show in Finder" | ❌ replaced by "Show in Files" | ❌ "Show in Files" | ❌ "Show in Files" | ❌ "Show in Files" |
| Start at login | ✅ registry Run key | ✅* LaunchAgent | ✅* XDG autostart | ✅* XDG autostart | ✅* XDG autostart | ✅* XDG autostart |
| Item icons | ✅ shell icons | ✅* `NSWorkspace` icons | ✅* freedesktop icon theme | ✅* freedesktop icon theme | ✅* | ✅* |

Shared on every platform (same Core code and tests): tabs, linked folder portals, drag-and-drop with Move/Copy
and Restore to Desktop, theme presets and colour palette, magnetic snapping, multi-monitor profiles,
custom icons and the `config.json` format (schema 2).

## Where data lives

| OS | Config and moved items |
|---|---|
| Windows | `%APPDATA%\DesktopGridfinity` |
| macOS | `~/Library/Application Support/DesktopGridfinity` |
| Linux | `$XDG_CONFIG_HOME/DesktopGridfinity`, else `~/.config/DesktopGridfinity` |
