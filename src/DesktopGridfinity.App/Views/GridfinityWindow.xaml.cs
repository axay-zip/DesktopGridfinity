using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using DesktopGridfinity.App.Services;
using DesktopGridfinity.App.Themes;
using DesktopGridfinity.Core.Models;
using DesktopGridfinity.Core.Services;
using DesktopGridfinity.Core.Theming;
using DesktopGridfinity.Interop;
using SymbolIcon = Wpf.Ui.Controls.SymbolIcon;
using SymbolRegular = Wpf.Ui.Controls.SymbolRegular;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using Button = System.Windows.Controls.Button;
using Color = System.Windows.Media.Color;
using DragDropEffects = System.Windows.DragDropEffects;
using DragEventArgs = System.Windows.DragEventArgs;
using Image = System.Windows.Controls.Image;
using Orientation = System.Windows.Controls.Orientation;

namespace DesktopGridfinity.App.Views;

public partial class GridfinityWindow : Window
{
    private const double RolledUpHeight = 64.0;
    private readonly GridfinityCoordinator _coordinator;
    private readonly DispatcherTimer _portalDebounceTimer;

    private double _expandedHeight = 360.0;
    private bool _isHovered;
    private BackdropMaterial _activeBackdrop;
    private GridfinityPalette _palette;

    private string? _lastClickedItemId;
    private long _lastClickTicks;

    private FileSystemWatcher? _portalWatcher;
    private string? _cachedPortalPath;
    private List<GridfinityItem> _cachedPortalItems = [];

    public GridfinityConfig Gridfinity { get; }

    public GridfinityWindow(GridfinityCoordinator coordinator, GridfinityConfig gridfinity)
    {
        _coordinator = coordinator;
        Gridfinity = gridfinity;
        _palette = BuildPalette();
        InitializeComponent();
        SystemParameters.StaticPropertyChanged += OnSystemParametersChanged;

        _portalDebounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
        _portalDebounceTimer.Tick += (_, _) =>
        {
            _portalDebounceTimer.Stop();
            InvalidatePortalCache();
            RenderTabsAndItems();
        };

        SourceInitialized += (_, _) =>
        {
            DesktopWindowPinningService.ConfigureDesktopWindow(
                this,
                getAllowedResizeEdge: () => (IsEffectivelyLocked || Gridfinity.IsRolledUp) ? null : Gridfinity.ActiveResizeEdge,
                shouldPinToBottom: () => true,
                resizeGripPixels: 7);

            RefreshAppearance();
            RenderTabsAndItems();
            ApplyRollUpState(animate: false);
        };

        Closed += (_, _) =>
        {
            SystemParameters.StaticPropertyChanged -= OnSystemParametersChanged;
            _portalDebounceTimer.Stop();
            DisposePortalWatcher();
        };
    }

    private bool IsEffectivelyLocked => _coordinator.Config.LockAllGridfinities || Gridfinity.IsLocked;

    public void ApplyPhysicalScreenRect(ScreenRect physicalRect, double dpiScale)
    {
        _expandedHeight = Math.Max(ScreenCoordinateService.DefaultMinGridfinityHeight, physicalRect.Height / Math.Max(0.5, dpiScale));
        DesktopWindowPinningService.SetWindowBoundsPhysical(this, physicalRect, includeHeight: !Gridfinity.IsRolledUp);
        if (Gridfinity.IsRolledUp)
            Height = RolledUpHeight;
    }

    public void SetQuickHidden(bool hidden, bool animate)
    {
        if (!hidden && !IsVisible)
            Show();

        if (!animate)
        {
            OuterFrame.Opacity = hidden ? 0.0 : 1.0;
            IsHitTestVisible = !hidden;
            if (hidden) Hide();
            return;
        }

        IsHitTestVisible = !hidden;
        var anim = new DoubleAnimation(hidden ? 0.0 : 1.0, TimeSpan.FromMilliseconds(180))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        };
        anim.Completed += (_, _) =>
        {
            if (hidden) Hide();
            else DesktopWindowPinningService.SendToBottom(this);
        };
        OuterFrame.BeginAnimation(OpacityProperty, anim);
    }

    public void RefreshAppearance()
    {
        _palette = BuildPalette();
        var isDark = _coordinator.IsDarkTheme;
        DwmBackdropService.ApplyBackdrop(this, _activeBackdrop, isDark, metroSmallCorners: false);
        PaletteResources.Apply(this, _palette);

        TitleText.Text = Gridfinity.Title.ToUpperInvariant();
        TitleText.Effect = _palette.UseTextShadow ? CreateContrastShadow(isDark) : null;
        LockIndicator.Visibility = IsEffectivelyLocked ? Visibility.Visible : Visibility.Collapsed;

        UpdateBorderGlow();
        UpdateResizeEdgeVisuals();
        RenderTabsAndItems();
    }

    private GridfinityPalette BuildPalette()
    {
        var resolved = AppearanceResolver.Resolve(_coordinator.Config, Gridfinity);
        _activeBackdrop = resolved.Backdrop;
        var accent = _coordinator.EffectiveAccentColor;
        var context = new ThemeContext(
            _coordinator.IsDarkTheme,
            DwmBackdropService.SupportsSystemBackdrop,
            new Rgba(accent.R, accent.G, accent.B));
        return PaletteBuilder.Build(resolved, context);
    }

    private void OnSystemParametersChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SystemParameters.HighContrast))
            Dispatcher.BeginInvoke(RefreshAppearance);
    }

    private void UpdateResizeEdgeVisuals()
    {
        var lockedOrRolled = IsEffectivelyLocked || Gridfinity.IsRolledUp;
        var edge = Gridfinity.ActiveResizeEdge;

        LeftResizeThumb.Visibility = !lockedOrRolled && edge is ResizeEdge.Left or ResizeEdge.All ? Visibility.Visible : Visibility.Collapsed;
        RightResizeThumb.Visibility = !lockedOrRolled && edge is ResizeEdge.Right or ResizeEdge.All ? Visibility.Visible : Visibility.Collapsed;
        TopResizeThumb.Visibility = !lockedOrRolled && edge is ResizeEdge.Top or ResizeEdge.All ? Visibility.Visible : Visibility.Collapsed;
        BottomResizeThumb.Visibility = !lockedOrRolled && edge is ResizeEdge.Bottom or ResizeEdge.All ? Visibility.Visible : Visibility.Collapsed;
    }

    private static DropShadowEffect CreateContrastShadow(bool isDark) => new()
    {
        Color = isDark ? Colors.Black : Colors.White,
        BlurRadius = 6,
        ShadowDepth = 1,
        Opacity = 0.95
    };

    private void UpdateBorderGlow()
    {
        OuterFrame.SetResourceReference(
            Border.BorderBrushProperty,
            _isHovered ? PaletteResources.BorderHover : PaletteResources.BorderIdle);
    }

    private void RenderTabsAndItems()
    {
        if (Gridfinity.Tabs.Count == 0)
            Gridfinity.Tabs.Add(new GridfinityTab { Title = "General" });

        var activeTab = Gridfinity.Tabs.FirstOrDefault(t => t.Id == Gridfinity.ActiveTabId) ?? Gridfinity.Tabs[0];
        Gridfinity.ActiveTabId = activeTab.Id;

        var isDark = _coordinator.IsDarkTheme;

        var tabButtons = new List<UIElement>();
        foreach (var tab in Gridfinity.Tabs)
        {
            var isSelected = tab.Id == activeTab.Id;
            var btn = new Button
            {
                Content = tab.Title,
                FontSize = 12,
                FontWeight = isSelected ? FontWeights.SemiBold : FontWeights.Normal,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0, 0, 0, isSelected ? 2 : 0),
                BorderBrush = Brushes.Transparent,
                Padding = new Thickness(8, 3, 8, 5),
                Margin = new Thickness(0, 0, 2, 0),
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = string.IsNullOrWhiteSpace(tab.FolderPortalPath)
                    ? "Click to switch · Double-click or right-click to rename"
                    : $"Folder Portal: {tab.FolderPortalPath}\nDouble-click or right-click to rename"
            };
            btn.SetResourceReference(ForegroundProperty, isSelected ? PaletteResources.Foreground : PaletteResources.ForegroundMuted);
            if (isSelected)
                btn.SetResourceReference(BorderBrushProperty, PaletteResources.Accent);

            if (_palette.UseTextShadow)
                btn.Effect = CreateContrastShadow(isDark);

            btn.Click += (_, _) =>
            {
                Gridfinity.ActiveTabId = tab.Id;
                _coordinator.SaveConfig();
                RenderTabsAndItems();
            };

            btn.MouseDoubleClick += (_, e) =>
            {
                e.Handled = true;
                RenameTab(tab);
            };

            btn.MouseRightButtonUp += (_, e) =>
            {
                e.Handled = true;
                ShowTabContextMenu(tab);
            };

            tabButtons.Add(btn);
        }

        TabsControl.ItemsSource = tabButtons;
        RenderItemsForTab(activeTab, isDark);
    }

    private void RenderItemsForTab(GridfinityTab tab, bool isDark)
    {
        var iconMode = AppearanceResolver.Resolve(_coordinator.Config, Gridfinity).IconSize;

        var items = GetEffectiveItemsCached(tab);
        EmptyHintText.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        var viewportWidth = BodyScroll.ViewportWidth > 20
            ? BodyScroll.ViewportWidth
            : Math.Max(140, (ActualWidth > 0 ? ActualWidth : Width) - 34);

        var cols = ScreenCoordinateService.CalculateGridColumns(viewportWidth, iconMode);
        var tileWidth = iconMode == IconSizeMode.CompactList
            ? Math.Max(120, viewportWidth - 4)
            : Math.Max(68, Math.Floor((viewportWidth - 2) / cols) - 4);

        ItemsWrapPanel.Children.Clear();
        foreach (var item in items)
        {
            var card = BuildItemCard(item, iconMode, tileWidth, isDark, _palette.UseTextShadow, tab.FolderPortalPath is null);
            ItemsWrapPanel.Children.Add(card);
        }
    }

    private List<GridfinityItem> GetEffectiveItemsCached(GridfinityTab tab)
    {
        if (string.IsNullOrWhiteSpace(tab.FolderPortalPath) || !Directory.Exists(tab.FolderPortalPath))
        {
            DisposePortalWatcher();
            _cachedPortalPath = null;
            _cachedPortalItems = [];
            return tab.Items;
        }

        EnsurePortalWatcher(tab.FolderPortalPath);
        if (string.Equals(_cachedPortalPath, tab.FolderPortalPath, StringComparison.OrdinalIgnoreCase))
            return _cachedPortalItems;

        var results = new List<GridfinityItem>();
        try
        {
            foreach (var dir in Directory.EnumerateDirectories(tab.FolderPortalPath).Take(120))
            {
                results.Add(new GridfinityItem
                {
                    Name = Path.GetFileName(dir),
                    TargetPath = dir,
                    IsFolder = true
                });
            }

            foreach (var file in Directory.EnumerateFiles(tab.FolderPortalPath).Take(200))
            {
                results.Add(new GridfinityItem
                {
                    Name = Path.GetFileName(file),
                    TargetPath = file,
                    IsFolder = false
                });
            }
        }
        catch
        {
        }

        _cachedPortalPath = tab.FolderPortalPath;
        _cachedPortalItems = results;
        return results;
    }

    private void EnsurePortalWatcher(string folderPath)
    {
        if (_portalWatcher is not null && string.Equals(_portalWatcher.Path, folderPath, StringComparison.OrdinalIgnoreCase))
            return;

        DisposePortalWatcher();
        try
        {
            _portalWatcher = new FileSystemWatcher(folderPath)
            {
                IncludeSubdirectories = false,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName,
                EnableRaisingEvents = true
            };

            FileSystemEventHandler onFsChange = (_, _) => Dispatcher.BeginInvoke(() =>
            {
                _portalDebounceTimer.Stop();
                _portalDebounceTimer.Start();
            });
            RenamedEventHandler onFsRename = (_, _) => Dispatcher.BeginInvoke(() =>
            {
                _portalDebounceTimer.Stop();
                _portalDebounceTimer.Start();
            });

            _portalWatcher.Created += onFsChange;
            _portalWatcher.Deleted += onFsChange;
            _portalWatcher.Renamed += onFsRename;
        }
        catch
        {
            DisposePortalWatcher();
        }
    }

    private void InvalidatePortalCache() => _cachedPortalPath = null;

    private void DisposePortalWatcher()
    {
        if (_portalWatcher is not null)
        {
            _portalWatcher.EnableRaisingEvents = false;
            _portalWatcher.Dispose();
            _portalWatcher = null;
        }
    }

    private Border BuildItemCard(
        GridfinityItem item,
        IconSizeMode mode,
        double tileWidth,
        bool isDark,
        bool isClearGlass,
        bool canRemove)
    {
        var iconSizePx = mode switch
        {
            IconSizeMode.Small => 24.0,
            IconSizeMode.Medium => 36.0,
            IconSizeMode.Large => 48.0,
            IconSizeMode.CompactList => 20.0,
            _ => 36.0
        };

        var iconSource = ShellIconService.GetIcon(item.TargetPath, item.IsFolder, jumbo: mode is IconSizeMode.Medium or IconSizeMode.Large);
        FrameworkElement iconVisual;

        if (iconSource is not null)
        {
            var image = new Image
            {
                Source = iconSource,
                Width = iconSizePx,
                Height = iconSizePx,
                Stretch = Stretch.Uniform
            };
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
            iconVisual = image;
        }
        else
        {
            var symbol = new SymbolIcon
            {
                Symbol = item.IsFolder ? SymbolRegular.Folder24 : SymbolRegular.Document24,
                FontSize = Math.Max(12, iconSizePx * 0.6),
                Foreground = Brushes.White,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            iconVisual = new Border
            {
                Width = iconSizePx,
                Height = iconSizePx,
                CornerRadius = new CornerRadius(4),
                Child = symbol
            };
            iconVisual.SetResourceReference(Border.BackgroundProperty, PaletteResources.Accent);
        }

        var labelText = new TextBlock
        {
            Text = item.Name,
            FontSize = 12,
            FontWeight = isClearGlass ? FontWeights.SemiBold : FontWeights.Normal,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        labelText.SetResourceReference(TextBlock.ForegroundProperty, PaletteResources.Foreground);

        if (isClearGlass)
            labelText.Effect = CreateContrastShadow(isDark);

        UIElement labelContainer = labelText;
        if (isClearGlass)
        {
            var pill = new Border
            {
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(5, 2, 5, 2),
                Child = labelText
            };
            pill.SetResourceReference(Border.BackgroundProperty, PaletteResources.LabelPill);
            labelContainer = pill;
        }

        FrameworkElement content;
        if (mode == IconSizeMode.CompactList)
        {
            var row = new DockPanel { LastChildFill = true };
            iconVisual.Margin = new Thickness(0, 0, 8, 0);
            DockPanel.SetDock(iconVisual, Dock.Left);
            row.Children.Add(iconVisual);
            labelText.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(labelContainer);
            content = row;
        }
        else
        {
            var stack = new StackPanel
            {
                Orientation = Orientation.Vertical,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center
            };
            iconVisual.HorizontalAlignment = System.Windows.HorizontalAlignment.Center;
            iconVisual.Margin = new Thickness(0, 0, 0, 4);
            labelText.TextAlignment = TextAlignment.Center;
            labelText.TextWrapping = TextWrapping.Wrap;
            labelText.MaxHeight = 34;
            stack.Children.Add(iconVisual);
            stack.Children.Add(labelContainer);
            content = stack;
        }

        var border = new Border
        {
            Width = tileWidth,
            CornerRadius = new CornerRadius(4),
            BorderThickness = new Thickness(1),
            BorderBrush = Brushes.Transparent,
            Background = Brushes.Transparent,
            Padding = mode == IconSizeMode.CompactList ? new Thickness(6, 4, 6, 4) : new Thickness(5),
            Margin = new Thickness(2),
            Cursor = System.Windows.Input.Cursors.Hand,
            ToolTip = $"{item.Name}\n{item.TargetPath}\n(Double-click to open)",
            Child = content
        };

        border.MouseEnter += (_, _) =>
        {
            border.SetResourceReference(Border.BackgroundProperty, PaletteResources.TileHover);
            border.SetResourceReference(Border.BorderBrushProperty, PaletteResources.TileHoverBorder);
        };
        border.MouseLeave += (_, _) =>
        {
            border.Background = Brushes.Transparent;
            border.BorderBrush = Brushes.Transparent;
        };

        border.MouseLeftButtonDown += (_, e) =>
        {
            var now = Environment.TickCount64;
            var isDouble = e.ClickCount >= 2 ||
                           (string.Equals(_lastClickedItemId, item.Id, StringComparison.Ordinal) && now - _lastClickTicks <= 600);

            _lastClickedItemId = item.Id;
            _lastClickTicks = now;

            if (isDouble)
            {
                _lastClickTicks = 0;
                e.Handled = true;
                ShellIconService.Launch(item.TargetPath, item.Arguments);
            }
        };

        border.MouseRightButtonUp += (_, e) =>
        {
            e.Handled = true;
            var resolved = ShellIconService.ResolveTargetPath(item.TargetPath);
            var screenPt = PointToScreen(e.GetPosition(this));
            var dpi = VisualTreeHelper.GetDpi(this);
            var dipPt = new System.Windows.Point(screenPt.X / dpi.DpiScaleX, screenPt.Y / dpi.DpiScaleY);

            var ctx = new ContextMenu();
            var openItem = new MenuItem { Header = "Open" };
            openItem.Click += (_, _) => ShellIconService.Launch(item.TargetPath, item.Arguments);
            ctx.Items.Add(openItem);

            if (!string.IsNullOrWhiteSpace(item.OriginalDesktopPath))
            {
                var restoreItem = new MenuItem { Header = "Restore to Desktop" };
                restoreItem.Click += (_, _) => RestoreItemToDesktop(item);
                ctx.Items.Add(restoreItem);
            }

            if (File.Exists(resolved) || Directory.Exists(resolved))
            {
                var explorerItem = new MenuItem { Header = "Windows Explorer Menu..." };
                explorerItem.Click += (_, _) => ShellContextMenuService.ShowExplorerContextMenu(this, resolved, dipPt);
                ctx.Items.Add(explorerItem);
            }

            if (canRemove)
            {
                ctx.Items.Add(new Separator());
                var removeItem = new MenuItem { Header = "Remove from Gridfinity" };
                removeItem.Click += (_, _) => RemoveItemWithConfirmation(item);
                ctx.Items.Add(removeItem);
            }

            ctx.IsOpen = true;
        };

        return border;
    }

    private void RemoveItemWithConfirmation(GridfinityItem item)
    {
        if (!string.IsNullOrWhiteSpace(item.OriginalDesktopPath))
        {
            var action = GridfinityCoordinator.PromptMovedItemsDeletion(
                this,
                "Remove Moved Item",
                $"'{item.Name}' was moved off your Desktop.\nRestore it to your Desktop before removing it from Gridfinity?");
            if (action is null)
                return;

            if (action == true)
                DesktopItemTransferService.TryRestoreToDesktop(item);
        }

        var tab = Gridfinity.Tabs.FirstOrDefault(t => t.Id == Gridfinity.ActiveTabId);
        tab?.Items.RemoveAll(i => i.Id == item.Id);
        _coordinator.SaveConfig();
        RenderTabsAndItems();
    }

    private void OnBodyPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (BodyScroll.ScrollableHeight > 0)
        {
            BodyScroll.ScrollToVerticalOffset(BodyScroll.VerticalOffset - (e.Delta / 3.0));
            e.Handled = true;
        }
    }

    private void OnLeftResizeDelta(object sender, DragDeltaEventArgs e)
    {
        var nextWidth = Math.Max(ScreenCoordinateService.DefaultMinGridfinityWidth, Width - e.HorizontalChange);
        var actualDelta = Width - nextWidth;
        Left += actualDelta;
        Width = nextWidth;
    }

    private void OnRightResizeDelta(object sender, DragDeltaEventArgs e)
    {
        Width = Math.Max(ScreenCoordinateService.DefaultMinGridfinityWidth, Width + e.HorizontalChange);
    }

    private void OnTopResizeDelta(object sender, DragDeltaEventArgs e)
    {
        var nextHeight = Math.Max(ScreenCoordinateService.DefaultMinGridfinityHeight, Height - e.VerticalChange);
        var actualDelta = Height - nextHeight;
        Top += actualDelta;
        Height = nextHeight;
        _expandedHeight = Height;
    }

    private void OnBottomResizeDelta(object sender, DragDeltaEventArgs e)
    {
        Height = Math.Max(ScreenCoordinateService.DefaultMinGridfinityHeight, Height + e.VerticalChange);
        _expandedHeight = Height;
    }

    private void OnResizeCompleted(object sender, DragCompletedEventArgs e)
    {
        _coordinator.SaveGridfinityBoundsAndSnap(this);
        DesktopWindowPinningService.SendToBottom(this);
    }

    private void OnHeaderMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            ToggleRollUp();
            return;
        }

        if (IsEffectivelyLocked || e.LeftButton != MouseButtonState.Pressed)
            return;

        if (!Gridfinity.IsRolledUp)
            _expandedHeight = ActualHeight;

        DragMove();
        _coordinator.SaveGridfinityBoundsAndSnap(this);
        DesktopWindowPinningService.SendToBottom(this);
    }

    private void OnRollUpClick(object sender, RoutedEventArgs e) => ToggleRollUp();

    private void ToggleRollUp()
    {
        if (!Gridfinity.IsRolledUp && ActualHeight > RolledUpHeight + 20)
            _expandedHeight = ActualHeight;

        Gridfinity.IsRolledUp = !Gridfinity.IsRolledUp;
        ApplyRollUpState(animate: true);
        UpdateResizeEdgeVisuals();
        _coordinator.SaveConfig();
    }

    private void ApplyRollUpState(bool animate)
    {
        RollUpIcon.Symbol = Gridfinity.IsRolledUp ? SymbolRegular.ChevronRight24 : SymbolRegular.ChevronDown24;
        var targetHeight = Gridfinity.IsRolledUp ? RolledUpHeight : Math.Max(140.0, _expandedHeight);

        BodyScroll.Visibility = Gridfinity.IsRolledUp ? Visibility.Collapsed : Visibility.Visible;

        if (!animate)
        {
            Height = targetHeight;
            return;
        }

        var anim = new DoubleAnimation(targetHeight, TimeSpan.FromMilliseconds(160))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        };
        BeginAnimation(HeightProperty, anim);
    }

    private void OnWindowSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (!IsLoaded)
            return;

        if (!Gridfinity.IsRolledUp && e.HeightChanged && ActualHeight > RolledUpHeight + 20)
            _expandedHeight = ActualHeight;

        if (e.WidthChanged)
            RenderTabsAndItems();
    }

    private void OnFrameMouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
    {
        _isHovered = true;
        UpdateBorderGlow();
    }

    private void OnFrameMouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
    {
        _isHovered = false;
        UpdateBorderGlow();
    }

    private void OnDragOver(object sender, DragEventArgs e)
    {
        if (!ShellDropService.CanAcceptDrop(e.Data))
        {
            e.Effects = DragDropEffects.None;
            e.Handled = true;
            return;
        }

        _isHovered = true;
        UpdateBorderGlow();

        // Never report DragDropEffects.Move back to Explorer so external drag sources don't delete source files
        if ((e.AllowedEffects & DragDropEffects.Copy) != 0)
            e.Effects = DragDropEffects.Copy;
        else if ((e.AllowedEffects & DragDropEffects.Link) != 0)
            e.Effects = DragDropEffects.Link;
        else
            e.Effects = DragDropEffects.None;

        e.Handled = true;
    }

    private void OnDragLeave(object sender, DragEventArgs e)
    {
        _isHovered = false;
        UpdateBorderGlow();
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        _isHovered = false;
        UpdateBorderGlow();

        var entries = ShellDropService.ExtractDroppedEntries(e.Data);
        e.Handled = true;

        if (entries.Count == 0)
            return;

        Dispatcher.BeginInvoke(() => ProcessDroppedEntries(entries));
    }

    private void ProcessDroppedEntries(IReadOnlyList<DroppedShellEntry> entries)
    {
        var activeTab = Gridfinity.Tabs.FirstOrDefault(t => t.Id == Gridfinity.ActiveTabId) ?? Gridfinity.Tabs[0];

        // §4.2: Never wipe FolderPortalPath when dropping onto a linked-folder tab; transfer into the folder instead
        if (!string.IsNullOrWhiteSpace(activeTab.FolderPortalPath) && Directory.Exists(activeTab.FolderPortalPath))
        {
            var moveToPortal = false;
            var desktopCount = entries.Count(x => x.IsFromDesktop);
            if (desktopCount > 0)
            {
                var choice = PromptMoveOrCopyDesktopItems(desktopCount);
                if (choice is null)
                    return;
                moveToPortal = choice.Value;
            }

            foreach (var entry in entries)
            {
                var dest = DesktopItemTransferService.GetUniqueDestinationPath(
                    activeTab.FolderPortalPath,
                    Path.GetFileName(entry.Path.TrimEnd(Path.DirectorySeparatorChar)));

                if (moveToPortal)
                {
                    DesktopItemTransferService.TryMoveEntry(entry.Path, dest, entry.IsFolder);
                }
                else if (!entry.IsFolder && File.Exists(entry.Path))
                {
                    try { File.Copy(entry.Path, dest, overwrite: false); } catch { }
                }
            }

            InvalidatePortalCache();
            RenderTabsAndItems();
            return;
        }

        var hasDesktopItems = entries.Any(x => x.IsFromDesktop);
        var moveFromDesktop = false;

        if (hasDesktopItems)
        {
            var choice = PromptMoveOrCopyDesktopItems(entries.Count(x => x.IsFromDesktop));
            if (choice is null)
                return;
            moveFromDesktop = choice.Value;
        }

        var storageDir = DesktopItemTransferService.GetItemsStorageDirectory(Gridfinity.Id);

        foreach (var entry in entries)
        {
            var imported = DesktopItemTransferService.ImportEntry(
                entry.Path,
                entry.IsFolder,
                entry.IsFromDesktop,
                moveFromDesktop,
                storageDir);

            if (imported is null)
                continue;

            if (activeTab.Items.Any(i => string.Equals(i.TargetPath, imported.TargetPath, StringComparison.OrdinalIgnoreCase)))
                continue;

            activeTab.Items.Add(imported);
        }

        _coordinator.SaveConfig();
        RenderTabsAndItems();
    }

    private void RestoreItemToDesktop(GridfinityItem item)
    {
        if (DesktopItemTransferService.TryRestoreToDesktop(item))
        {
            var tab = Gridfinity.Tabs.FirstOrDefault(t => t.Id == Gridfinity.ActiveTabId);
            tab?.Items.RemoveAll(i => i.Id == item.Id);
            _coordinator.SaveConfig();
            RenderTabsAndItems();
        }
    }

    private bool? PromptMoveOrCopyDesktopItems(int count)
    {
        bool? result = null;
        var dialog = new Window
        {
            Title = "Desktop Shortcut Drop",
            Width = 420,
            Height = 190,
            Owner = this,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.NoResize
        };

        var root = new StackPanel { Margin = new Thickness(16) };
        root.Children.Add(new TextBlock
        {
            Text = count == 1
                ? "Do you want to move this desktop item into Gridfinity, or keep a copy on the desktop?"
                : $"Do you want to move these {count} desktop items into Gridfinity, or keep copies on the desktop?",
            TextWrapping = TextWrapping.Wrap,
            FontSize = 13,
            Margin = new Thickness(0, 0, 0, 16)
        });

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = System.Windows.HorizontalAlignment.Right
        };

        var moveBtn = new Button { Content = "Move to Gridfinity", Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(0, 0, 8, 0), IsDefault = true };
        moveBtn.Click += (_, _) => { result = true; dialog.Close(); };

        var copyBtn = new Button { Content = "Copy (Keep on Desktop)", Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(0, 0, 8, 0) };
        copyBtn.Click += (_, _) => { result = false; dialog.Close(); };

        var cancelBtn = new Button { Content = "Cancel", Padding = new Thickness(12, 6, 12, 6), IsCancel = true };
        cancelBtn.Click += (_, _) => { result = null; dialog.Close(); };

        buttons.Children.Add(moveBtn);
        buttons.Children.Add(copyBtn);
        buttons.Children.Add(cancelBtn);
        root.Children.Add(buttons);

        dialog.Content = root;
        dialog.ShowDialog();
        return result;
    }

    private void OnAddTabClick(object sender, RoutedEventArgs e)
    {
        var newTab = new GridfinityTab { Title = $"Tab {Gridfinity.Tabs.Count + 1}" };
        Gridfinity.Tabs.Add(newTab);
        Gridfinity.ActiveTabId = newTab.Id;
        _coordinator.SaveConfig();
        RenderTabsAndItems();
    }

    private void RenameTab(GridfinityTab tab)
    {
        var input = PromptForText("Rename Tab", "Tab name:", tab.Title);
        if (!string.IsNullOrWhiteSpace(input))
        {
            tab.Title = input.Trim();
            _coordinator.SaveConfig();
            RenderTabsAndItems();
        }
    }

    private void ShowTabContextMenu(GridfinityTab tab)
    {
        var menu = new ContextMenu();

        var renameTab = new MenuItem { Header = "Rename Tab..." };
        renameTab.Click += (_, _) => RenameTab(tab);

        var linkFolder = new MenuItem { Header = "Link Tab to Local Folder..." };
        linkFolder.Click += (_, _) =>
        {
            using var dialog = new System.Windows.Forms.FolderBrowserDialog
            {
                Description = $"Select folder for tab '{tab.Title}'"
            };
            if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            {
                tab.FolderPortalPath = dialog.SelectedPath;
                tab.Title = Path.GetFileName(dialog.SelectedPath.TrimEnd(Path.DirectorySeparatorChar));
                InvalidatePortalCache();
                _coordinator.SaveConfig();
                RenderTabsAndItems();
            }
        };

        var clearPortal = new MenuItem
        {
            Header = "Unlink Folder Portal",
            IsEnabled = !string.IsNullOrWhiteSpace(tab.FolderPortalPath)
        };
        clearPortal.Click += (_, _) =>
        {
            tab.FolderPortalPath = null;
            InvalidatePortalCache();
            _coordinator.SaveConfig();
            RenderTabsAndItems();
        };

        var removeTab = new MenuItem
        {
            Header = "Remove Tab",
            IsEnabled = Gridfinity.Tabs.Count > 1
        };
        removeTab.Click += (_, _) =>
        {
            var movedItems = DesktopItemTransferService.GetMovedDesktopItems(tab);
            if (movedItems.Count > 0)
            {
                var action = GridfinityCoordinator.PromptMovedItemsDeletion(
                    this,
                    "Remove Tab",
                    $"Tab '{tab.Title}' has {movedItems.Count} item(s) moved off your Desktop.\nRestore them back to your Desktop before removing this tab?");
                if (action is null)
                    return;

                if (action == true)
                {
                    foreach (var item in movedItems)
                        DesktopItemTransferService.TryRestoreToDesktop(item);
                }
            }

            Gridfinity.Tabs.Remove(tab);
            Gridfinity.ActiveTabId = Gridfinity.Tabs[0].Id;
            InvalidatePortalCache();
            _coordinator.SaveConfig();
            RenderTabsAndItems();
        };

        menu.Items.Add(renameTab);
        menu.Items.Add(linkFolder);
        menu.Items.Add(clearPortal);
        menu.Items.Add(new Separator());
        menu.Items.Add(removeTab);
        menu.IsOpen = true;
    }

    private void OnMenuButtonClick(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu();

        var renameItem = new MenuItem { Header = "Rename Gridfinity..." };
        renameItem.Click += (_, _) =>
        {
            var input = PromptForText("Rename Gridfinity", "Gridfinity title:", Gridfinity.Title);
            if (!string.IsNullOrWhiteSpace(input))
            {
                Gridfinity.Title = input.Trim();
                _coordinator.SaveConfig();
                RefreshAppearance();
            }
        };

        var resizeMenu = new MenuItem { Header = "Active Resize Edge" };
        foreach (var edge in Enum.GetValues<ResizeEdge>())
        {
            var edgeItem = new MenuItem
            {
                Header = edge == ResizeEdge.All ? "All Edges" : $"{edge} Edge (Thick Grip)",
                IsCheckable = true,
                IsChecked = Gridfinity.ActiveResizeEdge == edge
            };
            edgeItem.Click += (_, _) =>
            {
                Gridfinity.ActiveResizeEdge = edge;
                _coordinator.SaveConfig();
                RefreshAppearance();
            };
            resizeMenu.Items.Add(edgeItem);
        }

        var lockItem = new MenuItem
        {
            Header = "Lock This Gridfinity",
            IsCheckable = true,
            IsChecked = Gridfinity.IsLocked
        };
        lockItem.Click += (_, _) =>
        {
            Gridfinity.IsLocked = lockItem.IsChecked;
            _coordinator.SaveConfig();
            RefreshAppearance();
        };

        var settingsItem = new MenuItem { Header = "Customize Appearance & Settings..." };
        settingsItem.Click += (_, _) => _coordinator.ShowSettings();

        var newItem = new MenuItem { Header = "Create Another Gridfinity" };
        newItem.Click += (_, _) => _coordinator.CreateNewGridfinity();

        var deleteItem = new MenuItem { Header = "Delete This Gridfinity" };
        deleteItem.Click += (_, _) => _coordinator.DeleteGridfinityWithConfirmation(Gridfinity, this);

        menu.Items.Add(renameItem);
        menu.Items.Add(resizeMenu);
        menu.Items.Add(lockItem);
        menu.Items.Add(settingsItem);
        menu.Items.Add(newItem);
        menu.Items.Add(new Separator());
        menu.Items.Add(deleteItem);
        menu.IsOpen = true;
    }

    private string? PromptForText(string title, string label, string initialValue)
    {
        var dialog = new Window
        {
            Title = title,
            Width = 340,
            Height = 155,
            Owner = this,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.NoResize
        };

        var stack = new StackPanel { Margin = new Thickness(14) };
        stack.Children.Add(new TextBlock { Text = label, Margin = new Thickness(0, 0, 0, 6) });
        var box = new System.Windows.Controls.TextBox { Text = initialValue, Margin = new Thickness(0, 0, 0, 12) };
        stack.Children.Add(box);

        var okBtn = new Button { Content = "OK", Width = 80, IsDefault = true, HorizontalAlignment = System.Windows.HorizontalAlignment.Right };
        okBtn.Click += (_, _) => dialog.DialogResult = true;
        stack.Children.Add(okBtn);

        dialog.Loaded += (_, _) =>
        {
            box.Focus();
            box.SelectAll();
        };

        dialog.Content = stack;
        return dialog.ShowDialog() == true ? box.Text : null;
    }
}
