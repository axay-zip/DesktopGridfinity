# Phase 1 — WPF Visual Refresh Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Make the Windows WPF app look and feel like a polished Windows 11 app without changing what it does. Along the way, move the colour and layout maths into `DesktopGridfinity.Core` so the Phase 2 Avalonia app can reuse it.

**Architecture:** All colour decisions move out of `GridfinityWindow.xaml.cs` into pure, tested functions in `Core/Theming`. WPF turns their output into brushes stored as window resources. Item tiles and tabs switch from hand-built `Border`s to `ItemsControl` + `DataTemplate` driven by small view models, and get animated visual states. Shell icons load off the UI thread.

**Tech Stack:** .NET 8, WPF, WPF-UI 4.3.0 (`ui:SymbolIcon`, Fluent System Icons), CommunityToolkit.Mvvm 8.4.0, xUnit 2.9.

**Spec:** There is no separate spec document. The design comes from the project review in the conversation that produced this plan: Fluent icons instead of glyphs, Windows 11 corner radii and typography, hover and selection animations, drop overlay, empty state, async icons, theme presets, wallpaper-matched preset, custom item icons, colour tokens instead of hard-coded colours, and templated tiles.

## Global Constraints

- Target frameworks stay as they are: `net8.0` for Core and `net8.0-windows` for App, Interop and Setup.
- `DesktopGridfinity.Core` must not reference WPF, WinForms or any Windows API. It must build and pass its tests on Linux (`dotnet test tests/DesktopGridfinity.Core.Tests`).
- `config.json` stays at `schemaVersion: 2`. Any new field is optional with a default, and every existing config loads with no migration.
- No behaviour changes beyond visuals, except the bug fixes listed under Review Focus.
- Windows 10 19041+ must still work. Windows 11-only DWM calls are already no-ops there, and the visuals must still read well without them.
- Animation durations: 120 ms for hover and selection, 160 ms for roll-up (already in the code), 180 ms for quick-hide (already in the code). Easing: `QuadraticEase` with `EaseOut`.
- Corner radii: outer Gridfinity frame 8, tiles 4, label pills 4, quick-hide pill 8.
- Fonts: `Segoe UI Variable Display, Segoe UI` for titles, `Segoe UI Variable Text, Segoe UI` for everything else.
- Every task that touches WPF ends with a manual check on a real Windows desktop. The app has no UI automation.

## Review Focus

1. **Per-Gridfinity accent override.** Today `RenderTabsAndItems` ignores `Appearance.AccentColorHex` (it uses `_coordinator.EffectiveAccentColor`), so the tab underline and tile hover stay the system accent. Expected: every accent-coloured element uses the override. Test: `Resolve_UsesOverrideAccent…` and `Build_AccentUsesResolvedAccentHex` (Task 1).
2. **Clear Glass labels in dark mode on a bright wallpaper.** The current dark label pill (alpha 148) gives about 4.4:1 contrast over white, which is below 4.5:1. Expected: labels stay readable on any wallpaper. Test: `Build_ClearGlass_LabelPillContrast_AtLeast4_5_OverWorstCaseWallpaper` (Task 1).
3. **Bad colour strings in a hand-edited config** (`""`, `"#12"`, `"blue"`, `null`). Expected: fall back to the default colour with no crash. Test: `ColorHexTests` (Task 1).
4. **Switching tabs while a large folder portal is still loading icons.** Expected: icons from the previous tab never appear on the new tab's tiles. Test: `Load_DiscardsIconsFromSupersededLoad` (Task 4).
5. **Windows 10 (no system backdrop) with Acrylic or Mica selected.** Today the background alpha assumes DWM blur, so the frame is nearly see-through on Windows 10. Expected: an opaque-enough tint. Test: `Build_DwmMaterialWithoutSystemBackdrop_UsesPlainAlphaRule` (Task 1).

**Deliberately out of scope:** keyboard navigation between tiles. The windows use `WS_EX_NOACTIVATE` and `MA_NOACTIVATE` to stay pinned to the desktop, so they never get keyboard focus. Changing that risks the z-order pinning, so it needs its own design.

---

## File Map

| File | Responsibility |
|---|---|
| `src/DesktopGridfinity.Core/Theming/Rgba.cs` | Colour value, alpha compositing, WCAG contrast |
| `src/DesktopGridfinity.Core/Theming/ColorHex.cs` | Parse and format `#RGB` / `#RRGGBB` / `#AARRGGBB` |
| `src/DesktopGridfinity.Core/Theming/AppearanceResolver.cs` | Global vs per-Gridfinity override resolution |
| `src/DesktopGridfinity.Core/Theming/PaletteBuilder.cs` | All surface, text, border and hover colours for one Gridfinity |
| `src/DesktopGridfinity.Core/Theming/ThemePresets.cs` | Named appearance presets and the wallpaper-derived preset |
| `src/DesktopGridfinity.Core/Theming/DominantColor.cs` | Dominant-colour extraction from raw pixels |
| `src/DesktopGridfinity.Core/Services/FolderPortalReader.cs` | Lists a folder portal's contents (moved from the window) |
| `src/DesktopGridfinity.Core/Services/ScreenCoordinateService.cs` | Gains `CalculateTileWidth` |
| `src/DesktopGridfinity.App/Themes/GridfinityStyles.xaml` | Radii, fonts, durations, tile, tab and button styles |
| `src/DesktopGridfinity.App/Themes/PaletteResources.cs` | Writes a `GridfinityPalette` into a window's resources as brushes |
| `src/DesktopGridfinity.App/ViewModels/ItemTileViewModel.cs`, `ItemsPanelViewModel.cs`, `TabViewModel.cs` | Tile and tab state for the templates |
| `src/DesktopGridfinity.Interop/StaIconWorker.cs` | Dedicated STA thread for shell icon extraction |
| `src/DesktopGridfinity.Interop/WallpaperService.cs` | Reads the current wallpaper path |
| `tests/DesktopGridfinity.App.Tests/` | New Windows-only test project for the view models |

---

### Task 1: Core theming — colours, resolver, palette

**Files:**
- Create: `src/DesktopGridfinity.Core/Theming/Rgba.cs`, `ColorHex.cs`, `AppearanceResolver.cs`, `PaletteBuilder.cs`
- Test: `tests/DesktopGridfinity.Core.Tests/Theming/ColorHexTests.cs`, `AppearanceResolverTests.cs`, `PaletteBuilderTests.cs`

**Interfaces:**
- Produces:
  ```csharp
  namespace DesktopGridfinity.Core.Theming;
  public readonly record struct Rgba(byte R, byte G, byte B, byte A = 255)
  {
      public Rgba WithAlpha(byte a);
      public Rgba CompositeOver(Rgba opaqueBackground);          // returns opaque colour
      public static double ContrastRatio(Rgba a, Rgba b);        // WCAG 2.x, both treated as opaque
      public static Rgba Mix(Rgba a, Rgba b, double t);          // t=0 → a, t=1 → b, per channel Math.Round(a+(b-a)*t), alpha from a
  }
  public static class ColorHex
  {
      public static bool TryParse(string? hex, out Rgba color);   // "#RGB", "#RRGGBB", "#AARRGGBB", leading '#' optional
      public static Rgba ParseOrDefault(string? hex, Rgba fallback);
      public static string ToHex(Rgba c);                         // "#RRGGBB" when A==255 else "#AARRGGBB"
  }
  public sealed record ResolvedAppearance(BackdropMaterial Backdrop, double Opacity, BackgroundStyleMode BackgroundStyle,
      string? PrimaryHex, string? SecondaryHex, string? AccentHex, IconSizeMode IconSize);
  public static class AppearanceResolver
  {
      public static ResolvedAppearance Resolve(AppConfig global, GridfinityConfig gridfinity);
  }
  public sealed record ThemeContext(bool IsDark, bool SupportsSystemBackdrop, Rgba SystemAccent);
  public sealed record GridfinityPalette(Rgba Background, Rgba? BackgroundGradientEnd, Rgba Foreground, Rgba ForegroundMuted,
      Rgba Accent, Rgba HeaderTint, Rgba Divider, Rgba BorderIdle, Rgba BorderHover, Rgba TileHover, Rgba TileHoverBorder,
      Rgba TileSelected, Rgba LabelPill, bool UseTextShadow, Rgba DropOverlay);
  public static class PaletteBuilder
  {
      public static GridfinityPalette Build(ResolvedAppearance appearance, ThemeContext context);
  }
  ```

**Rules to port exactly from `GridfinityWindow.RefreshAppearance` and `BuildItemCard` (lines 113-230, 416-520):**
- Default backgrounds: dark `(28,33,43)` / `(17,22,31)`, light `(245,248,252)` / `(228,236,247)`. Foreground: dark `(246,248,252)`, light `(17,24,39)`. `ForegroundMuted` = foreground with A=185.
- Background alpha: ClearGlass → `clamp(round(min(op,0.35)*255), 8, 120)`. Solid → 255. Mica, Acrylic or Tabbed **with `SupportsSystemBackdrop`** → `clamp(round(op*155), 12, 180)`. Everything else, **including Mica, Acrylic or Tabbed without system backdrop** → `clamp(round(op*255), 14, 255)`.
- `BackgroundGradientEnd` is non-null only for `SubtleGradient`.
- Header tint, divider, idle border, tile hover: use the existing ARGB literals. `BorderHover` = accent with A=195. `TileHoverBorder` = accent with A=120. `TileSelected` = accent with A=56. `DropOverlay` = accent with A=40.
- `LabelPill` is transparent (A=0) unless ClearGlass. Then it is dark `(14,18,26)` / light `(248,250,253)`, with the alpha chosen to satisfy the contrast test. Start from the current 148 / 182 and raise until the test passes (176 / 182 is expected).
- `UseTextShadow` = ClearGlass.
- Accent = `ColorHex.ParseOrDefault(appearance.AccentHex, context.SystemAccent)`.
- Resolver: when `OverrideGlobal` is false, every field comes from `AppConfig`. When it is true, each non-null or non-blank override field wins and the rest fall back to global. AccentHex: override `AccentColorHex` if set, otherwise `global.SyncWindowsAccent ? null : global.CustomAccentHex`.

- [ ] **Step 1: Write the failing tests**

```csharp
// ColorHexTests
[Theory]
[InlineData("#0078D4", 0x00, 0x78, 0xD4, 0xFF)]
[InlineData("0078D4", 0x00, 0x78, 0xD4, 0xFF)]
[InlineData("#F0A", 0xFF, 0x00, 0xAA, 0xFF)]
[InlineData("#800078D4", 0x00, 0x78, 0xD4, 0x80)]
public void TryParse_AcceptsSupportedForms(string hex, byte r, byte g, byte b, byte a)
    => Assert.True(ColorHex.TryParse(hex, out var c) && c == new Rgba(r, g, b, a));

[Theory] [InlineData(null)] [InlineData("")] [InlineData("#12")] [InlineData("blue")] [InlineData("#GG0000")]
public void TryParse_RejectsInvalid(string? hex) => Assert.False(ColorHex.TryParse(hex, out _));

[Fact] public void ToHex_RoundTrips() => Assert.Equal("#0078D4", ColorHex.ToHex(new Rgba(0, 0x78, 0xD4)));

// AppearanceResolverTests
[Fact] public void Resolve_IgnoresOverrideFieldsWhenOverrideGlobalIsFalse()   // set Appearance.Backdrop=Mica, OverrideGlobal=false, global=Acrylic → Acrylic
[Fact] public void Resolve_UsesOverrideFieldsWhenOverrideGlobalIsTrue()
[Fact] public void Resolve_FallsBackPerFieldWhenOverrideFieldIsNull()       // override Opacity only → Backdrop from global
[Fact] public void Resolve_UsesOverrideAccentEvenWhenSyncingSystemAccent()  // AccentColorHex="#FF0000" → "#FF0000"
[Fact] public void Resolve_AccentIsNullWhenSyncingSystemAccentWithoutOverride()
[Fact] public void Resolve_AccentIsCustomHexWhenNotSyncing()                // SyncWindowsAccent=false, CustomAccentHex="#00B7C3"

// PaletteBuilderTests  (helper: Ctx(isDark:true, supports:true, accent:#0078D4))
[Fact] public void Build_AcrylicWithSystemBackdrop_UsesDwmAlphaRule()        // op 0.78 → Background.A == 121, RGB == (0x1C,0x21,0x2B)
[Fact] public void Build_DwmMaterialWithoutSystemBackdrop_UsesPlainAlphaRule() // op 0.78, supports:false → A == 199
[Fact] public void Build_ClearGlass_CapsAlpha()                              // op 0.9 → A == 89; UseTextShadow == true
[Fact] public void Build_Solid_IsOpaque()                                    // A == 255
[Fact] public void Build_GradientEndOnlyForSubtleGradient()
[Fact] public void Build_AccentUsesResolvedAccentHex()                       // AccentHex "#FF0000" → Accent, BorderHover(A195), TileSelected(A56) all red
[Fact] public void Build_InvalidPrimaryHex_FallsBackToThemeDefault()         // "#12" → (28,33,43)
[Theory] [InlineData(true)] [InlineData(false)]
public void Build_ClearGlass_LabelPillContrast_AtLeast4_5_OverWorstCaseWallpaper(bool isDark)
{
    var p = PaletteBuilder.Build(ClearGlass(op: 0.25), Ctx(isDark));
    var worstWallpaper = isDark ? new Rgba(255, 255, 255) : new Rgba(0, 0, 0);
    Assert.True(Rgba.ContrastRatio(p.Foreground, p.LabelPill.CompositeOver(worstWallpaper)) >= 4.5);
}
```

- [ ] **Step 2: Run the tests and confirm they fail**

Run: `dotnet test tests/DesktopGridfinity.Core.Tests --filter "FullyQualifiedName~Theming"`
Expected: build fails, because the `DesktopGridfinity.Core.Theming` types don't exist yet.

- [ ] **Step 3: Implement the four files** following the rules above. `ContrastRatio` uses sRGB relative luminance: `(L1+0.05)/(L2+0.05)`, linearising each channel with the `0.03928 / 12.92 / ((c+0.055)/1.055)^2.4` formula.

- [ ] **Step 4: Run the tests and confirm they pass**

Run: `dotnet test tests/DesktopGridfinity.Core.Tests`
Expected: all pass (17 existing plus the new ones). Run it on Linux as well to prove Core stays portable.

- [ ] **Step 5: Commit**

```bash
git add src/DesktopGridfinity.Core/Theming tests/DesktopGridfinity.Core.Tests/Theming
git commit -m "feat(core): add platform-neutral theming (colour parsing, appearance resolver, palette)"
```

---

### Task 2: Wire the palette into WPF, add style tokens, typography and corners

**Files:**
- Create: `src/DesktopGridfinity.App/Themes/GridfinityStyles.xaml`, `src/DesktopGridfinity.App/Themes/PaletteResources.cs`
- Modify: `src/DesktopGridfinity.App/App.xaml` (merge `GridfinityStyles.xaml` after the WPF-UI dictionaries)
- Modify: `src/DesktopGridfinity.App/Views/GridfinityWindow.xaml` and `.xaml.cs` (`RefreshAppearance`, `UpdateBorderGlow`, `RenderTabsAndItems`, `RenderItemsForTab`, `CreateContrastShadow` call sites)
- Modify: `src/DesktopGridfinity.App/Views/QuickHideButtonWindow.xaml` (CornerRadius 8, `Gf.*` brushes)
- Modify: `src/DesktopGridfinity.App/Services/GridfinityCoordinator.cs:435` (`ParseColorOrDefault` delegates to `ColorHex.ParseOrDefault`)
- Modify: `src/DesktopGridfinity.Interop/DwmBackdropService.cs` (add `public static bool SupportsSystemBackdrop` = Windows build ≥ 22621)

**Interfaces:**
- Consumes: `AppearanceResolver.Resolve`, `PaletteBuilder.Build`, `ThemeContext`, `GridfinityPalette` (Task 1)
- Produces:
  - `static class PaletteResources { void Apply(FrameworkElement target, GridfinityPalette p); static Color ToColor(this Rgba c); }` writes frozen `SolidColorBrush`es under the keys `Gf.Background` (a `LinearGradientBrush` at 45° when there is a gradient end), `Gf.Foreground`, `Gf.ForegroundMuted`, `Gf.Accent`, `Gf.HeaderTint`, `Gf.Divider`, `Gf.BorderIdle`, `Gf.BorderHover`, `Gf.TileHover`, `Gf.TileHoverBorder`, `Gf.TileSelected`, `Gf.LabelPill`, `Gf.DropOverlay`, plus `bool` key `Gf.UseTextShadow`.
  - `GridfinityStyles.xaml` keys: `Gf.FrameRadius` (8), `Gf.TileRadius` (4), `Gf.PillRadius` (4), `Gf.TitleFont`, `Gf.BodyFont`, `Gf.HoverDuration` (`0:0:0.12`), and styles `Gf.HeaderIconButton`, `Gf.TabButton`, `Gf.Tile` (filled in by Tasks 3–4).
  - `GridfinityWindow` gets `private GridfinityPalette _palette;`, set in `RefreshAppearance` and read by everything else.

Rules:
- Every literal `Color.FromArgb` / `FromRgb` in `GridfinityWindow.xaml.cs` is removed. XAML uses `{DynamicResource Gf.*}`.
- Title: `Gf.TitleFont`, SemiBold 13, still uppercased (keep the current identity). Labels: `Gf.BodyFont` 12.
- Gridfinity windows: `ApplyBackdrop(..., metroSmallCorners: false)` (DWM 8 px rounding). Set `WindowChrome.CornerRadius` and `OuterFrame.CornerRadius` to 8.
- High contrast: when `SystemParameters.HighContrast` is true, `PaletteResources.Apply` maps the keys to `SystemColors` brushes (Window, WindowText, Highlight, GrayText) instead of the palette. Re-run on `SystemParameters.StaticPropertyChanged` for `HighContrast`.

- [ ] **Step 1: Implement `PaletteResources` and `GridfinityStyles.xaml`, then move the window to `DynamicResource` brushes and `_palette`.**
- [ ] **Step 2: Build.** Run `dotnet build DesktopGridfinity.sln -c Release` on Windows. Expected: 0 errors, and `grep -n "Color.From" src/DesktopGridfinity.App/Views/GridfinityWindow.xaml.cs` prints nothing.
- [ ] **Step 3: Manual check on Windows.** For each backdrop (Mica, Acrylic, Tabbed, Clear Glass) × (Light, Dark): the frame has 8 px corners, the title uses Segoe UI Variable, and a per-Gridfinity accent override now colours the tab underline and tile hover. Turn on a High Contrast theme and confirm the Gridfinity shows system colours.
- [ ] **Step 4: Commit**

```bash
git add src/DesktopGridfinity.App src/DesktopGridfinity.Interop/DwmBackdropService.cs
git commit -m "feat(app): drive Gridfinity colours from Core palette; Win11 radii and typography"
```

---

### Task 3: Fluent icons in the header, tabs and fallback tiles

**Files:**
- Modify: `src/DesktopGridfinity.App/Views/GridfinityWindow.xaml:104-160` (RollUp, Menu, AddTab buttons), `GridfinityWindow.xaml.cs:457` (folder emoji fallback), `ApplyRollUpState` (`▸`/`▾` swap)
- Modify: `src/DesktopGridfinity.App/Views/QuickHideButtonWindow.xaml` (replace the `Path` eye with `ui:SymbolIcon`)
- Modify: `src/DesktopGridfinity.App/Themes/GridfinityStyles.xaml` (`Gf.HeaderIconButton`: 28×28, transparent, `Gf.TileHover` background on hover with a 120 ms `ColorAnimation`, CornerRadius 4)

Symbols: roll-up `ChevronDown24` (expanded) / `ChevronRight24` (rolled up), menu `MoreHorizontal24`, add tab `Add24`, lock indicator `LockClosed16` next to the text, fallback folder `Folder24`, fallback file `Document24`, quick-hide `Eye24` / `EyeOff24` depending on state. Icon size 14, `Foreground="{DynamicResource Gf.Foreground}"`.

- [ ] **Step 1: Replace the glyphs** (`xmlns:ui="http://schemas.lepo.co/wpfui/2022/xaml"` in both windows). The rolled-up state toggles `SymbolIcon.Symbol` instead of `Content`.
- [ ] **Step 2: Build.** Run `dotnet build -c Release`. Expected: 0 errors, and `grep -nP "[▾▸⋯📁]" src/DesktopGridfinity.App -r` prints nothing.
- [ ] **Step 3: Manual check.** All icons render crisply at 100 %, 150 % and 200 % scaling. Header buttons fade their background in about 120 ms on hover. The quick-hide icon switches between Eye and EyeOff.
- [ ] **Step 4: Commit:** `git commit -am "feat(app): Fluent System Icons for header, quick-hide and fallback tiles"`

---

### Task 4: Templated tiles and tabs with animated states; folder portal reader in Core

**Files:**
- Create: `src/DesktopGridfinity.Core/Services/FolderPortalReader.cs`
- Modify: `src/DesktopGridfinity.Core/Services/ScreenCoordinateService.cs` (add `CalculateTileWidth`)
- Create: `src/DesktopGridfinity.App/ViewModels/ItemTileViewModel.cs`, `ItemsPanelViewModel.cs`, `TabViewModel.cs`
- Modify: `src/DesktopGridfinity.App/DesktopGridfinity.App.csproj` (add `CommunityToolkit.Mvvm` 8.4.0)
- Modify: `GridfinityWindow.xaml` (replace `ItemsWrapPanel` with `ItemsControl x:Name="TilesControl"` using a `WrapPanel` panel and a `DataTemplate`; `TabsControl` gets a `DataTemplate`), `GridfinityWindow.xaml.cs` (delete `BuildItemCard`, `GetEffectiveItemsCached`'s enumeration, tab `Button` construction; keep the context-menu, launch and remove logic as handlers that receive the view model)
- Modify: `GridfinityStyles.xaml` (`Gf.Tile`, `Gf.TabButton` with storyboards)
- Create: `tests/DesktopGridfinity.App.Tests/DesktopGridfinity.App.Tests.csproj` (`net8.0-windows`, `UseWPF`, xUnit 2.9.2, refs App), `ItemsPanelViewModelTests.cs`
- Test: `tests/DesktopGridfinity.Core.Tests/FolderPortalReaderTests.cs`, add cases to `ScreenCoordinateServiceTests.cs`
- Modify: `DesktopGridfinity.sln` (add App.Tests), `.github/workflows/dotnet-build.yml` (add a `dotnet test` step for App.Tests)

**Interfaces:**
- Consumes: `GridfinityPalette` keys (Task 2), `ScreenCoordinateService.CalculateGridColumns`
- Produces:
  ```csharp
  // Core
  public static class FolderPortalReader
  {   // folders first, then files; each group sorted StringComparer.OrdinalIgnoreCase; skips FileAttributes.Hidden;
      // caps 120 folders / 200 files (current limits); returns [] when the folder is missing or unreadable
      public static List<GridfinityItem> Read(string folderPath, int maxFolders = 120, int maxFiles = 200);
  }
  public static double CalculateTileWidth(double viewportWidth, IconSizeMode mode);
  // CompactList: Max(120, vw-4); else Max(68, Floor((vw-2)/CalculateGridColumns(vw,mode)) - 4)   (current formula)

  // App
  public sealed partial class ItemTileViewModel : ObservableObject
  {   GridfinityItem Item; string Name; string ToolTip; bool CanRemove; double TileWidth; double IconSize; IconSizeMode Mode;
      [ObservableProperty] bool isSelected; [ObservableProperty] ImageSource? icon; }
  public sealed class ItemsPanelViewModel
  {   ObservableCollection<ItemTileViewModel> Tiles { get; }
      bool IsEmpty { get; }
      void Load(IReadOnlyList<GridfinityItem> items, IconSizeMode mode, double viewportWidth, bool canRemove,
                Func<GridfinityItem, bool, Task<ImageSource?>> iconLoader);   // bool = jumbo
      void Select(ItemTileViewModel tile);   // single selection; null-safe
      void ClearSelection(); }
  public sealed record TabViewModel(GridfinityTab Tab, bool IsSelected, string ToolTip);
  ```
  Icon sizes stay 24 / 36 / 48 / 20 for Small / Medium / Large / CompactList. Jumbo for Medium and Large.

Visual states (all 120 ms `ColorAnimation` / `DoubleAnimation`):
- Tile hover: background → `Gf.TileHover`, border → `Gf.TileHoverBorder`, `RenderTransform` `TranslateY` 0 → -1.
- Tile selected (single click): background `Gf.TileSelected` and border `Gf.Accent`. Clicking empty body space or pressing Esc on the window clears it.
- Tab: the selected tab's 2 px underline animates `ScaleX` 0 → 1 from the centre. Unselected tabs use `Gf.ForegroundMuted`.
- When `Gf.UseTextShadow` is true, labels sit in a `Gf.PillRadius` border with a `Gf.LabelPill` background and the existing drop shadow.

- [ ] **Step 1: Write the failing Core tests**

```csharp
[Fact] public void Read_ListsFoldersFirstThenFiles_EachSortedCaseInsensitively()   // create "b.txt","A.txt","zdir","Cdir" → Cdir, zdir, A.txt, b.txt
[Fact] public void Read_SkipsHiddenEntries()   // create ".secret" and call File.SetAttributes(path, Hidden) (Unix already reports dotfiles as Hidden; Windows needs the attribute) → not returned
[Fact] public void Read_AppliesCaps()          // 5 files, maxFiles: 3 → 3 files
[Fact] public void Read_MissingFolder_ReturnsEmpty()
[Theory] [InlineData(300, IconSizeMode.Medium)] [InlineData(150, IconSizeMode.Large)] [InlineData(400, IconSizeMode.CompactList)]
public void CalculateTileWidth_MatchesLegacyFormula(double vw, IconSizeMode mode) { /* assert against formula above */ }
```

- [ ] **Step 2: Write the failing App tests** (`ItemsPanelViewModelTests`)

```csharp
[Fact] public void Load_CreatesOneTilePerItemWithSharedTileWidth()
[Fact] public void Select_IsExclusive()                                   // select A then B → only B.IsSelected
[Fact] public void Load_ClearsSelection()
[Fact] public async Task Load_AssignsIconsWhenLoaderCompletes()           // loader returns a frozen 1×1 BitmapSource
[Fact] public async Task Load_DiscardsIconsFromSupersededLoad()
{   // first Load uses a TaskCompletionSource loader; second Load (different items) completes immediately;
    // then complete the first TCS → none of the second load's tiles get the first load's icon, and the old tiles are gone.
}
```

- [ ] **Step 3: Run the tests and confirm they fail.** Run `dotnet test tests/DesktopGridfinity.Core.Tests` (on any OS) and `dotnet test tests/DesktopGridfinity.App.Tests` (on Windows). Expected: compile errors for the missing types.
- [ ] **Step 4: Implement** `FolderPortalReader`, `CalculateTileWidth` and the view models. `ItemsPanelViewModel.Load` increments a private generation counter and ignores loader results whose generation is stale. Icon assignment is marshalled with `SynchronizationContext.Current` captured at `Load` time (tests run without one, so assign directly).
- [ ] **Step 5: Run the tests and confirm they pass.** Same commands. Expected: all green.
- [ ] **Step 6: Switch the window to templates** using `ItemsPanelViewModel`. `FileSystemWatcher` debounce stays in the window and now calls `FolderPortalReader.Read`. Build with `dotnet build -c Release`, 0 errors.
- [ ] **Step 7: Manual check.** Hover lift and fade are smooth. Single click selects and double click launches (the existing 600 ms rule stays). The right-click menu works as before. Switching tabs animates the underline. Resizing the width reflows tiles. Clear Glass labels show pills.
- [ ] **Step 8: Commit**

```bash
git add src tests DesktopGridfinity.sln .github/workflows/dotnet-build.yml
git commit -m "feat(app): templated, animated tiles and tabs; FolderPortalReader in Core"
```

---

### Task 5: Load shell icons off the UI thread; support custom item icons

**Files:**
- Create: `src/DesktopGridfinity.Interop/StaIconWorker.cs`
- Modify: `src/DesktopGridfinity.Interop/ShellIconService.cs` (add `GetIconAsync`; the existing sync `GetIcon` stays for the tray and settings)
- Modify: `GridfinityWindow.xaml.cs` (pass `ShellIconService.GetIconAsync` as the `iconLoader`; add "Change Icon…" and "Reset Icon" to the tile context menu for non-portal items)

**Interfaces:**
- Consumes: `ItemsPanelViewModel.Load(..., iconLoader)` (Task 4), `GridfinityItem.CustomIconPath` (existing, currently unused)
- Produces:
  ```csharp
  internal sealed class StaIconWorker : IDisposable { Task<T> Run<T>(Func<T> work, CancellationToken ct = default); }  // one background STA thread, BlockingCollection queue
  public static Task<ImageSource?> GetIconAsync(GridfinityItem item, bool jumbo);
  // CustomIconPath set and file exists: .png/.jpg/.jpeg/.bmp/.ico → BitmapDecoder (OnLoad, frozen); .exe/.dll → existing extraction on that path.
  // Otherwise → existing ExtractIconInternal(item.TargetPath, item.IsFolder, jumbo). Results frozen, cached under the same key scheme as GetIcon.
  ```
  "Change Icon…" opens `Microsoft.Win32.OpenFileDialog` filtered to `Images and icons|*.png;*.jpg;*.jpeg;*.bmp;*.ico;*.exe;*.dll`, sets `CustomIconPath`, saves the config and re-renders. "Reset Icon" (only shown when a custom icon is set) clears it.

- [ ] **Step 1: Implement `StaIconWorker` and `GetIconAsync`,** then switch the window's loader over.
- [ ] **Step 2: Build.** Run `dotnet build -c Release`. Expected: 0 errors.
- [ ] **Step 3: Manual check.** Link a tab to a folder with 200+ files. The window appears straight away with placeholder icons (Task 3 fallbacks), and real icons fill in without the UI freezing. Set a custom `.png` icon on an item; it survives an app restart. Reset brings back the shell icon.
- [ ] **Step 4: Commit:** `git commit -am "feat: async shell icon loading on a dedicated STA worker; custom item icons"`

---

### Task 6: Drop overlay and empty state

**Files:**
- Modify: `GridfinityWindow.xaml` (add `DropOverlay` Border over the body: `Gf.DropOverlay` fill, 2 px dashed `Gf.Accent` stroke via a `Rectangle` with `StrokeDashArray="4 3"`, `RadiusX/Y` 6, centred `SymbolIcon ArrowDownload24` plus `DropOverlayText`. Replace `EmptyHintText` with an `EmptyState` StackPanel: `SymbolIcon` 32 px at 0.5 opacity, a line of text, and a `ui:Button Appearance="Secondary"` "Link a folder…")
- Modify: `GridfinityWindow.xaml.cs` (`OnDragOver` shows the overlay with a 120 ms opacity fade; `OnDragLeave` and `OnDrop` hide it. The empty-state button calls the same handler as the tab menu's "Link Tab to Local Folder..." — extract that menu click body into `private void LinkActiveTabToFolder()`)

Copy (exact):
- Overlay on a normal tab: **"Drop to add to {TabTitle}"**. On a folder-portal tab: **"Drop into {folder name}"**.
- Empty state, normal tab: **"Drag files, folders or shortcuts here"**. Button: **"Link a folder…"**.
- Empty state, portal tab whose folder is empty: **"This folder is empty"** (no button).

- [ ] **Step 1: Implement.** Make sure the overlay has `IsHitTestVisible="False"` so it never blocks the drop.
- [ ] **Step 2: Build.** Run `dotnet build -c Release`. Expected: 0 errors.
- [ ] **Step 3: Manual check.** Drag a file from Explorer: the overlay fades in with the right text, fades out when you leave, and the drop still offers Move/Copy for desktop items. An empty tab shows the new empty state, and the button opens the folder picker.
- [ ] **Step 4: Commit:** `git commit -am "feat(app): drop-target overlay and redesigned empty state"`

---

### Task 7: Theme presets in Settings

**Files:**
- Create: `src/DesktopGridfinity.Core/Theming/ThemePresets.cs`
- Test: `tests/DesktopGridfinity.Core.Tests/Theming/ThemePresetsTests.cs`
- Modify: `src/DesktopGridfinity.App/Views/SettingsWindow.xaml` (in the "DWM Backdrop & Surface" card, above `BackdropMaterial`: a `ComboBox x:Name="ThemePresetCombo"` with an "Apply" button) and `SettingsWindow.xaml.cs`

**Interfaces:**
- Produces:
  ```csharp
  public sealed record ThemePreset(string Id, string DisplayName, BackdropMaterial Backdrop, double Opacity,
      BackgroundStyleMode BackgroundStyle, string PrimaryHex, string SecondaryHex, AppThemeMode? ThemeMode);
  public static class ThemePresets
  {
      public static IReadOnlyList<ThemePreset> All { get; }
      public static void ApplyTo(AppConfig config, ThemePreset preset);   // sets Global* fields (+ ThemeMode when non-null); never touches per-Gridfinity overrides
  }
  ```
  Presets (exact): `frosted` "Frosted" Acrylic 0.70 TintedGlass `#1C212B`/`#11161F` null · `midnight` "Midnight" Mica 0.92 SubtleGradient `#0B1020`/`#1A1F3A` Dark · `paper` "Paper" Mica 0.95 Solid `#F7F5F0`/`#ECE8DF` Light · `clear` "Clear Glass" ClearGlass 0.25 TintedGlass `#10141C`/`#10141C` null.

- [ ] **Step 1: Write the failing tests:** `All_HasUniqueIds`, `All_HexValuesParse` (via `ColorHex.TryParse`), `ApplyTo_SetsGlobalFields`, `ApplyTo_LeavesThemeModeWhenPresetThemeIsNull`, `ApplyTo_DoesNotTouchGridfinityOverrides`.
- [ ] **Step 2: Run them and confirm they fail.** `dotnet test tests/DesktopGridfinity.Core.Tests --filter ThemePresets` → compile error.
- [ ] **Step 3: Implement `ThemePresets`.**
- [ ] **Step 4: Run them and confirm they pass.**
- [ ] **Step 5: Add the Settings UI.** "Apply" calls `ThemePresets.ApplyTo`, then the existing `_coordinator.SaveAndApplyTheme()` and refreshes all Gridfinities. Manual check: each preset visibly changes every Gridfinity that has no override.
- [ ] **Step 6: Commit:** `git commit -am "feat: theme presets (Frosted, Midnight, Paper, Clear Glass)"`

---

### Task 8: Wallpaper-matched preset

**Files:**
- Create: `src/DesktopGridfinity.Core/Theming/DominantColor.cs`, `src/DesktopGridfinity.Interop/WallpaperService.cs`
- Modify: `src/DesktopGridfinity.Core/Theming/ThemePresets.cs` (add `FromWallpaper`), `SettingsWindow.xaml(.cs)` (preset list gains "Match Wallpaper")
- Test: `tests/DesktopGridfinity.Core.Tests/Theming/DominantColorTests.cs`, add cases to `ThemePresetsTests.cs`

**Interfaces:**
- Produces:
  ```csharp
  public static class DominantColor { public static Rgba FromBgra32(ReadOnlySpan<byte> pixels, int width, int height); }
  public static ThemePreset FromWallpaper(Rgba dominant, bool isDark);  // Id "wallpaper", "Match Wallpaper", Acrylic 0.78 SubtleGradient, ThemeMode null
  //   PrimaryHex   = ToHex(Mix(dominant, isDark ? black : white, 0.75))
  //   SecondaryHex = ToHex(Mix(dominant, isDark ? black : white, 0.88))
  public static class WallpaperService { public static string? TryGetWallpaperPath(); }   // SystemParametersInfo(SPI_GETDESKWALLPAPER=0x0073)
  ```
  Algorithm for `FromBgra32`: sample every pixel when there are ≤ 65 536 pixels, otherwise use a stride so about 65 536 are sampled. Quantise to 4 bits per channel (4096 buckets). Skip pixels with relative luminance < 0.08 or > 0.92 unless every sampled pixel would be skipped. Return the mean colour of the most populated bucket (A=255).

- [ ] **Step 1: Write the failing tests:** `FromBgra32_SolidImage_ReturnsThatColour` (all `(40,90,200)` → within ±8 per channel), `FromBgra32_IgnoresNearWhiteMajority` (70 % white and 30 % `(30,120,60)` → green), `FromBgra32_AllBlack_ReturnsBlack`, `FromWallpaper_Dark_MixesTowardBlack` (dominant `#4080C0`, dark → PrimaryHex `#102030`, SecondaryHex `#080F17`).
- [ ] **Step 2: Run and confirm they fail; Step 3: implement; Step 4: run and confirm they pass.** `dotnet test tests/DesktopGridfinity.Core.Tests --filter "DominantColor|ThemePresets"`
- [ ] **Step 5: Settings wiring.** On "Match Wallpaper", load the wallpaper with `BitmapDecoder`, scale it to 256 px wide with `TransformedBitmap`, convert to `Bgra32`, copy the pixels, run `DominantColor`, then `ApplyTo`. If there is no wallpaper path (for example a solid colour background), show "No wallpaper image found" in an info bar. Manual check with two different wallpapers.
- [ ] **Step 6: Commit:** `git commit -am "feat: Match Wallpaper preset"`

---

### Task 9: Phase 1 wrap-up

- [ ] **Step 1:** Update `README.md` "Features" for presets, custom icons and the drop overlay. Replace "Metro tiles `CornerRadius=3`" with the new radii. Add 2–3 screenshots under `docs/images/` taken at deviceScaleFactor 2 on Windows.
- [ ] **Step 2:** Bump `Directory.Build.props` `<Version>` to `1.2.0` (and the Assembly and File versions).
- [ ] **Step 3:** Run `dotnet test` on both test projects (Windows) and the Core tests on Linux. Everything must pass.
- [ ] **Step 4:** Commit: `git commit -am "docs: Phase 1 visual refresh; v1.2.0"`
