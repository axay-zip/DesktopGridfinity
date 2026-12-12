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
testing on a real Mac or Linux desktop. The macOS column has been checked on a real Mac (see below).

## Desktop features

| Feature | Windows | macOS 13+ | GNOME X11 (expected) | KDE X11 (expected) | GNOME Wayland (expected) | KDE Wayland (expected) |
|---|---|---|---|---|---|---|
| Pin to desktop layer (below app windows) | ✅ | ✅ `NSWindow` level above desktop icons | ✅* `_NET_WM_STATE_BELOW` | ✅* `_NET_WM_STATE_BELOW` | ⚠️ through XWayland; may float as a normal window | ⚠️ through XWayland |
| Visible on all workspaces / Spaces | ✅ | ✅ `CanJoinAllSpaces` | ✅* `_NET_WM_STATE_STICKY` | ✅* `_NET_WM_STATE_STICKY` | ⚠️ | ⚠️ |
| Hidden from taskbar / Dock / app switcher | ✅ | ✅* `LSUIElement`, `IgnoresCycle` | ✅* `SKIP_TASKBAR`, `SKIP_PAGER` | ✅* | ⚠️ | ⚠️ |
| Global hotkey for Quick-Hide | ✅ | ✅ Carbon `RegisterEventHotKey` | ✅* `XGrabKey` | ✅* `XGrabKey` | ❌ hidden | ❌ hidden |
| Tray icon | ✅ | ✅* menu-bar item | ❌ needs the AppIndicator extension; the Quick-Hide pill is always shown instead | ✅* | ❌ (as GNOME X11) | ✅* |
| Blur backdrops (Mica, Acrylic, Tabbed) | ✅ | ✅* vibrancy (`AcrylicBlur`) | ❌ only Clear Glass offered | ✅* KWin blur | ❌ only Clear Glass offered | ❌ only Clear Glass offered |
| Double-click empty desktop to Quick-Hide | ✅ | ❌ hidden | ❌ hidden | ❌ hidden | ❌ hidden | ❌ hidden |
| Shell context menu ("Windows Explorer Menu…") | ✅ | ❌ replaced by "Show in Finder" | ❌ replaced by "Show in Files" | ❌ "Show in Files" | ❌ "Show in Files" | ❌ "Show in Files" |
| Start at login | ✅ registry Run key | ✅ LaunchAgent | ✅* XDG autostart | ✅* XDG autostart | ✅* XDG autostart | ✅* XDG autostart |
| Item icons | ✅ shell icons | ✅ `NSWorkspace` icons | ✅* freedesktop icon theme | ✅* freedesktop icon theme | ✅* | ✅* |

Shared on every platform (same Core code and tests): tabs, linked folder portals, drag-and-drop with Move/Copy
and Restore to Desktop, theme presets and colour palette, magnetic snapping, multi-monitor profiles,
custom icons and the `config.json` format (schema 2).

## What has been verified so far

A generic X11 session (Xvfb with the openbox window manager), exercising the real Linux code paths:

- Pinning: `_NET_WM_STATE_BELOW`, `SKIP_TASKBAR` and `SKIP_PAGER` are set on every panel, and set again after
  Quick-Hide shows the panels (openbox reports no STICKY with a single workspace).
- Global hotkey: Ctrl+Alt+H hides and shows the panels while another window has focus.
- Icons: folder, image and document icons from the Adwaita theme (PNG and SVG); fallback glyphs when a theme has none.
- Rename, tabs, linking a folder through the GTK folder picker, roll-up, Quick-Hide pill, moving with snapping,
  Settings theme changes, and everything surviving a restart.
- The tarball installs per user and the installed app starts.

On a real Mac (Apple silicon, app built locally with `packaging/macos/build-app.sh osx-arm64`):

- Panels stay behind all app windows and appear on every Space.
- ⌃⌥H hides and shows the panels.
- Finder icons are shown; double-click opens items; "Show in Finder" selects the item.
- Dragging files in from Finder works.
- "Start at login" survives a reboot.
- Placement and magnetic snapping are correct on a Retina display.

Not yet verified: a real GNOME or KDE desktop (X11 and Wayland), Linux tray behaviour, KWin blur, drag-and-drop
from a Linux file manager, and on macOS the vibrancy backdrop, the menu-bar item and the Dock/app-switcher rows
(still marked ✅*).

## macOS Gatekeeper

The macOS app is not signed with an Apple Developer ID or notarized. What you see depends on where the app
came from:

- **Downloaded** (GitHub release or CI artifact, or copied over AirDrop or Mail): macOS adds a quarantine mark
  to the file, and Gatekeeper blocks the first launch with "can't be opened". Open **System Settings → Privacy &
  Security** and click **Open Anyway**, once. Terminal alternative:
  `xattr -dr com.apple.quarantine /Applications/DesktopGridfinity.app`.
- **Built on the same Mac** (`packaging/macos/build-app.sh`): there is no quarantine mark, and the .NET SDK
  ad-hoc signs the app, so Gatekeeper does not check it and no prompt appears. This is expected.

To remove the prompt for downloads, the app would have to be signed with a Developer ID certificate (Apple
Developer Program) and notarized in the `package-macos` CI job.

## Where data lives

| OS | Config and moved items |
|---|---|
| Windows | `%APPDATA%\DesktopGridfinity` |
| macOS | `~/Library/Application Support/DesktopGridfinity` |
| Linux | `$XDG_CONFIG_HOME/DesktopGridfinity`, else `~/.config/DesktopGridfinity` |
