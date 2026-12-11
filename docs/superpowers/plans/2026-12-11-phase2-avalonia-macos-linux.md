# Phase 2 — macOS & Linux App (Avalonia) with Shared Core — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Ship DesktopGridfinity on macOS and Linux as a new Avalonia app. The Windows WPF app stays as it is, and the two apps share only `DesktopGridfinity.Core`.

**Architecture:** Make Core fully OS-neutral and move the layout logic (snapping, monitor profiles, new-Gridfinity placement) out of the WPF coordinator into Core, so both apps run the same tested code. A new `DesktopGridfinity.CrossPlatform` Avalonia app has its own views and view models. OS-specific behaviour (desktop-layer pinning, icons, hotkeys, autostart, launching) sits behind one `IPlatformServices` interface, with macOS and Linux implementations chosen at startup. Features an OS can't support are hidden in the UI, never shown broken.

**Tech Stack:** .NET 8, Avalonia 11.3.x (`FluentTheme`, `TrayIcon`, `Avalonia.Headless.XUnit` for tests), CommunityToolkit.Mvvm 8.4.0, Tmds.DBus.Protocol (Linux portal and DBus calls), Svg.Skia (freedesktop SVG icons), P/Invoke to libobjc/AppKit/Carbon on macOS and libX11 on Linux.

**Spec:** There is no separate spec document. This plan follows the decision the user made after the project review: *keep the WPF app for Windows and share only Core with a new Avalonia app for macOS and Linux*. It builds on the platform feasibility table from that review. Phase 1 (`2026-12-11-phase1-wpf-visual-refresh.md`) must be finished first. This plan reuses its Core `Theming` types, `FolderPortalReader` and `CalculateTileWidth`.

## Global Constraints

- **Windows is untouched in behaviour.** The WPF app keeps `%APPDATA%\DesktopGridfinity`, the same `config.json` and the same features. Its tests must stay green after every task.
- Core stays `net8.0` with no UI or OS references. Its tests run on `windows-latest`, `ubuntu-latest` and `macos-latest` in CI.
- `config.json` schema stays at 2 and keeps the same file format on every OS (one config per machine, with no sync between OSes).
- Supported targets: macOS 13+ (arm64 and x64); Linux x64 on X11 sessions (GNOME, KDE, XFCE) with full support; Linux Wayland sessions on a **best-effort** basis. Avalonia 11 runs through XWayland there.
- Config and data location: macOS `~/Library/Application Support/DesktopGridfinity`; Linux `$XDG_CONFIG_HOME/DesktopGridfinity`, falling back to `~/.config/DesktopGridfinity`.
- External processes are always started with `ProcessStartInfo.ArgumentList`, never a concatenated argument string.
- Unsupported features are hidden, never disabled-but-visible. They are listed in `docs/platform-support.md`.
- The CrossPlatform app and its tests must build and pass on Linux without Windows workloads. The WPF projects are excluded through a solution filter.

## Review Focus

1. **Existing Windows installs.** After the Core refactors, a Windows user's config path, default config and moved-item storage must be byte-for-byte the same. Tests: `GetDataRoot_Windows_IsAppDataSubfolder`, `Create_Windows_MatchesLegacyDefaults` (Task 2) and `LayoutEngineTests` parity cases (Task 3).
2. **Case-sensitive file systems.** On Linux, `Photo.jpg` and `photo.jpg` can both exist, and Desktop detection must not treat `/home/u/desktop` as `~/Desktop`. Test: `IsOnDesktop_Linux_IsCaseSensitive` (Task 2).
3. **Paths with spaces, quotes or non-ASCII characters** passed to `open`, `xdg-open` or `gio`. Expected: they open, with no shell interpretation. Test: `BuildOpen_PassesPathAsSingleArgument` (Task 5).
4. **Wayland session.** Global hotkey and double-click-desktop must not show in Settings, and the quick-hide pill must be forced on when there is no tray (GNOME without the AppIndicator extension). Test: `For_LinuxWaylandGnome_…` (Task 5) and `QuickHidePillForcedVisibleWithoutTray` (Task 7).
5. **Moving a Desktop folder to a different mount** (Linux `~/Desktop` on another partition). `Directory.Move` throws across devices. Expected: copy, then delete, with nothing lost if the copy fails. Test: `TryMoveEntry_FallsBackToCopyThenDelete_WhenMoveThrows` (Task 2).

---

## File Map

| File | Responsibility |
|---|---|
| `src/DesktopGridfinity.Core/Platform/HostOs.cs` | `HostOs` enum and `HostOsInfo.Current` |
| `src/DesktopGridfinity.Core/Platform/AppPaths.cs` | Per-OS data root |
| `src/DesktopGridfinity.Core/Platform/PathRules.cs` | Per-OS path comparison and shortcut extensions |
| `src/DesktopGridfinity.Core/Services/DefaultConfigFactory.cs` | Per-OS first-run config |
| `src/DesktopGridfinity.Core/Services/DesktopPaths.cs` | "Is this path on the Desktop?" (moved from Interop) |
| `src/DesktopGridfinity.Core/Services/LayoutEngine.cs` | Snap and commit, topology profiles, new-Gridfinity placement (moved from the WPF coordinator) |
| `src/DesktopGridfinity.CrossPlatform/` | Avalonia app: `Program.cs`, `App.axaml`, `Views/`, `ViewModels/`, `Services/`, `Platform/`, `Platform/MacOS/`, `Platform/Linux/` |
| `tests/DesktopGridfinity.CrossPlatform.Tests/` | Headless Avalonia and view-model tests |
| `DesktopGridfinity.CrossPlatform.slnf` | Solution filter: Core, Core.Tests, CrossPlatform, CrossPlatform.Tests |
| `packaging/macos/`, `packaging/linux/` | Info.plist, entitlements, .desktop file, icons, build scripts |
| `docs/platform-support.md` | Feature × OS matrix (result of the spike, kept current) |

---

### Task 1: Platform spike (go/no-go on desktop pinning)

This task produces evidence, not product code. It needs a person with real machines: a Mac, a GNOME Wayland session, a KDE Wayland session and one X11 session. CI runners can't show this.

**Files:**
- Create: `spikes/PinningSpike/` (minimal Avalonia app: one 300×200 window with the pinning calls from Tasks 8 and 9). It is **not** added to any solution.
- Create: `docs/platform-support.md`

- [ ] **Step 1:** Build the spike with three buttons: "Pin to desktop layer", "Register Ctrl+Alt+H", "Show tray icon". On macOS, pinning sets the NSWindow level to `CGWindowLevelForKey(kCGDesktopIconWindowLevelKey) + 1` and the collection behaviour to `CanJoinAllSpaces | Stationary | IgnoresCycle`. On Linux, it sets `_NET_WM_STATE_BELOW`, `_NET_WM_STATE_SKIP_TASKBAR`, `_NET_WM_STATE_SKIP_PAGER` and `_NET_WM_STATE_STICKY` through `XSendEvent` to the root window.
- [ ] **Step 2:** On each environment, record whether: the window stays below normal app windows after clicking another app; it survives "Show Desktop" (Mission Control / Super+D); it appears on all workspaces and Spaces; the hotkey fires while another app has focus; the tray icon shows.
- [ ] **Step 3:** Write the results into `docs/platform-support.md` as a table with columns macOS, GNOME X11, GNOME Wayland, KDE X11, KDE Wayland and rows Pin / All-workspaces / Hotkey / Tray / Blur. **Gate:** if pinning fails on GNOME Wayland, keep Wayland "best effort" (the window floats as a normal window and the docs say so) and continue. If it fails on macOS, stop and re-plan.
- [ ] **Step 4:** Commit with `git add docs/platform-support.md spikes/ && git commit -m "spike: desktop-layer pinning feasibility on macOS and Linux"`

---

### Task 2: Make Core OS-neutral

**Files:**
- Create: `src/DesktopGridfinity.Core/Platform/HostOs.cs`, `AppPaths.cs`, `PathRules.cs`, `src/DesktopGridfinity.Core/Services/DefaultConfigFactory.cs`, `src/DesktopGridfinity.Core/Services/DesktopPaths.cs`
- Modify: `src/DesktopGridfinity.Core/Services/ConfigManager.cs` (default dir → `AppPaths.DataRoot`; `CreateDefaultConfig()` delegates to the factory; the notepad/explorer fix-up in `NormalizeLoadedConfig` runs only on Windows)
- Modify: `src/DesktopGridfinity.Core/Services/DesktopItemTransferService.cs` (default base → `AppPaths.DataRoot`; `FormatDisplayName` uses `PathRules`; `TryMoveEntry` adds a cross-device fallback)
- Modify: `src/DesktopGridfinity.Interop/ShellDropService.cs:47-61` (`IsDesktopPath` delegates to `DesktopPaths.IsOnDesktop` with `[Desktop, CommonDesktop]`)
- Modify: `.github/workflows/dotnet-build.yml` (new job `core-tests` with matrix `[ubuntu-latest, macos-latest]` running `dotnet test tests/DesktopGridfinity.Core.Tests`)
- Test: `tests/DesktopGridfinity.Core.Tests/Platform/AppPathsTests.cs`, `PathRulesTests.cs`, `DefaultConfigFactoryTests.cs`, `DesktopPathsTests.cs`, add to `DesktopItemTransferServiceTests.cs`

**Interfaces:**
- Produces:
  ```csharp
  namespace DesktopGridfinity.Core.Platform;
  public enum HostOs { Windows, MacOS, Linux }
  public static class HostOsInfo { public static HostOs Current { get; } }      // OperatingSystem.IsWindows()/IsMacOS(), else Linux
  public static class AppPaths
  {
      public static string GetDataRoot(HostOs os, Func<string, string?> getEnv, string homeDir);
      // Windows: Path.Combine(getEnv("APPDATA") ?? Path.Combine(home,"AppData","Roaming"), "DesktopGridfinity")
      // MacOS:   Path.Combine(home, "Library", "Application Support", "DesktopGridfinity")
      // Linux:   Path.Combine(XDG_CONFIG_HOME if non-empty and rooted else Path.Combine(home, ".config"), "DesktopGridfinity")
      public static string DataRoot { get; }   // Windows: exactly the legacy Environment.GetFolderPath(ApplicationData) expression
  }
  public static class PathRules
  {
      public static StringComparison Comparison(HostOs os);              // Linux: Ordinal; Windows/MacOS: OrdinalIgnoreCase
      public static IReadOnlyList<string> ShortcutExtensions(HostOs os); // Windows: .lnk .url | MacOS: .lnk .url .webloc .app | Linux: .lnk .url .desktop
  }
  // Services
  public sealed record SystemFolders(string Home, string Desktop, string Downloads, string? WindowsDir, string? SystemDir);
  public static class DefaultConfigFactory { public static AppConfig Create(HostOs os, SystemFolders folders, Func<string,bool> fileExists); }
  public static class DesktopPaths { public static bool IsOnDesktop(string path, IReadOnlyList<string> desktopDirs, HostOs os); } // parent dir equals one of desktopDirs
  // DesktopItemTransferService
  public static string FormatDisplayName(string path, HostOs os);         // existing 1-arg overload calls this with HostOsInfo.Current
  internal static bool TryMoveEntry(string source, string destination, bool isFolder, Action<string,string> directoryMove);
  // public 3-arg TryMoveEntry passes Directory.Move. On IOException from directoryMove: recursive copy to destination,
  // then delete source; if the copy throws, delete the partial destination, keep the source, and return false.
  ```
  Default "Utilities" tab per OS (exact): Windows unchanged (Notepad, Explorer). MacOS: "Finder" → `/System/Library/CoreServices/Finder.app` (IsFolder=false), "Terminal" → `/System/Applications/Utilities/Terminal.app`. Linux: "Home Folder" → `folders.Home` (IsFolder=true). The "Shortcuts" tab (Desktop folder) and the "Downloads Portal" Gridfinity are the same on all OSes.

- [ ] **Step 1: Write the failing tests**

```csharp
[Fact] public void GetDataRoot_Windows_IsAppDataSubfolder()      // APPDATA=@"C:\Users\u\AppData\Roaming" → Path.Combine(that,"DesktopGridfinity")
[Fact] public void GetDataRoot_MacOS_IsApplicationSupport()      // home "/Users/u" → "/Users/u/Library/Application Support/DesktopGridfinity"
[Fact] public void GetDataRoot_Linux_UsesXdgConfigHome()         // XDG_CONFIG_HOME="/x/cfg" → "/x/cfg/DesktopGridfinity"
[Fact] public void GetDataRoot_Linux_IgnoresRelativeXdgConfigHome() // "cfg" → "/home/u/.config/DesktopGridfinity"
[Fact] public void FormatDisplayName_Linux_StripsDesktopExtension()  // "/home/u/Desktop/firefox.desktop" → "firefox"
[Fact] public void FormatDisplayName_Windows_KeepsAppExtension()     // @"C:\x\Tool.app" → "Tool.app"
[Fact] public void IsOnDesktop_Linux_IsCaseSensitive()               // desktopDirs ["/home/u/Desktop"], "/home/u/desktop/a.txt" → false
[Fact] public void IsOnDesktop_Windows_IsCaseInsensitive()
[Fact] public void Create_Windows_MatchesLegacyDefaults()            // titles, tab titles, item names/paths equal what ConfigManager produced before (compare against a JSON snapshot in the test, with every `id`/`activeTabId` blanked because they are fresh GUIDs)
[Fact] public void Create_MacOS_UtilitiesAreFinderAndTerminal()
[Fact] public void Create_Linux_UtilitiesIsHomeFolder()
[Fact] public void TryMoveEntry_FallsBackToCopyThenDelete_WhenMoveThrows()  // directoryMove throws IOException → dest has the files, source is gone
[Fact] public void TryMoveEntry_KeepsSource_WhenFallbackCopyFails()         // make one source file unreadable (chmod 000 on Unix) → returns false, source intact, no partial dest
```

- [ ] **Step 2: Run the tests and confirm they fail.** `dotnet test tests/DesktopGridfinity.Core.Tests` → compile errors.
- [ ] **Step 3: Implement.** Before changing `ConfigManager.CreateDefaultConfig`, capture its current Windows output into the snapshot used by `Create_Windows_MatchesLegacyDefaults`.
- [ ] **Step 4: Run the tests and confirm they pass,** locally on Linux and on Windows (or in CI on all three OSes).
- [ ] **Step 5: Confirm the WPF app is unaffected.** Build `dotnet build DesktopGridfinity.sln -c Release` on Windows: 0 errors. Run both test projects: green.
- [ ] **Step 6: Commit:** `git commit -am "feat(core): OS-neutral paths, defaults and desktop detection; cross-device move fallback; CI on macOS/Linux"`

---

### Task 3: Move layout logic into Core (`LayoutEngine`)

**Files:**
- Create: `src/DesktopGridfinity.Core/Services/LayoutEngine.cs`
- Modify: `src/DesktopGridfinity.App/Services/GridfinityCoordinator.cs` (`SaveGridfinityBoundsAndSnap` lines 227-278, `CreateNewGridfinity` 107-131, `PositionGridfinityOnBestMonitor` 347-364, `OnDisplaySettingsChanged` 388-415 profile block, `SaveTopologyProfile` 423-433 → thin calls into `LayoutEngine`)
- Test: `tests/DesktopGridfinity.Core.Tests/LayoutEngineTests.cs`

**Interfaces:**
- Consumes: `ScreenCoordinateService` (existing), models (existing)
- Produces:
  ```csharp
  public sealed record Placement(MonitorDescriptor Monitor, ScreenRect PhysicalRect);
  public static class LayoutEngine
  {
      // Picks the monitor containing the rect centre (else FindBestMonitor by stored ids), clamps to min size and working area
      // (height left alone when rolled up), applies magnetic snap, then updates gridfinity.MonitorDeviceName/EdidHash/NormalizedBounds
      // (rolled up: normalised height preserved). Returns null when there are no monitors.
      public static Placement? SnapAndCommit(AppConfig config, GridfinityConfig gridfinity, ScreenRect currentPhysical,
                                             IReadOnlyList<ScreenRect> neighborsPhysical, IReadOnlyList<MonitorDescriptor> monitors);
      public static Placement? ComputeInitialPlacement(GridfinityConfig gridfinity, IReadOnlyList<MonitorDescriptor> monitors);
      public static GridfinityConfig CreateNewGridfinity(AppConfig config, IReadOnlyList<MonitorDescriptor> monitors); // appends to config.Gridfinities
      public static void CaptureTopologyProfile(AppConfig config, IReadOnlyList<MonitorDescriptor> monitors);
      public static bool ApplyTopologyProfile(AppConfig config, IReadOnlyList<MonitorDescriptor> monitors);       // true if a profile existed
  }
  ```
  Behaviour is a straight move of the coordinator code. Constants and formulas stay the same: new-Gridfinity offset `(count % 6) * 0.035`, x `min(0.65, 0.28+offset)`, y `min(0.55, 0.08+offset)`, size `0.24 × 0.38`, title `"Gridfinity {n}"`.

- [ ] **Step 1: Write the failing tests:** `SnapAndCommit_PicksMonitorContainingCentre`, `SnapAndCommit_SnapsToEdgeWithinThreshold` (SnapDistanceDip 12, DpiScale 1.5 → snaps at 17 px, not at 19), `SnapAndCommit_RolledUp_PreservesNormalisedHeight`, `SnapAndCommit_NoMonitors_ReturnsNullAndLeavesConfig`, `CreateNewGridfinity_CascadesAndWrapsAfterSix`, `TopologyProfile_CaptureThenApply_RestoresBounds`, `ApplyTopologyProfile_UnknownTopology_ReturnsFalse`.
- [ ] **Step 2: Run and confirm they fail** (`dotnet test tests/DesktopGridfinity.Core.Tests --filter LayoutEngine`); **Step 3: implement** by moving the code; **Step 4: run and confirm they pass.**
- [ ] **Step 5: Switch the WPF coordinator** to `LayoutEngine` calls. Build on Windows with 0 errors. Manual check on Windows: drag-snap to an edge and to a neighbour, create a new Gridfinity, and unplug and replug a monitor (or change resolution). Behaviour must match the previous version.
- [ ] **Step 6: Commit:** `git commit -am "refactor: move layout/snap/topology logic from WPF coordinator into Core LayoutEngine"`

---

### Task 4: Scaffold the Avalonia app, solution filter and CI

**Files:**
- Create: `src/DesktopGridfinity.CrossPlatform/DesktopGridfinity.CrossPlatform.csproj` (`net8.0`, `OutputType=WinExe`, `AssemblyName=DesktopGridfinity`, refs Core; packages `Avalonia`, `Avalonia.Desktop`, `Avalonia.Themes.Fluent`, `Avalonia.Fonts.Inter` all 11.3.x, `CommunityToolkit.Mvvm` 8.4.0)
- Create: `Program.cs` (single instance via named `Mutex` `"DesktopGridfinity.SingleInstance"`, `--minimized` flag, unhandled exceptions logged to `AppPaths.DataRoot/logs/`), `App.axaml` / `App.axaml.cs` (`FluentTheme`, `ShutdownMode=OnExplicitShutdown`, `TrayIcon` with menu: Show/Hide Gridfinities, New Gridfinity, Settings…, Quit)
- Create: `tests/DesktopGridfinity.CrossPlatform.Tests/` (`Avalonia.Headless.XUnit` 11.3.x, xUnit 2.9.2), `TestAppBuilder.cs` (`[assembly: AvaloniaTestApplication(typeof(TestAppBuilder))]`)
- Create: `DesktopGridfinity.CrossPlatform.slnf`; modify `DesktopGridfinity.sln` (add both projects)
- Modify: `.github/workflows/dotnet-build.yml` (job `crossplatform` matrix `[ubuntu-latest, macos-latest]`: `dotnet test DesktopGridfinity.CrossPlatform.slnf`)

- [ ] **Step 1: Write a smoke test** `App_StartsHeadless_AndLoadsConfigFromTempDir` (point `ConfigManager` at a temp dir; assert the default config has 2 Gridfinities).
- [ ] **Step 2: Run it and confirm it fails:** `dotnet test DesktopGridfinity.CrossPlatform.slnf` → project missing.
- [ ] **Step 3: Scaffold the project** until the test passes. The app creates an `AppCoordinator` (Task 6) stub that only loads the config.
- [ ] **Step 4: Run it and confirm it passes on Linux.** Also run `dotnet run --project src/DesktopGridfinity.CrossPlatform` on a desktop and check that the tray icon appears.
- [ ] **Step 5: Commit:** `git commit -am "feat: scaffold Avalonia CrossPlatform app, solution filter and CI"`

---

### Task 5: Platform abstraction, capabilities and process launching

**Files:**
- Create: `src/DesktopGridfinity.CrossPlatform/Platform/IPlatformServices.cs`, `PlatformCapabilities.cs`, `LinuxSession.cs`, `ProcessCommands.cs`, `HotkeyKeyMap.cs`, `BackdropMapper.cs`, `PlatformServicesFactory.cs`, `Platform/NullPlatformServices.cs` (headless tests and fallback)
- Test: `tests/DesktopGridfinity.CrossPlatform.Tests/Platform/*Tests.cs`

**Interfaces:**
- Produces:
  ```csharp
  public enum SupportLevel { Supported, BestEffort, Unsupported }
  public sealed record PlatformCapabilities(SupportLevel PinToDesktop, bool GlobalHotkey, bool Tray, bool Blur,
                                            bool DesktopDoubleClick, bool ShellContextMenu)
  {   public static PlatformCapabilities For(HostOs os, LinuxSession? session); }
  // MacOS:        Pin Supported, Hotkey true, Tray true,  Blur true,  DblClick false, ShellMenu false
  // Linux X11:    Pin Supported, Hotkey true, Tray (Desktop != "GNOME"), Blur (Desktop == "KDE"), false, false
  // Linux Wayland: Pin BestEffort, Hotkey false, Tray (Desktop != "GNOME"), Blur false, false, false
  // (adjust these rows to match docs/platform-support.md from Task 1 before writing the tests)
  public sealed record LinuxSession(bool IsWayland, string Desktop)   // Desktop: "GNOME" | "KDE" | "XFCE" | "Other"
  {   public static LinuxSession Detect(Func<string, string?> getEnv); }  // XDG_SESSION_TYPE=="wayland" or WAYLAND_DISPLAY set; XDG_CURRENT_DESKTOP contains GNOME/KDE/XFCE (case-insensitive, ':'-separated)
  public static class ProcessCommands
  {
      public static ProcessStartInfo BuildOpen(HostOs os, string targetPath, string? arguments, bool isExecutable);
      // MacOS: "open" [path] (+ "--args", ...split args) | Linux .desktop: "gio" ["launch", path]
      // Linux executable: FileName=path, args split | Linux other: "xdg-open" [path]
      public static ProcessStartInfo BuildReveal(HostOs os, string path);
      // MacOS: "open" ["-R", path] | Linux: "dbus-send" ["--session","--dest=org.freedesktop.FileManager1","--type=method_call",
      //   "/org/freedesktop/FileManager1","org.freedesktop.FileManager1.ShowItems","array:string:" + new Uri(path).AbsoluteUri,"string:"]
      // callers fall back to BuildOpen(parentDir) if the process exits non-zero
  }
  public static class HotkeyKeyMap
  {
      public static ushort? ToMacKeyCode(int virtualKey);   // VK 'A'..'Z', '0'..'9', F1..F20 → kVK_* (e.g. 'H' 0x48 → 0x04, F1 0x70 → 0x7A)
      public static uint ToMacModifiers(HotkeyModifiers m); // Control→0x1000, Alt→0x0800, Shift→0x0200, Win→0x0100 (Cmd)
      public static ulong? ToX11Keysym(int virtualKey);     // 'A'..'Z' → 0x61..0x7A, '0'..'9' → 0x30..0x39, F1..F24 → 0xFFBE..0xFFD5
      public static uint ToX11Modifiers(HotkeyModifiers m); // Shift 1, Control 4, Alt 8 (Mod1), Win 64 (Mod4)
      public static string FormatDisplay(GlobalHotkeyConfig cfg, HostOs os); // MacOS "⌃⌥H" order ⌃⌥⇧⌘; else "Ctrl + Alt + H" (Win key "Super" on Linux)
  }
  public static class BackdropMapper
  {   public static IReadOnlyList<WindowTransparencyLevel> ToHints(BackdropMaterial m, PlatformCapabilities caps); }
  // Blur caps: Mica/Tabbed/Acrylic → [AcrylicBlur, Blur, Transparent]; ClearGlass → [Transparent]; no Blur caps → [Transparent]
  public interface IPlatformServices
  {
      PlatformCapabilities Capabilities { get; }
      void ConfigureDesktopWindow(Window window);                 // pin + hide from taskbar/dock/switcher
      Task<Bitmap?> GetIconAsync(GridfinityItem item, int sizePx); // honours CustomIconPath (png/jpg/ico/icns/svg)
      bool Launch(GridfinityItem item);                           // via ProcessCommands
      void Reveal(string path);
      IAutostart Autostart { get; }
      IGlobalHotkey? Hotkey { get; }                              // null when !Capabilities.GlobalHotkey
      IReadOnlyList<string> DesktopDirectories { get; }           // for DesktopPaths.IsOnDesktop
  }
  public interface IAutostart { bool IsEnabled(); void SetEnabled(bool enabled); }
  public interface IGlobalHotkey : IDisposable { event EventHandler? Pressed; bool Register(GlobalHotkeyConfig cfg); void Unregister(); }
  public static class PlatformServicesFactory { public static IPlatformServices Create(); } // MacOS → MacPlatformServices, Linux → LinuxPlatformServices
  ```

- [ ] **Step 1: Write the failing tests:** `For_MacOS_…`, `For_LinuxX11Kde_…`, `For_LinuxWaylandGnome_HidesHotkeyAndTray`, `Detect_ParsesColonSeparatedDesktop` (`"ubuntu:GNOME"` → GNOME), `Detect_WaylandFromWaylandDisplay`, `BuildOpen_PassesPathAsSingleArgument` (path `/home/u/My "Docs"/résumé.pdf` → `ArgumentList` == [that path] exactly), `BuildOpen_MacOS_WithArguments_UsesArgsSeparator`, `BuildOpen_Linux_DesktopFile_UsesGioLaunch`, `BuildReveal_Linux_EncodesFileUri` (space → `%20`), `ToMacKeyCode_H_Is0x04`, `ToX11Keysym_F24`, `FormatDisplay_MacOS_UsesSymbols`, `ToHints_ClearGlass_IsTransparentOnly`.
- [ ] **Step 2: Run and confirm they fail** (`dotnet test DesktopGridfinity.CrossPlatform.slnf --filter Platform`); **Step 3: implement** the pure parts plus `NullPlatformServices` (all capabilities off, `Launch` returns false); **Step 4: run and confirm they pass.**
- [ ] **Step 5: Commit:** `git commit -am "feat(xplat): platform abstraction, capability matrix, safe process commands, hotkey maps"`

---

### Task 6: View models and `AppCoordinator`

**Files:**
- Create: `src/DesktopGridfinity.CrossPlatform/Services/AppCoordinator.cs`, `Services/MonitorMapper.cs`, `ViewModels/GridfinityViewModel.cs`, `TabViewModel.cs`, `ItemTileViewModel.cs`, `ItemsPanelViewModel.cs`, `SettingsViewModel.cs`, `QuickHideViewModel.cs`
- Test: `tests/DesktopGridfinity.CrossPlatform.Tests/ViewModels/*Tests.cs`, `Services/MonitorMapperTests.cs`, `Services/AppCoordinatorTests.cs`

**Interfaces:**
- Consumes: `ConfigManager`, `LayoutEngine` (Task 3), `AppearanceResolver`/`PaletteBuilder`/`FolderPortalReader`/`CalculateTileWidth` (Phase 1), `DesktopItemTransferService`, `DesktopPaths`, `IPlatformServices` (Task 5)
- Produces:
  ```csharp
  public sealed record ScreenInfo(string? DisplayName, PixelRect Bounds, PixelRect WorkingArea, double Scaling, bool IsPrimary);
  public static class MonitorMapper { public static IReadOnlyList<MonitorDescriptor> ToDescriptors(IReadOnlyList<ScreenInfo> screens); }
  // DeviceName = DisplayName ?? $"screen{index}"; EdidHash = first 16 hex chars of SHA-256("{DeviceName}|{Bounds.Width}x{Bounds.Height}")
  public sealed class AppCoordinator
  {   AppCoordinator(ConfigManager config, IPlatformServices platform, Func<IReadOnlyList<ScreenInfo>> screens);
      AppConfig Config { get; } ObservableCollection<GridfinityViewModel> Gridfinities { get; } bool IsDark { get; }
      void ToggleQuickHide(); GridfinityViewModel CreateNewGridfinity(); void Delete(GridfinityViewModel g, bool restoreMovedItems);
      Placement? OnWindowMoveOrResizeCompleted(GridfinityViewModel g, ScreenRect physical); // → LayoutEngine.SnapAndCommit + save
      void OnScreensChanged(); void Save(); event EventHandler? StateChanged; }
  public sealed partial class GridfinityViewModel : ObservableObject
  {   GridfinityConfig Model; ObservableCollection<TabViewModel> Tabs; ItemsPanelViewModel Items; GridfinityPalette Palette;
      [ObservableProperty] bool isRolledUp; bool IsLocked; string Title;
      IRelayCommand<TabViewModel> SelectTabCommand; IRelayCommand AddTabCommand; IRelayCommand ToggleRollUpCommand;
      Task<DropOutcome> DropAsync(IReadOnlyList<string> paths, Func<int, Task<bool?>> askMoveOrCopy);  // same rules as WPF ProcessDroppedEntries
      void RefreshAppearance(); }
  public enum DropOutcome { Cancelled, AddedToTab, CopiedIntoPortal, MovedIntoPortal }
  ```
  `ItemsPanelViewModel` and `ItemTileViewModel` mirror the Phase 1 WPF versions, but `Icon` is an Avalonia `Bitmap?`. They keep the same generation-counter rule for stale icon loads.

- [ ] **Step 1: Write the failing tests:** `ToDescriptors_FallsBackToIndexName`, `ToDescriptors_HashIsStableForSameScreen`, `CreateNewGridfinity_AddsViewModelAndSaves`, `ToggleQuickHide_PersistsFlag`, `DropAsync_DesktopItems_AsksMoveOrCopy` (desktop dir injected through `NullPlatformServices.DesktopDirectories`), `DropAsync_Cancelled_ChangesNothing`, `DropAsync_OntoPortal_CopiesIntoFolder`, `Delete_WithRestore_MovesItemsBackToDesktop`, `Palette_UsesGridfinityAccentOverride`, `ItemsPanel_DiscardsIconsFromSupersededLoad`, and `QuickHidePillForcedVisibleWithoutTray` (caps.Tray=false → `QuickHideViewModel.IsVisible` is true even if the config says false; the config value is left unchanged).
- [ ] **Step 2: Run and confirm they fail; Step 3: implement; Step 4: run and confirm they pass.** `dotnet test DesktopGridfinity.CrossPlatform.slnf --filter "ViewModels|Services"`
- [ ] **Step 5: Commit:** `git commit -am "feat(xplat): view models and AppCoordinator over shared Core"`

---

### Task 7: Avalonia views — Gridfinity, quick-hide pill, Settings

**Files:**
- Create: `src/DesktopGridfinity.CrossPlatform/Views/GridfinityWindow.axaml(.cs)`, `QuickHideWindow.axaml(.cs)`, `SettingsWindow.axaml(.cs)`, `Dialogs/TextPromptDialog.axaml`, `Dialogs/MoveOrCopyDialog.axaml`, `Styles/Gridfinity.axaml` (same tokens as Phase 1: radii 8/4, 120 ms transitions, `Gf.*` brush keys filled from `GridfinityPalette`; icons from FluentIcons.Avalonia or the matching Fluent System Icons path data)
- Test: `tests/DesktopGridfinity.CrossPlatform.Tests/Views/GridfinityWindowTests.cs` (headless)

Behaviour mapping from WPF:
- Header drag → `BeginMoveDrag`. On `PointerReleased`, call `AppCoordinator.OnWindowMoveOrResizeCompleted` and apply the returned `Placement` (`Position`/`Width`/`Height` in pixels ÷ `RenderScaling`).
- Resize edge → thin `Border`s on the active edge that call `BeginResizeDrag(WindowEdge.*)`. Hidden when locked or rolled up.
- Window: `SystemDecorations="None"`, `ShowInTaskbar="False"`, `CanResize="False"`, `TransparencyLevelHint` from `BackdropMapper`, `CornerRadius` 8 on the root border. `platform.ConfigureDesktopWindow(this)` runs on `Opened`.
- Drag & drop: `DragDrop.AllowDrop`, `DataFormats.Files` → local paths → `GridfinityViewModel.DropAsync`. The overlay and empty-state copy are the same as Phase 1 Task 6.
- Context menus: Open, Restore to Desktop (when moved), **"Show in Finder"** (macOS) / **"Show in Files"** (Linux) via `platform.Reveal`, Change Icon… / Reset Icon, Remove from Gridfinity. There is no "Windows Explorer Menu...".
- Settings: same sections as WPF, generated from `PlatformCapabilities`. Hidden when unsupported: Global hotkey, Double-click desktop, Backdrop materials other than Clear Glass (when `!Blur`), and a "Start at login" label replacing "Start with Windows".

- [ ] **Step 1: Write the failing headless tests:** `RolledUp_HidesBody`, `Locked_HidesResizeBorders`, `EmptyTab_ShowsEmptyState`, `SettingsHidesHotkeyWhenUnsupported`.
- [ ] **Step 2: Run and confirm they fail; Step 3: implement the views; Step 4: run and confirm they pass.**
- [ ] **Step 5: Manual check** with `NullPlatformServices` on Linux: create, rename, add a tab, link a folder, drop files, roll up, quick-hide, and change the theme in Settings.
- [ ] **Step 6: Commit:** `git commit -am "feat(xplat): Gridfinity, quick-hide and settings views"`

---

### Task 8: macOS platform services

**Files:**
- Create: `src/DesktopGridfinity.CrossPlatform/Platform/MacOS/MacPlatformServices.cs`, `ObjC.cs` (`objc_getClass`, `sel_registerName`, typed `objc_msgSend` overloads), `MacIcons.cs`, `MacHotkey.cs` (Carbon `RegisterEventHotKey` / `InstallEventHandler` on `GetApplicationEventTarget`), `MacAutostart.cs`
- Create: `packaging/macos/Info.plist` (`LSUIElement` = true so there is no Dock icon, `CFBundleIdentifier` `io.github.desktopgridfinity`, `LSMinimumSystemVersion` 13.0), `packaging/macos/build-app.sh`
- Test: `tests/DesktopGridfinity.CrossPlatform.Tests/Platform/MacAutostartTests.cs`

Details:
- `ConfigureDesktopWindow`: `window.TryGetPlatformHandle()` → NSWindow pointer. Then `setLevel:` with the level validated in Task 1, `setCollectionBehavior:` (CanJoinAllSpaces 1<<0 | Stationary 1<<4 | IgnoresCycle 1<<6), and `setHidesOnDeactivate:NO`.
- Icons: `[[NSWorkspace sharedWorkspace] iconForFile:]` → `setSize:` → `TIFFRepresentation` → `NSBitmapImageRep representationUsingType:PNG` → bytes → `new Bitmap(stream)`. Calls run on the main thread through `Dispatcher.UIThread.InvokeAsync`, and results are cached by path and size.
- Autostart: writes `~/Library/LaunchAgents/io.github.desktopgridfinity.plist` (`ProgramArguments` = [bundle executable, `--minimized`], `RunAtLoad` true). Disabling deletes the file. `MacAutostart(string launchAgentsDir, string executablePath)` is injectable for tests.
- Desktop dirs: `[~/Desktop]`.

- [ ] **Step 1: Write the failing tests:** `SetEnabled_WritesPlistWithMinimizedArg`, `SetEnabled_False_RemovesPlist`, `IsEnabled_ReflectsFile`. These are pure file I/O, so they run on any OS.
- [ ] **Step 2: Run and confirm they fail; Step 3: implement; Step 4: run and confirm they pass** (CI macOS runner and locally).
- [ ] **Step 5: Manual check on a Mac:** Gridfinities sit above the wallpaper and below app windows on every Space; Ctrl+Option+H toggles them while another app has focus; icons match Finder; double-click opens items; "Show in Finder" works; start-at-login survives a reboot; there is no Dock icon.
- [ ] **Step 6: Commit:** `git commit -am "feat(macos): desktop-level pinning, Finder icons, Carbon hotkey, LaunchAgent autostart, .app bundle"`

---

### Task 9: Linux platform services

**Files:**
- Create: `src/DesktopGridfinity.CrossPlatform/Platform/Linux/LinuxPlatformServices.cs`, `X11.cs` (libX11 P/Invoke: `XOpenDisplay`, `XInternAtom`, `XSendEvent`, `XGrabKey`, `XUngrabKey`, `XNextEvent`, `XPending`), `X11WindowState.cs`, `X11Hotkey.cs` (own `Display*` on a background thread; grabs every combination of the requested modifiers with LockMask (2) and Mod2Mask (16)), `FreedesktopIcons.cs`, `DesktopEntry.cs`, `LinuxAutostart.cs`
- Modify: `src/DesktopGridfinity.CrossPlatform/DesktopGridfinity.CrossPlatform.csproj` (add `Svg.Skia`)
- Create: `packaging/linux/desktopgridfinity.desktop`, `packaging/linux/icons/hicolor/{48x48,128x128,256x256}/apps/desktopgridfinity.png`, `packaging/linux/build-tarball.sh`
- Test: `tests/DesktopGridfinity.CrossPlatform.Tests/Platform/Linux/*Tests.cs`

**Interfaces:**
- Produces:
  ```csharp
  public sealed record DesktopEntry(string Name, string? Icon, string? Exec, bool NoDisplay)
  {   public static DesktopEntry? Parse(string fileContents); }    // [Desktop Entry] group only; unlocalised keys; ignores comments
  public sealed class FreedesktopIcons
  {   FreedesktopIcons(IReadOnlyList<string> iconBaseDirs, string themeName, Func<string,string?> mimeForPath);
      string? ResolveIconFile(string iconNameOrPath, int sizePx);  // absolute path → as is; theme then "hicolor"; nearest size ≥ requested, else largest; .png before .svg
      string? IconNameForPath(string path, bool isFolder); }       // folder → "folder"; .desktop → Icon=; else mime "image/png" → "image-png", generic fallback "image-x-generic", final "text-x-generic"
  public sealed class LinuxAutostart : IAutostart { LinuxAutostart(string autostartDir, string execPath); }  // writes desktopgridfinity.desktop with Exec="<path>" --minimized
  ```
  Theme name comes from `gsettings get org.gnome.desktop.interface icon-theme` (GNOME/XFCE), or `Icons/Theme=` in `~/.config/kdeglobals` (KDE), falling back to `"hicolor"`. MIME type comes from `/usr/share/mime/globs2` (parsed once and cached). Icon base dirs: `$XDG_DATA_HOME/icons`, each `$XDG_DATA_DIRS/icons`, and `/usr/share/pixmaps`.
- `ConfigureDesktopWindow`: get the X11 window id from `TryGetPlatformHandle()` (descriptor `"XID"`), then send the `_NET_WM_STATE` add message for BELOW, SKIP_TASKBAR, SKIP_PAGER and STICKY. On Wayland this goes through XWayland: same calls, but treated as best effort, per Task 1.
- Hotkey is only created when `Capabilities.GlobalHotkey`.

- [ ] **Step 1: Write the failing tests:** `DesktopEntry_Parse_ReadsNameIconExec`, `DesktopEntry_Parse_IgnoresOtherGroups`, `ResolveIconFile_PrefersThemeOverHicolor`, `ResolveIconFile_PicksNearestLargerSize`, `IconNameForPath_UsesDesktopEntryIcon`, `IconNameForPath_MapsMimeToIconName`, `LinuxAutostart_WritesDesktopFileWithMinimized`, `LinuxAutostart_QuotesExecPathWithSpaces`. Build the icon theme fixtures in a temp dir.
- [ ] **Step 2: Run and confirm they fail; Step 3: implement; Step 4: run and confirm they pass** (`dotnet test DesktopGridfinity.CrossPlatform.slnf --filter Linux`).
- [ ] **Step 5: Manual check** on GNOME X11, KDE X11 and one Wayland session against `docs/platform-support.md`: pinning, icons for folders, `.desktop` launchers, images and PDFs, launching, "Show in Files", hotkey (X11 only), autostart after re-login. Update `docs/platform-support.md` with anything that differs.
- [ ] **Step 6: Commit:** `git commit -am "feat(linux): X11 pinning and hotkey, freedesktop icons, .desktop launch, XDG autostart, tarball"`

---

### Task 10: Packaging, release CI and docs

**Files:**
- Modify: `.github/workflows/dotnet-build.yml`. Job `package-macos` on `macos-latest`: publish self-contained `osx-arm64` and `osx-x64`, run `packaging/macos/build-app.sh` (assemble `DesktopGridfinity.app`, ad-hoc `codesign --force --deep -s -`), zip each as `DesktopGridfinity-macos-<arch>.zip`. Job `package-linux` on `ubuntu-latest`: publish `linux-x64` self-contained, run `build-tarball.sh` → `DesktopGridfinity-linux-x64.tar.gz` containing the binary, the `.desktop` file, the icons and an `install.sh` that copies into `~/.local/share` and `~/.local/bin`. Attach all of these to the tagged GitHub Release next to the Windows assets.
- Modify: `README.md` (new "macOS & Linux" section: install steps, the Gatekeeper "Open anyway" note for unsigned builds, a link to `docs/platform-support.md`, the Wayland limitations). Update the architecture mermaid diagram with `CrossPlatform` → `Core`.
- Modify: `Directory.Build.props` (`<Version>` 2.0.0)

- [ ] **Step 1:** Implement the jobs. Push a test tag on a fork or branch (`v2.0.0-rc1`) and check that all five artifacts upload.
- [ ] **Step 2:** Download each artifact on a real machine and do a clean install. Check that the app starts, creates its config in the documented location, and that uninstalling (deleting the .app, or the files `install.sh` lists) leaves no autostart entry behind.
- [ ] **Step 3:** Commit: `git commit -am "ci/docs: macOS and Linux packages, release assets, v2.0.0"`

---

## Open decisions for the owner (before Task 7)

- **Code signing:** an Apple Developer ID ($99/yr) removes Gatekeeper warnings and makes notarisation possible. Without it, macOS users must right-click → Open the first time. The plan assumes ad-hoc signing.
- **Linux distribution format:** the plan ships a tarball. Flatpak would make GNOME and KDE installs nicer, but its sandbox blocks X11 window-state hints unless given `--socket=x11` and broad filesystem access. Revisit after v2.0.
- **Wayland native:** if Avalonia's native Wayland backend is stable by the time of execution, re-run the Task 1 spike on it. Pinning will likely need `zwlr_layer_shell_v1` on KDE and wlroots compositors, and remain impossible on GNOME without a Shell extension.
