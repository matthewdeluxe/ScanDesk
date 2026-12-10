using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using NAPS2.Images;
using NAPS2.Images.Transforms;
using NAPS2.Images.Wpf;
using NAPS2.ImportExport;
using NAPS2.Ocr;
using NAPS2.Pdf;
using NAPS2.Scan;
using NAPS2.Util;

namespace ScanDesk;

public partial class MainWindow : Window
{
    private readonly ScanningContext _ctx;
    private readonly ScanController _controller;
    private readonly FileStorageManager _pageFiles;
    private readonly string _pageFolder;
    private readonly ObservableCollection<PageItem> _pages = new();
    private readonly AppSettings _settings = AppSettings.Load();
    private CancellationTokenSource? _scanCts;
    private bool _busy;
    private bool _applying;
    private bool _loadingDevices;
    private bool _syncingDriver;
    private int _deviceGeneration;
    private string? _lastPdf;
    private readonly DispatcherTimer _bannerTimer = new() { Interval = TimeSpan.FromSeconds(12) };
    private int _previewIndex = -1;
    private int _previewVersion;
    private Point _dragStart;
    private PageItem? _dragItem;
    private bool _pageDragActive;

    public MainWindow()
    {
        InitializeComponent();

        _ctx = new ScanningContext(new WpfImageContext());
        // Full page images live in this folder. The list keeps thumbnails.
        // Leftover folders are from a crash; this is the only running copy.
        var pageRoot = Path.Combine(Path.GetTempPath(), "ScanDesk");
        Directory.CreateDirectory(pageRoot);
        foreach (var old in Directory.EnumerateDirectories(pageRoot, "pages-*"))
        {
            try { Directory.Delete(old, recursive: true); } catch { /* a file may still be open */ }
        }
        _pageFolder = Path.Combine(pageRoot, "pages-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_pageFolder);
        _pageFiles = new FileStorageManager(_pageFolder);
        _ctx.FileStorageManager = _pageFiles;
        try
        {
            // Lets 32-bit TWAIN drivers (like Canon ScanGear) work from this 64-bit app.
            _ctx.SetUpWin32Worker();
        }
        catch { /* TWAIN just won't be listed */ }

        var tessdata = Path.Combine(AppContext.BaseDirectory, "tessdata");
        _ctx.OcrEngine = TesseractOcrEngine.Bundled(tessdata);

        _controller = new ScanController(_ctx);
        _controller.PageEnd += (_, _) => Dispatcher.Invoke(() =>
            SetStatus($"Scanning… {_pages.Count} page(s) so far", busy: true));

        PageList.ItemsSource = _pages;
        _pages.CollectionChanged += (_, _) => RefreshPageUi();
        ApplySettingsToUi();
        RefreshPageUi();

        // Any tile click updates the SCAN summary and which preset is lit.
        SettingsPanel.AddHandler(ToggleButton.CheckedEvent, new RoutedEventHandler((_, _) => OnSettingsChanged()));
        SettingsPanel.AddHandler(ToggleButton.UncheckedEvent, new RoutedEventHandler((_, _) => OnSettingsChanged()));
        PresetGrid.AddHandler(ToggleButton.CheckedEvent, new RoutedEventHandler(PresetTile_Toggled));
        PresetGrid.AddHandler(ToggleButton.UncheckedEvent, new RoutedEventHandler(PresetTile_Toggled));
        _bannerTimer.Tick += (_, _) => HideSavedBanner();
        PresetCard.SizeChanged += (_, _) => UpdateBodyHeight();
        SettingsStack.SizeChanged += (_, _) => UpdateBodyHeight();
        SettingsPanel.PreviewMouseWheel += PassWheelToBody;
        PageList.PreviewMouseWheel += PassWheelToBody;
        ActionGrid.SizeChanged += (_, _) => UpdateBodyHeight();
        FolderBox.LostFocus += (_, _) => OnSettingsChanged();
        AutoSave.Checked += (_, _) => OnSettingsChanged();
        AutoSave.Unchecked += (_, _) => OnSettingsChanged();
        OpenAfter.Checked += (_, _) => OnSettingsChanged();
        OpenAfter.Unchecked += (_, _) => OnSettingsChanged();
        OnSettingsChanged();
    }

    // ---------------------------------------------------------------- big-screen scaling

    /// <summary>How much the whole interface is enlarged to suit the screen.</summary>
    public double UiScale { get; private set; } = 1.0;

    private void Window_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        // Designed for about 1560 × 1180 (everything visible without scrolling);
        // grow (never shrink) to fill larger screens, up to 135%.
        double s = Math.Min(ActualWidth / 1560.0, ActualHeight / 1180.0);
        s = Math.Clamp(s, 1.0, 1.35);
        if (Math.Abs(s - UiScale) >= 0.01)
        {
            UiScale = s;
            RootScale.ScaleX = RootScale.ScaleY = s;
        }

        // Presets: one row of six on wide windows, two rows of three on narrower ones.
        double contentWidth = ActualWidth / UiScale;
        bool oneRow = contentWidth >= 1300;
        PresetGrid.Rows = oneRow ? 1 : 0;
        PresetGrid.Columns = oneRow ? 0 : 3;
    }

    /// <summary>
    /// Keeps the work area from being squeezed: if the window is too short to fit everything,
    /// the body keeps a minimum height and scrolls instead of crushing the pages area.
    /// </summary>
    private void BodyScroller_SizeChanged(object sender, SizeChangedEventArgs e) => UpdateBodyHeight();

    private void UpdateBodyHeight()
    {
        double presets = PresetCard.ActualHeight + PresetCard.Margin.Bottom;
        double work = ActionGrid.ActualHeight + ActionGrid.Margin.Top + ActionGrid.Margin.Bottom
                      + SaveCardMinimum() + 330;           // pages area never smaller than this
        double settings = SettingsStack.ActualHeight + 10;
        double needed = presets + Math.Max(work, settings);
        double margins = Body.Margin.Top + Body.Margin.Bottom;   // Height excludes the margins

        // If everything fits, fill the window exactly (no scrollbar). If not, make the body tall
        // enough that the settings column shows in full and the whole area scrolls with one scrollbar.
        double target = Math.Max(BodyScroller.ActualHeight - margins, needed);
        if (Math.Abs(Body.Height - target) > 1 || double.IsNaN(Body.Height)) Body.Height = target;
    }

    /// <summary>
    /// Inner scrolling areas swallow the mouse wheel even when they have nothing to scroll.
    /// In that case, scroll the whole window instead.
    /// </summary>
    private void PassWheelToBody(object sender, MouseWheelEventArgs e)
    {
        var inner = sender as ScrollViewer ?? FindChild<ScrollViewer>((DependencyObject)sender);
        bool innerCanScroll = inner != null &&
            (e.Delta < 0 ? inner.VerticalOffset < inner.ScrollableHeight : inner.VerticalOffset > 0);
        if (innerCanScroll || BodyScroller.ScrollableHeight <= 0) return;
        BodyScroller.ScrollToVerticalOffset(BodyScroller.VerticalOffset - e.Delta);
        e.Handled = true;
    }

    private static T? FindChild<T>(DependencyObject parent) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T t) return t;
            if (FindChild<T>(child) is T found) return found;
        }
        return null;
    }

    // Height of the Save-to card; it gets taller when its toggles move to their own line.
    private double SaveCardMinimum() => Grid.GetRow(SaveToggles) == 1 ? 300 : 210;

    private void ArrangeActionButtons(bool stacked)
    {
        // Stacked: SCAN across the top, Save PDF and Clear side by side underneath.
        ActionCol0.Width = new GridLength(stacked ? 1 : 1.6, GridUnitType.Star);
        ActionCol1.Width = new GridLength(stacked ? 1 : 1.2, GridUnitType.Star);
        ActionCol2.Width = stacked ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
        foreach (var b in new[] { ScanBtn, StopBtn })
        {
            Grid.SetRow(b, 0); Grid.SetColumn(b, 0); Grid.SetColumnSpan(b, stacked ? 2 : 1);
        }
        Grid.SetRow(SaveBtn, stacked ? 1 : 0); Grid.SetColumn(SaveBtn, stacked ? 0 : 1);
        Grid.SetRow(ClearBtn, stacked ? 1 : 0); Grid.SetColumn(ClearBtn, stacked ? 1 : 2);
        SaveBtn.MinHeight = ClearBtn.MinHeight = stacked ? 80 : 104;
    }

    /// <summary>Moves controls onto their own lines when the work area gets narrow.</summary>
    private void WorkArea_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        double w = e.NewSize.Width;

        ArrangeActionButtons(stacked: w < 760);

        // Auto-save / Open after: beside the file name when there's room, otherwise underneath it.
        bool togglesBelow = w < 900;
        Grid.SetRow(SaveToggles, togglesBelow ? 1 : 0);
        Grid.SetColumn(SaveToggles, togglesBelow ? 1 : 3);
        Grid.SetColumnSpan(SaveToggles, togglesBelow ? 3 : 1);
        SaveToggles.HorizontalAlignment = togglesBelow ? HorizontalAlignment.Left : HorizontalAlignment.Stretch;

        // "Saved!" banner buttons: beside the message, or underneath it.
        bool bannerStacked = w < 1050;
        Grid.SetRow(SavedButtons, bannerStacked ? 1 : 0);
        Grid.SetColumn(SavedButtons, bannerStacked ? 0 : 2);
        Grid.SetColumnSpan(SavedButtons, bannerStacked ? 3 : 1);
        SavedButtons.HorizontalAlignment = bannerStacked ? HorizontalAlignment.Left : HorizontalAlignment.Stretch;
        SavedButtons.Margin = new Thickness(0, bannerStacked ? 16 : 0, 0, 0);

        Dispatcher.BeginInvoke(UpdateBodyHeight, DispatcherPriority.Loaded);
    }

    // ---------------------------------------------------------------- presets & summary

    private static readonly Dictionary<string, ScanProfile> BuiltInPresets = new()
    {
        ["Letters"]   = new(TwoSided: true,  ColorMode: "BW",    Dpi: 300, Paper: "Letter", SkipBlank: true,  Deskew: true,  Ocr: true),
        ["ColorDocs"] = new(TwoSided: true,  ColorMode: "Color", Dpi: 300, Paper: "Letter", SkipBlank: true,  Deskew: true,  Ocr: true),
        ["Receipts"]  = new(TwoSided: false, ColorMode: "Gray",  Dpi: 300, Paper: "Letter", SkipBlank: true,  Deskew: true,  Ocr: true),
        ["Legal"]     = new(TwoSided: true,  ColorMode: "BW",    Dpi: 300, Paper: "Legal",  SkipBlank: true,  Deskew: true,  Ocr: true),
        ["Photos"]    = new(TwoSided: false, ColorMode: "Color", Dpi: 600, Paper: "Letter", SkipBlank: false, Deskew: false, Ocr: false),
    };

    private ScanProfile? PresetFor(string key) =>
        key == "Mine" ? _settings.MyPreset : BuiltInPresets.GetValueOrDefault(key);

    private IEnumerable<ToggleButton> PresetTiles => PresetGrid.Children.OfType<ToggleButton>();

    private bool _syncingPresets;

    /// <summary>Runs when a preset tile is toggled by mouse, keyboard or accessibility tools.</summary>
    private void PresetTile_Toggled(object sender, RoutedEventArgs e)
    {
        if (_syncingPresets || e.OriginalSource is not ToggleButton tile || tile.Tag is not string key) return;
        ApplyPreset(tile, key);
    }

    private void ApplyPreset(ToggleButton tile, string key)
    {
        var p = PresetFor(key);
        if (p == null)
        {
            SetStatus("No preset saved yet — pick your settings, then press \"Save mine\".");
            OnSettingsChanged();
            return;
        }
        ApplyProfile(p);
        OnSettingsChanged();
        SetStatus($"Preset \"{tile.Content}\" selected: {p.Summary}");
    }

    private void SavePreset_Click(object sender, RoutedEventArgs e)
    {
        ReadSettingsFromUi();
        _settings.MyPreset = _settings.CurrentProfile;
        _settings.Save();
        OnSettingsChanged();
        SetStatus($"Saved as My Preset: {_settings.MyPreset.Summary}", success: true);
    }

    private void ApplyProfile(ScanProfile p)
    {
        _applying = true;
        try
        {
            (p.Flatbed ? FlatbedSource : FeederSource).IsChecked = true;
            (p.TwoSided ? TwoSided : OneSided).IsChecked = true;
            (p.ColorMode switch { "Gray" => GrayMode, "BW" => BwMode, _ => ColorMode }).IsChecked = true;
            (p.Dpi switch { 200 => Dpi200, 600 => Dpi600, _ => Dpi300 }).IsChecked = true;
            (p.Paper == "Legal" ? Legal : Letter).IsChecked = true;
            SkipBlank.IsChecked = p.SkipBlank;
            (p.BlankSensitivity switch { "Gentle" => BlankGentle, "Strict" => BlankStrict, _ => BlankNormal }).IsChecked = true;
            Deskew.IsChecked = p.Deskew;
            Ocr.IsChecked = p.Ocr;
        }
        finally { _applying = false; }
    }

    private void OnSettingsChanged()
    {
        if (PresetGrid == null) return; // still loading
        ReadSettingsFromUi();
        bool flatbed = _settings.Source == "Flatbed";
        SidesCard.Visibility = flatbed ? Visibility.Collapsed : Visibility.Visible;
        BlankRow.Visibility = _settings.SkipBlank ? Visibility.Visible : Visibility.Collapsed;
        EmptyHint.Text = flatbed
            ? "Place one page face-down on the scanner glass"
            : "Put your pages face-up in the document feeder";
        ScanBtn.ToolTip = flatbed
            ? "Scans the page on the glass with the settings shown"
            : "Scans every page in the document feeder with the settings shown";
        var current = _settings.CurrentProfile;
        Ui.SetSubtitle(ScanBtn, current.Summary);
        if (!_applying) _settings.Save();

        _syncingPresets = true;
        try
        {
            foreach (var tile in PresetTiles)
            {
                var p = PresetFor((string)tile.Tag);
                Ui.SetSubtitle(tile, p?.Short ?? "Not set yet");
                tile.IsChecked = p != null && p == current;
            }
        }
        finally { _syncingPresets = false; }
    }

    // ---------------------------------------------------------------- startup / devices

    private async void Window_Loaded(object sender, RoutedEventArgs e) => await LoadDevicesAsync();

    private async Task LoadDevicesAsync()
    {
        int generation = ++_deviceGeneration;
        SetStatus("Looking for scanners…", busy: true);
        RefreshBtn.IsEnabled = false;
        var found = new List<ScanDevice>();

        foreach (var driver in new[] { Driver.Wia, Driver.Twain })
        {
            try
            {
                var list = await _controller.GetDeviceList(driver);
                if (generation != _deviceGeneration) return;
                // The TWAIN list can include WIA devices bridged through "wiatwain"; skip those.
                found.AddRange(list.Where(d => !(driver == Driver.Twain && d.Name.StartsWith("WIA-", StringComparison.OrdinalIgnoreCase))));
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"{driver} device list failed: {ex}");
            }
        }

        if (generation != _deviceGeneration) return;
        var choices = ScannerPairing.Pair(found);
        foreach (var choice in choices) choice.SelectKey(_settings.DeviceKey);

        _loadingDevices = true;
        DeviceBox.ItemsSource = choices;
        DeviceBox.SelectedItem =
            choices.FirstOrDefault(c => c.Matches(_settings.DeviceKey))
            ?? choices.FirstOrDefault(c => c.Primary.Driver == Driver.Wia)
            ?? choices.FirstOrDefault();
        _loadingDevices = false;
        UpdateDriverToggle();
        if (DeviceBox.SelectedItem is DeviceChoice selected)
        {
            _settings.DeviceKey = selected.Key;
            _settings.Save();
        }

        RefreshBtn.IsEnabled = true;
        if (choices.Count == 0)
            SetStatus("No scanner found. Check that the scanner is on and connected, then press Refresh.", error: true);
        else if (choices.Any(c => c.Alternate != null))
            SetStatus($"Ready — {choices.Count} scanner(s). Press TWAIN if WIA does not scan.");
        else
            SetStatus($"Ready — {choices.Count} scanner(s). Load the page and press SCAN.");
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e) => await LoadDevicesAsync();

    private void DeviceBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingDevices) return;
        if (DeviceBox.SelectedItem is not DeviceChoice c) return;
        _settings.DeviceKey = c.Key;
        UpdateDriverToggle();
        _settings.Save();
    }

    private void DriverToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (_syncingDriver || _loadingDevices) return;
        if (DeviceBox.SelectedItem is not DeviceChoice c || c.Alternate == null) return;
        c.UseAlternate = DriverToggle.IsChecked == true;
        _settings.DeviceKey = c.Key;
        DeviceBox.Items.Refresh();
        _settings.Save();
    }

    private void UpdateDriverToggle()
    {
        _syncingDriver = true;
        try
        {
            if (DeviceBox.SelectedItem is DeviceChoice c && c.Alternate != null)
            {
                DriverToggle.Visibility = Visibility.Visible;
                DriverToggle.IsChecked = c.UseAlternate;
            }
            else
            {
                DriverToggle.IsChecked = false;
                DriverToggle.Visibility = Visibility.Collapsed;
            }
        }
        finally { _syncingDriver = false; }
    }

    // ---------------------------------------------------------------- settings <-> UI

    private void ApplySettingsToUi()
    {
        _applying = true;
        try
        {
            (_settings.Source == "Flatbed" ? FlatbedSource : FeederSource).IsChecked = true;
            (_settings.TwoSided ? TwoSided : OneSided).IsChecked = true;
            (_settings.ColorMode switch { "Gray" => GrayMode, "BW" => BwMode, _ => ColorMode }).IsChecked = true;
            (_settings.Dpi switch { 200 => Dpi200, 600 => Dpi600, _ => Dpi300 }).IsChecked = true;
            (_settings.Paper == "Legal" ? Legal : Letter).IsChecked = true;
            SkipBlank.IsChecked = _settings.SkipBlank;
            (_settings.BlankSensitivity switch { "Gentle" => BlankGentle, "Strict" => BlankStrict, _ => BlankNormal }).IsChecked = true;
            Deskew.IsChecked = _settings.Deskew;
            Ocr.IsChecked = _settings.Ocr;
            AutoSave.IsChecked = _settings.AutoSave;
            OpenAfter.IsChecked = _settings.OpenAfterSave;
            FolderBox.Text = _settings.SaveFolder;
        }
        finally { _applying = false; }
    }

    private void ReadSettingsFromUi()
    {
        _settings.Source = FlatbedSource.IsChecked == true ? "Flatbed" : "Feeder";
        _settings.TwoSided = TwoSided.IsChecked == true;
        _settings.ColorMode = GrayMode.IsChecked == true ? "Gray" : BwMode.IsChecked == true ? "BW" : "Color";
        _settings.Dpi = Dpi200.IsChecked == true ? 200 : Dpi600.IsChecked == true ? 600 : 300;
        _settings.Paper = Legal.IsChecked == true ? "Legal" : "Letter";
        _settings.SkipBlank = SkipBlank.IsChecked == true;
        _settings.BlankSensitivity = BlankGentle.IsChecked == true ? "Gentle" : BlankStrict.IsChecked == true ? "Strict" : "Normal";
        _settings.Deskew = Deskew.IsChecked == true;
        _settings.Ocr = Ocr.IsChecked == true;
        _settings.AutoSave = AutoSave.IsChecked == true;
        _settings.OpenAfterSave = OpenAfter.IsChecked == true;
        _settings.SaveFolder = FolderBox.Text.Trim();
    }

    private void Window_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_busy || _pages.Count > 0)
        {
            string title = _busy ? "Still working…" : "Close without saving?";
            string message = _busy
                ? "A scan or save is still in progress. If you close now, unsaved pages will be lost."
                : $"You have {_pages.Count} scanned page(s) that haven't been saved as a PDF yet. If you close now, they'll be lost.";
            bool close = ConfirmDialog.Ask(this, title, message, "Close anyway", "Keep working", "", "StopGradient");
            if (!close) { e.Cancel = true; return; }
        }
        _scanCts?.Cancel();
        ReadSettingsFromUi();
        _settings.Save();
        ClearPages();
        try { _ctx.Dispose(); } catch { /* the scan context may already be closing */ }
        try { _pageFiles.Dispose(); } catch { /* the context disposes the same folder */ }
        try { Directory.Delete(_pageFolder, recursive: true); } catch { /* leftover files are removed the next time the app opens */ }
    }

    // ---------------------------------------------------------------- scanning

    private async void Scan_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        if (DeviceBox.SelectedItem is not DeviceChoice choice)
        {
            SetStatus("Pick a scanner at the top right first (or press Refresh).", error: true);
            return;
        }
        ReadSettingsFromUi();
        _settings.Save();

        var blank = BlankPageLevels.Thresholds(_settings.BlankSensitivity);
        bool flatbed = _settings.Source == "Flatbed";
        var options = new ScanOptions
        {
            Device = choice.Active,
            Driver = choice.Active.Driver,
            PaperSource = flatbed ? PaperSource.Flatbed : _settings.TwoSided ? PaperSource.Duplex : PaperSource.Feeder,
            Dpi = _settings.Dpi,
            BitDepth = _settings.ColorMode switch
            {
                "Gray" => BitDepth.Grayscale,
                "BW" => BitDepth.BlackAndWhite,
                _ => BitDepth.Color
            },
            PageSize = _settings.Paper == "Legal" ? PageSize.Legal : PageSize.Letter,
            PageAlign = HorizontalAlign.Center,
            ExcludeBlankPages = _settings.SkipBlank,
            BlankPageWhiteThreshold = blank.White,
            BlankPageCoverageThreshold = blank.Coverage,
            AutoDeskew = _settings.Deskew,
            ThumbnailSize = 340,
            Quality = 85,
            UseNativeUI = false,
        };

        int before = _pages.Count;
        _scanCts = new CancellationTokenSource();
        SetBusy(true, scanning: true);
        SetStatus(flatbed ? "Scanning the glass…" : "Scanning… (feeding pages)", busy: true);

        try
        {
            await foreach (var image in _controller.Scan(options, _scanCts.Token))
            {
                AddPage(image);
                SetStatus($"Scanning… {_pages.Count - before} page(s) this batch", busy: true);
            }

            int added = _pages.Count - before;
            if (added == 0)
            {
                SetStatus(_scanCts.IsCancellationRequested
                    ? "Scan stopped."
                    : flatbed
                        ? "No page came through. Is a page lying on the glass?"
                        : "No pages came through. Is paper loaded face-up in the document feeder?", error: !_scanCts.IsCancellationRequested);
            }
            else
            {
                SetStatus($"Added {added} page(s). {_pages.Count} total — scan more, or press Save PDF.");
            }
        }
        catch (OperationCanceledException)
        {
            SetStatus($"Scan stopped. {_pages.Count - before} page(s) kept.");
        }
        catch (Exception ex)
        {
            SetStatus(FriendlyScanError(ex), error: true);
        }
        finally
        {
            SetBusy(false);
            _scanCts.Dispose();
            _scanCts = null;
        }

        if (_settings.AutoSave && _pages.Count > before)
            await SaveAsync();
    }

    private void Stop_Click(object sender, RoutedEventArgs e)
    {
        _scanCts?.Cancel();
        SetStatus("Stopping after the current page…", busy: true);
    }

    private void AddPage(ProcessedImage image)
    {
        BitmapSource thumb;
        var t = image.PostProcessingData.Thumbnail;
        if (t != null)
        {
            thumb = t.ToBitmapSource();
        }
        else
        {
            using var rendered = image.Render();
            using var small = rendered.PerformTransform(new ThumbnailTransform(340));
            thumb = small.ToBitmapSource();
        }
        if (thumb.CanFreeze) thumb.Freeze();
        _pages.Add(new PageItem(image, thumb));
    }

    private static string FriendlyScanError(Exception ex)
    {
        var name = ex.GetType().Name;
        if (name.Contains("NoPages") || name.Contains("NoFeederPages") || ex.Message.Contains("feeder", StringComparison.OrdinalIgnoreCase) && ex.Message.Contains("empty", StringComparison.OrdinalIgnoreCase))
            return "The document feeder is empty. Load your pages face-up and try again.";
        if (name.Contains("DeviceOffline") || name.Contains("NotFound"))
            return "The scanner isn't responding. Check that it's on and connected, then press Refresh.";
        if (name.Contains("PaperJam") || ex.Message.Contains("jam", StringComparison.OrdinalIgnoreCase))
            return "Paper jam! Clear the feeder, then scan the remaining pages.";
        if (name.Contains("DeviceBusy") || ex.Message.Contains("busy", StringComparison.OrdinalIgnoreCase))
            return "The scanner is busy (printing or in use). Wait a moment and try again.";
        return $"Scan problem: {ex.Message}  (Tip: try the other connection — WIA or TWAIN — in the scanner list.)";
    }

    // ---------------------------------------------------------------- saving

    private async void Save_Click(object sender, RoutedEventArgs e) => await SaveAsync();

    private async Task SaveAsync()
    {
        if (_busy || _pages.Count == 0)
        {
            if (_pages.Count == 0) SetStatus("Nothing to save yet — scan some pages first.", error: true);
            return;
        }
        ReadSettingsFromUi();

        string folder = _settings.SaveFolder;
        if (string.IsNullOrWhiteSpace(folder))
        {
            SetStatus("Choose a folder to save into (Browse…).", error: true);
            return;
        }
        try { Directory.CreateDirectory(folder); }
        catch (Exception ex)
        {
            SetStatus($"Can't use that folder: {ex.Message}", error: true);
            return;
        }

        string baseName = MakeSafeFileName(NameBox.Text);
        if (string.IsNullOrEmpty(baseName)) baseName = $"Scan {DateTime.Now:yyyy-MM-dd HHmmss}";
        string path = UniquePath(Path.Combine(folder, baseName + ".pdf"));

        SetBusy(true);
        var images = _pages.Select(p => p.Image).ToList();
        int total = images.Count;
        SetStatus(_settings.Ocr ? $"Reading text (OCR) and saving {total} page(s)…" : $"Saving {total} page(s)…", busy: true);
        Progress.IsIndeterminate = false;
        Progress.Maximum = total;
        Progress.Value = 0;

        try
        {
            var ocr = _settings.Ocr ? new OcrParams("eng", OcrMode.Default, 0) : null;
            ProgressHandler progress = new ProgressCallback((cur, max) => Dispatcher.BeginInvoke(() =>
            {
                Progress.Maximum = Math.Max(1, max);
                Progress.Value = cur;
                SetStatus(_settings.Ocr ? $"Reading text and saving… page {Math.Min(cur + 1, max)} of {max}"
                                        : $"Saving… page {Math.Min(cur + 1, max)} of {max}", busy: true, keepProgress: true);
            }));

            // Write to a temporary file first so a failed or interrupted save never leaves a broken PDF behind.
            string temp = Path.Combine(folder, $".scandesk-{Guid.NewGuid():N}.pdf");
            try
            {
                var exporter = new PdfExporter(_ctx);
                bool ok = await Task.Run(() => exporter.Export(temp, images, new PdfExportParams(), ocr, progress));
                if (!ok) throw new IOException("The PDF could not be written.");
                File.Move(temp, path);
            }
            finally
            {
                try { if (File.Exists(temp)) File.Delete(temp); } catch { /* best effort */ }
            }

            _lastPdf = path;
            OpenLastBtn.Visibility = Visibility.Visible;
            ClearPages();
            NameBox.Text = "";
            SetStatus($"Saved {total} page(s) to {path}", success: true);
            ShowSavedBanner(path, total);

            if (_settings.OpenAfterSave) OpenWithShell(path);
        }
        catch (Exception ex)
        {
            SetStatus($"Couldn't save the PDF: {ex.Message}", error: true);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private static string MakeSafeFileName(string name)
    {
        name = name.Trim();
        if (name.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)) name = name[..^4];
        foreach (var c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
        return name.Trim();
    }

    private static string UniquePath(string path)
    {
        if (!File.Exists(path)) return path;
        string dir = Path.GetDirectoryName(path)!, stem = Path.GetFileNameWithoutExtension(path);
        for (int i = 2; ; i++)
        {
            var p = Path.Combine(dir, $"{stem} ({i}).pdf");
            if (!File.Exists(p)) return p;
        }
    }

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog { Title = "Choose where to save your scans" };
        if (Directory.Exists(FolderBox.Text)) dlg.InitialDirectory = FolderBox.Text;
        if (dlg.ShowDialog(this) == true)
        {
            FolderBox.Text = dlg.FolderName;
            ReadSettingsFromUi();
            _settings.Save();
        }
    }

    private void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        var folder = FolderBox.Text.Trim();
        try
        {
            Directory.CreateDirectory(folder);
            OpenWithShell(folder);
        }
        catch (Exception ex) { SetStatus($"Can't open that folder: {ex.Message}", error: true); }
    }

    private void OpenLast_Click(object sender, RoutedEventArgs e)
    {
        if (_lastPdf != null && File.Exists(_lastPdf)) OpenWithShell(_lastPdf);
    }

    private void OpenSavedFolder_Click(object sender, RoutedEventArgs e)
    {
        if (_lastPdf == null) return;
        // Open Explorer with the new PDF highlighted.
        Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{_lastPdf}\"") { UseShellExecute = true });
    }

    // ---------------------------------------------------------------- "Saved!" banner

    private void ShowSavedBanner(string path, int pages)
    {
        SavedTitle.Text = pages == 1 ? "Saved! 1 page" : $"Saved! {pages} pages";
        SavedFile.Text = Path.GetFileName(path);
        SavedFolder.Text = "in " + Path.GetDirectoryName(path);
        SavedBanner.BeginAnimation(OpacityProperty, null);
        SavedBanner.Opacity = 0;
        SavedBanner.Visibility = Visibility.Visible;
        SavedBanner.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(250)));
        _bannerTimer.Stop();
        _bannerTimer.Start();
    }

    private void HideSavedBanner()
    {
        _bannerTimer.Stop();
        if (SavedBanner.Visibility != Visibility.Visible) return;
        var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(400));
        fade.Completed += (_, _) =>
        {
            if (SavedBanner.Opacity < 0.05) SavedBanner.Visibility = Visibility.Collapsed;
        };
        SavedBanner.BeginAnimation(OpacityProperty, fade);
    }

    private void DismissSaved_Click(object sender, RoutedEventArgs e) => HideSavedBanner();

    // Keep the banner up while the mouse is on it.
    private void SavedBanner_MouseEnter(object sender, MouseEventArgs e) => _bannerTimer.Stop();
    private void SavedBanner_MouseLeave(object sender, MouseEventArgs e) => _bannerTimer.Start();

    // ---------------------------------------------------------------- large preview

    private void ViewPage_Click(object sender, RoutedEventArgs e)
    {
        int i = PageList.SelectedItem is PageItem p ? _pages.IndexOf(p) : (_pages.Count > 0 ? 0 : -1);
        if (i >= 0) ShowPreview(i);
    }

    private void PageList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (ItemsControl.ContainerFromElement(PageList, (DependencyObject)e.OriginalSource) is ListBoxItem item
            && item.DataContext is PageItem p)
            ShowPreview(_pages.IndexOf(p));
    }

    private async void ShowPreview(int index)
    {
        if (index < 0 || index >= _pages.Count) return;
        _previewIndex = index;
        int version = ++_previewVersion;
        var page = _pages[index];

        PreviewOverlay.Visibility = Visibility.Visible;
        PreviewLabel.Text = $"Page {index + 1} of {_pages.Count}";
        PrevPageBtn.IsEnabled = index > 0;
        NextPageBtn.IsEnabled = index < _pages.Count - 1;
        PreviewLoading.Visibility = Visibility.Visible;
        PreviewImage.Source = null;
        PageList.SelectedItem = page;
        Focus();

        try
        {
            var image = page.Image; // already includes any rotation
            var bmp = await Task.Run(() =>
            {
                using var full = image.Render();
                using var fit = full.PerformTransform(new ThumbnailTransform(2400));
                var b = fit.ToBitmapSource();
                b.Freeze();
                return b;
            });
            if (version != _previewVersion) return; // user already moved on
            PreviewImage.Source = bmp;
        }
        catch (Exception ex)
        {
            if (version == _previewVersion) SetStatus($"Couldn't show that page: {ex.Message}", error: true);
        }
        finally
        {
            if (version == _previewVersion) PreviewLoading.Visibility = Visibility.Collapsed;
        }
    }

    private void ClosePreview()
    {
        _previewVersion++;
        PreviewOverlay.Visibility = Visibility.Collapsed;
        PreviewImage.Source = null;
        if (PageList.SelectedItem is PageItem p) PageList.ScrollIntoView(p);
    }

    private void PreviewPrev_Click(object sender, RoutedEventArgs e) => ShowPreview(_previewIndex - 1);
    private void PreviewNext_Click(object sender, RoutedEventArgs e) => ShowPreview(_previewIndex + 1);
    private void PreviewClose_Click(object sender, RoutedEventArgs e) => ClosePreview();

    private void PreviewBackdrop_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource == PreviewOverlay) ClosePreview();
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (PreviewOverlay.Visibility != Visibility.Visible) return;
        switch (e.Key)
        {
            case Key.Escape: ClosePreview(); e.Handled = true; break;
            case Key.Left: case Key.PageUp: ShowPreview(_previewIndex - 1); e.Handled = true; break;
            case Key.Right: case Key.PageDown: ShowPreview(_previewIndex + 1); e.Handled = true; break;
        }
    }

    private static void OpenWithShell(string path) =>
        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });

    // ---------------------------------------------------------------- adding files and reordering

    private async void AddFiles_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = "Add images or PDFs",
            Filter = "Images and PDFs|*.png;*.jpg;*.jpeg;*.tif;*.tiff;*.bmp;*.gif;*.pdf",
            Multiselect = true
        };
        if (dlg.ShowDialog(this) == true)
            await ImportFilesAsync(dlg.FileNames);
    }

    private void Window_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = !_pageDragActive && e.Data.GetDataPresent(DataFormats.FileDrop)
            ? DragDropEffects.Copy
            : DragDropEffects.None;
        e.Handled = true;
    }

    private async void Window_Drop(object sender, DragEventArgs e)
    {
        if (_pageDragActive || !e.Data.GetDataPresent(DataFormats.FileDrop)) return;
        if (e.Data.GetData(DataFormats.FileDrop) is string[] files)
        {
            e.Handled = true;
            await ImportFilesAsync(files);
        }
    }

    private void PageList_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _dragStart = e.GetPosition(null);
        _dragItem = null;
        if (ItemsControl.ContainerFromElement(PageList, (DependencyObject)e.OriginalSource) is ListBoxItem item
            && item.DataContext is PageItem page)
            _dragItem = page;
    }

    private void PageList_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (_busy || e.LeftButton != MouseButtonState.Pressed || _dragItem == null) return;
        var pos = e.GetPosition(null);
        if (Math.Abs(pos.X - _dragStart.X) < SystemParameters.MinimumHorizontalDragDistance
            && Math.Abs(pos.Y - _dragStart.Y) < SystemParameters.MinimumVerticalDragDistance)
            return;

        var moving = _dragItem;
        _pageDragActive = true;
        try
        {
            DragDrop.DoDragDrop(PageList, "page", DragDropEffects.Move);
        }
        finally
        {
            _pageDragActive = false;
            _dragItem = null;
        }
    }

    private void PageList_DragOver(object sender, DragEventArgs e)
    {
        if (_pageDragActive)
            e.Effects = DragDropEffects.Move;
        else if (!_busy && e.Data.GetDataPresent(DataFormats.FileDrop))
            e.Effects = DragDropEffects.Copy;
        else
            e.Effects = DragDropEffects.None;
        e.Handled = true;
    }

    private async void PageList_Drop(object sender, DragEventArgs e)
    {
        if (_pageDragActive && _dragItem != null)
        {
            MoveDroppedPage(_dragItem, e.GetPosition(PageList));
            e.Handled = true;
            return;
        }
        if (!_busy && e.Data.GetDataPresent(DataFormats.FileDrop) && e.Data.GetData(DataFormats.FileDrop) is string[] files)
        {
            e.Handled = true;
            await ImportFilesAsync(files);
        }
    }

    private void MoveDroppedPage(PageItem moving, Point position)
    {
        int from = _pages.IndexOf(moving);
        if (from < 0) return;
        int to = PageIndexAt(position);
        if (to > from) to--;
        to = Math.Clamp(to, 0, _pages.Count - 1);
        if (to == from) return;
        _pages.Move(from, to);
        PageList.SelectedItem = moving;
        PageList.ScrollIntoView(moving);
    }

    private int PageIndexAt(Point position)
    {
        var hit = PageList.InputHitTest(position) as DependencyObject;
        while (hit != null && hit is not ListBoxItem)
            hit = VisualTreeHelper.GetParent(hit);
        if (hit is ListBoxItem item && item.DataContext is PageItem page)
            return _pages.IndexOf(page);
        return _pages.Count;
    }

    private async Task ImportFilesAsync(IEnumerable<string> paths)
    {
        var files = paths.Where(File.Exists).ToList();
        if (files.Count == 0 || _busy) return;
        int before = _pages.Count;
        SetBusy(true);
        SetStatus("Adding files…", busy: true);
        var importer = new FileImporter(_ctx);
        try
        {
            foreach (var path in files)
            {
                await foreach (var image in importer.Import(path, new ImportParams { ThumbnailSize = 340 }))
                    AddPage(image);
            }
            int added = _pages.Count - before;
            SetStatus(added == 0
                ? "Those files didn't contain any pages."
                : $"Added {added} page(s) from {(files.Count == 1 ? "1 file" : $"{files.Count} files")}. {_pages.Count} total.",
                error: added == 0);
        }
        catch (Exception ex)
        {
            SetStatus($"Couldn't add those files: {ex.Message}", error: true);
        }
        finally
        {
            SetBusy(false);
        }
    }

    // ---------------------------------------------------------------- page editing

    private List<PageItem> SelectedPages() => PageList.SelectedItems.Cast<PageItem>().OrderBy(_pages.IndexOf).ToList();

    private void Rotate(double degrees)
    {
        foreach (var p in SelectedPages())
        {
            p.Image = p.Image.WithTransform(new RotationTransform(degrees), disposeSelf: true);
            p.Rotation = (p.Rotation + degrees + 360) % 360;
        }
    }

    private void RotateLeft_Click(object sender, RoutedEventArgs e) => Rotate(-90);
    private void RotateRight_Click(object sender, RoutedEventArgs e) => Rotate(90);

    private void DeletePage_Click(object sender, RoutedEventArgs e)
    {
        var sel = SelectedPages();
        if (sel.Count == 0) return;
        int firstIndex = _pages.IndexOf(sel[0]);
        foreach (var p in sel)
        {
            _pages.Remove(p);
            p.Image.Dispose();
        }
        if (_pages.Count > 0) PageList.SelectedIndex = Math.Min(firstIndex, _pages.Count - 1);
        SetStatus($"Deleted {sel.Count} page(s). {_pages.Count} left.");
    }

    private void MoveLeft_Click(object sender, RoutedEventArgs e) => MoveSelected(-1);
    private void MoveRight_Click(object sender, RoutedEventArgs e) => MoveSelected(+1);

    private void MoveSelected(int delta)
    {
        if (PageList.SelectedItems.Count != 1 || PageList.SelectedItem is not PageItem p) return;
        int i = _pages.IndexOf(p), j = i + delta;
        if (j < 0 || j >= _pages.Count) return;
        _pages.Move(i, j);
        PageList.SelectedItem = p;
        PageList.ScrollIntoView(p);
    }

    private void Clear_Click(object sender, RoutedEventArgs e)
    {
        if (_pages.Count == 0) return;
        bool clear = ConfirmDialog.Ask(this, "Start over?",
            $"This removes all {_pages.Count} scanned page(s) without saving them.",
            "Clear pages", "Keep them", "", "ClearGradient");
        if (!clear) return;
        ClearPages();
        SetStatus("Cleared. Ready for the next document.");
    }

    private void ClearPages()
    {
        foreach (var p in _pages) p.Image.Dispose();
        _pages.Clear();
    }

    private void PageList_SelectionChanged(object sender, SelectionChangedEventArgs e) => RefreshPageUi();

    // ---------------------------------------------------------------- UI helpers

    private void RefreshPageUi()
    {
        for (int i = 0; i < _pages.Count; i++) _pages[i].Number = i + 1;
        PagesTitle.Text = _pages.Count == 0 ? "Pages" : $"Pages  ({_pages.Count})";
        EmptyState.Visibility = _pages.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        bool any = PageList.SelectedItems.Count > 0 && !_busy;
        bool single = PageList.SelectedItems.Count == 1 && !_busy;
        RotateLeftBtn.IsEnabled = RotateRightBtn.IsEnabled = DeletePageBtn.IsEnabled = any;
        MoveLeftBtn.IsEnabled = MoveRightBtn.IsEnabled = single;
        SaveBtn.IsEnabled = ClearBtn.IsEnabled = _pages.Count > 0 && !_busy;
    }

    private void SetBusy(bool busy, bool scanning = false)
    {
        _busy = busy;
        ScanBtn.Visibility = scanning ? Visibility.Collapsed : Visibility.Visible;
        StopBtn.Visibility = scanning ? Visibility.Visible : Visibility.Collapsed;
        ScanBtn.IsEnabled = !busy;
        AddFilesBtn.IsEnabled = !busy;
        DriverToggle.IsEnabled = !busy;
        SettingsPanel.IsEnabled = !busy;
        DeviceBox.IsEnabled = RefreshBtn.IsEnabled = !busy;
        PageList.IsEnabled = !busy || scanning;
        if (!busy) Progress.Visibility = Visibility.Collapsed;
        RefreshPageUi();
    }

    private void SetStatus(string text, bool busy = false, bool error = false, bool success = false, bool keepProgress = false)
    {
        StatusText.Text = text;
        StatusDot.Fill = (Brush)FindResource(error ? "Rose" : busy ? "Amber" : success ? "Blue" : "Green");
        if (!keepProgress)
        {
            Progress.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
            if (busy && !_busy) Progress.IsIndeterminate = true;
            else if (busy && StopBtn.Visibility == Visibility.Visible) Progress.IsIndeterminate = true;
        }
    }
}
