# DesktopGridfinity

A Windows desktop organization app inspired by Stardock Fences. Built with **.NET 8 WPF**, **WPF-UI (Fluent Design)**, **Win32/DWM APIs**, and crisp **Metro-inspired** grid geometry.

---

## Features

- **Hybrid Metro + Windows 11 Fluent UI**
  - Rounded Fluent frames (8 px windows, 4 px tiles and label pills), Segoe UI Variable typography, Fluent System Icons, and animated hover, selection and tab-underline states.
  - **Theme presets** in Settings: *Frosted*, *Midnight*, *Paper*, *Clear Glass*, and **Match Wallpaper** (tints the surface from your wallpaper's dominant colour). Presets never change your Light/Dark theme; each has a light and a dark variant.
  - A single palette drives every colour; label pills and text meet WCAG contrast over the chosen backdrop, and Windows High Contrast is respected.
  - Native Windows 11 `dwmapi.dll` backdrops (**Mica**, **Acrylic**, **Mica Alt (Tabbed)**) via `WindowChrome`, plus **Clear Glass** with high-contrast text shadows and frosted label pills for legibility over any wallpaper.
  - **Light, Dark, and System-Synced** themes with automatic Windows DWM accent color synchronization.
- **Multi-Gridfinity & Tabbed Portals**
  - Unlimited independent desktop Gridfinity containers, each supporting **multiple renameable tabs** (double-click any tab or right-click → *Rename Tab...* / *Link Tab to Local Folder...*).
  - **Linked Folder Portals:** Live-monitored via `FileSystemWatcher` (up to 120 subfolders and 200 files per tab).
  - **Selectable Thick Resize Edge:** Choose per Gridfinity which edge (`Left`, `Right`, `Top`, `Bottom`, or `All`) displays a thickened Metro resize grip rail for effortless single-edge resizing.
  - Responsive item wrapping and smooth vertical scrolling when resizing smaller, with **Small**, **Medium**, **Large**, and **Compact List** icon modes.
  - Icons load in the background, so large folders open instantly. Right-click any tile → **Change Icon…** to use your own `.png`, `.jpg`, `.ico`, `.exe` or `.dll` icon (**Reset Icon** restores it).
  - Empty tabs offer a **Link a folder…** button.
  - Smooth header dragging, magnetic screen-edge and neighbor snapping, and **double-click header roll-up/collapse**.
- **Desktop Drag-and-Drop (Move vs. Copy + Restore)**
  - Drag files, folders, or desktop shortcuts into any Gridfinity (`FileDrop` and `Shell IDList Array` support). A drop overlay shows which tab or linked folder will receive them.
  - When dropping items from the Windows Desktop, choose whether to:
    - **Move to Gridfinity:** Relocates the item into `%APPDATA%\DesktopGridfinity\Items\<GridfinityId>\` (removing it from the desktop) with right-click **Restore to Desktop** and safety confirmations on deletion.
    - **Copy (Keep on Desktop):** Copies `.lnk`/`.url` shortcuts into Gridfinity's store, or links regular desktop files/folders in place while keeping the desktop icon untouched.
- **Persistent Quick-Hide Button & Custom Hotkey**
  - Always-accessible **Persistent Quick-Hide Pill** (draggable to any monitor/corner, with live **Always on Top** toggle) that hides or restores all Gridfinity containers in one click.
  - **User-configurable global keyboard shortcut** (`RegisterHotKey`, default `Ctrl + Alt + H`, requiring a modifier or `F1–F24`) plus optional **double-click empty desktop** toggle (ignores desktop icons via UI Automation).
- **Universal Multi-Monitor & Per-Monitor DPI Scaling**
  - `PerMonitorV2` DPI awareness in `app.manifest`.
  - Physical pixel working-area tracking paired with normalized `0.0–1.0` coordinates and monitor PnP `DeviceID` hashes, automatically clamping and reflowing across mixed-DPI multi-monitor displays on `DisplaySettingsChanged`.
- **Silent System Tray & Shell Integration**
  - Single-instance `Mutex`, runs silently in the System Tray with no taskbar button; closing Settings or Gridfinity windows never terminates the app.
  - Optional **Start with Windows** (`HKCU\...\Run` with `--minimized`).
  - High-DPI shell icons (`SHGetFileInfo` / `SHIL_JUMBO` up to 256 px) and right-click context menu with **Open**, **Restore to Desktop**, **Remove from Gridfinity**, and **Windows Explorer Menu...** (`IContextMenu3`).
  - Atomic JSON persistence to `%APPDATA%\DesktopGridfinity\config.json` (`schemaVersion: 2`) with `.bak` recovery and error logging in `%APPDATA%\DesktopGridfinity\logs\`.

---

## Architecture

```mermaid
flowchart TB
    App["DesktopGridfinity.App (WPF + WPF-UI)"]
    Setup["DesktopGridfinity.Setup (Self-Contained Fluent Installer)"]
    Core["DesktopGridfinity.Core (.NET 8)"]
    Interop["DesktopGridfinity.Interop (Win32 / DWM / Shell)"]
    XPlat["DesktopGridfinity.CrossPlatform (Avalonia, macOS + Linux)"]

    XPlat -->|"Same config, layout engine, palettes and transfers"| Core
    XPlat -->|"AppKit / Carbon on macOS, X11 / freedesktop on Linux"| PlatformSvc["IPlatformServices"]
    App -->|"GridfinityWindow, QuickHideButtonWindow, SettingsWindow, TrayIconService"| Core
    App -->|"DWM Backdrops, Desktop Z-Order, Shell Icons & Drops, Hotkeys"| Interop
    Setup -->|"Extracts Embedded Payload, Verifies Runtime Signature, Registers Uninstaller"| App
    Core -->|"NormalizedBounds, DesktopItemTransferService, Atomic ConfigManager"| Storage[("%APPDATA%\\DesktopGridfinity\\config.json")]
```

---

## Installing & Updating (No Inno Setup Required)

### Fresh Install
1. Download **`DesktopGridfinity-Setup.exe`** from GitHub Releases (or build it locally via `scripts/Build-Installer.ps1`).
2. Run **`DesktopGridfinity-Setup.exe`**:
   - Self-contained single-file setup wizard with no prerequisites for the installer itself.
   - Checks for `.NET 8 Desktop Runtime` (`Microsoft.WindowsDesktop.App 8.x`) and offers automatic installation (verifying Microsoft's Authenticode signature; runtime installation prompts for UAC, while app installation does not).
   - Installs to `%LOCALAPPDATA%\Programs\DesktopGridfinity` (customizable), creates Start Menu shortcuts, registers **Apps & Features** uninstallation (`DesktopGridfinity-Setup.exe --uninstall`), and optionally enables `--minimized` auto-start.

### Updating an Existing Installation
- Run the new **`DesktopGridfinity-Setup.exe`** directly over your existing installation—no need to uninstall first.
- Setup automatically stops the running `DesktopGridfinity.exe`, replaces the binaries in `%LOCALAPPDATA%\Programs\DesktopGridfinity`, and **preserves your `config.json` and moved `%APPDATA%\DesktopGridfinity\Items\`** untouched.

### Uninstalling
- Uninstall via **Windows Settings → Apps → Installed apps → DesktopGridfinity** (or run `DesktopGridfinity-Setup.exe --uninstall`).
- By default, **Restore any moved Desktop folders/shortcuts back to Desktop** is checked so moved items are never lost if you also choose to delete `%APPDATA%\DesktopGridfinity`.

---

## macOS & Linux

Version 2.0 adds a macOS and Linux app built with Avalonia. It shares `DesktopGridfinity.Core` with the
Windows app, so tabs, linked folders, drag-and-drop, themes, snapping and `config.json` behave the same. The Windows
app is unchanged. What each desktop supports is listed in [docs/platform-support.md](docs/platform-support.md).

### macOS (13 Ventura or later)
1. Download `DesktopGridfinity-macos-arm64.zip` (Apple silicon) or `DesktopGridfinity-macos-x64.zip` (Intel) from
   GitHub Releases, unzip it and move **DesktopGridfinity.app** to **Applications**.
2. The build is not notarised, so Gatekeeper blocks the first launch of a downloaded copy: open
   **System Settings → Privacy & Security** and click **Open Anyway**. (Terminal alternative:
   `xattr -dr com.apple.quarantine /Applications/DesktopGridfinity.app`.) An app you build yourself on the same
   Mac is not blocked. See [Gatekeeper](docs/platform-support.md#macos-gatekeeper) for why.
3. The app lives in the menu bar (no Dock icon). Ctrl+Option+H shows or hides the panels.
4. To uninstall, turn off **Start at login** in Settings, then delete the app. Settings stay in
   `~/Library/Application Support/DesktopGridfinity`.

### Linux (x64)
1. Download `DesktopGridfinity-linux-x64.tar.gz`, extract it and run `./install.sh` (no root needed; it installs
   into `~/.local/share/desktopgridfinity` and adds an app-menu entry).
2. Start **DesktopGridfinity** from your app menu.
3. To uninstall, run `./install.sh --uninstall`. Settings stay in `~/.config/DesktopGridfinity`.

**Wayland:** the app runs through XWayland. Keeping panels below other windows is best effort, and the global
hotkey is unavailable. Use the floating Show/Hide button instead. On GNOME without the AppIndicator extension there
is no tray icon, so the Show/Hide button is always shown.

## Build from Source

### Prerequisites
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (or newer SDK targeting `net8.0-windows`)
- Windows 10 (19041+) or Windows 11

### Commands

```powershell
# Restore & build all projects (version centralized in Directory.Build.props)
dotnet restore DesktopGridfinity.sln
dotnet build DesktopGridfinity.sln -c Release

# Run unit tests
dotnet test tests/DesktopGridfinity.Core.Tests/DesktopGridfinity.Core.Tests.csproj -c Release
dotnet test tests/DesktopGridfinity.App.Tests/DesktopGridfinity.App.Tests.csproj -c Release

# Run the desktop app
dotnet run --project src/DesktopGridfinity.App/DesktopGridfinity.App.csproj

# Build the standalone single-file installer (outputs dist/DesktopGridfinity-Setup.exe)
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Build-Installer.ps1
```

On macOS or Linux (the WPF projects need Windows, so use the cross-platform solution filter):

```bash
dotnet test DesktopGridfinity.CrossPlatform.slnf
dotnet run --project src/DesktopGridfinity.CrossPlatform
packaging/macos/build-app.sh osx-arm64        # on a Mac: DesktopGridfinity.app + zip in artifacts/macos
packaging/linux/build-tarball.sh linux-x64    # tarball with install.sh in artifacts/linux
```

---

## Security & Privacy Notes

- No hardcoded credentials, API keys, or user-specific paths are stored in the repository.
- Release builds use `Deterministic=true`, `PathMap`, and `DebugType=none` so local build paths are not shipped in binaries/PDBs.
- All runtime locations resolve dynamically from standard Windows environment paths (`%APPDATA%`, `%LOCALAPPDATA%`, `%USERPROFILE%`).
- Unit tests use isolated temporary directories and synthetic placeholder configurations.

---

## License

MIT License — see [LICENSE](LICENSE).
# DesktopGridfinity
