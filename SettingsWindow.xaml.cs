using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace DynamicIsland;

public partial class SettingsWindow : Window
{
    private const string PlaceHelp = "Type it in, then press Enter. Esc cancels.";
    private const string DefaultPalette = "Default";

    private readonly AppSettings _settings;
    private bool _lookingUp;
    private bool _ready;
    private string? _editingSlot;
    private bool _fillingEditor;
    private bool _fillingPalettes;

    public SettingsWindow(AppSettings settings)
    {
        InitializeComponent();
        _settings = settings;

        Height = Math.Min(Height, SystemParameters.WorkArea.Height - 16);
        Picker.Square.Height = 164;

        StartupToggle.IsChecked = AutoStart.Enabled;
        if (!AutoStart.Available)
        {
            StartupToggle.IsEnabled = false;
            StartupNote.Text = "Only works from the finished Islet.exe";
        }

        HoverToggle.IsChecked = settings.OpenOnHover;
        BarsToggle.IsChecked = settings.ShowVisualizer;
        ReserveToggle.IsChecked = settings.ReserveBarSpace;
        GlassToggle.IsChecked = settings.Glass;
        GlassSlider.Value = settings.GlassTint;
        GlassValue.Text = settings.GlassTint + "%";
        GlassRow.Visibility = settings.Glass ? Visibility.Visible : Visibility.Collapsed;

        RadioButton units = settings.Units switch
        {
            TemperatureUnits.Celsius => UnitsCelsius,
            TemperatureUnits.Fahrenheit => UnitsFahrenheit,
            _ => UnitsAuto,
        };
        units.IsChecked = true;

        RadioButton style = settings.Style switch
        {
            IslandStyle.Dashboard => StyleDashboard,
            IslandStyle.Eclipse => StyleEclipse,
            _ => StyleClassic,
        };
        style.IsChecked = true;

        ShowPlace();
        FillPlacement();

        Picker.ColorChanged += OnPickerChanged;
        Picker.Committed += () => _settings.Save();
        BuildColors();
        NavStyle.IsChecked = true;
        _ready = true;

        _settings.Changed += OnSettingsChanged;
        Closed += (_, _) =>
        {
            _settings.Changed -= OnSettingsChanged;
            if (!_settings.ShortcutPaused) return;

            _settings.ShortcutPaused = false;
            _settings.Notify();
        };
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        int dark = 1;
        IntPtr hwnd = new WindowInteropHelper(this).Handle;
        DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));
    }

    private bool IsEditingPlace => PlaceEditor.Visibility == Visibility.Visible;

    private void OnSettingsChanged()
    {
        if (!IsEditingPlace) ShowPlace();
    }

    private void OnNavChecked(object sender, RoutedEventArgs e)
    {
        if (_capturingShortcut) EndShortcutCapture();

        FrameworkElement page = ReferenceEquals(sender, NavColors) ? PageColors
            : ReferenceEquals(sender, NavPlacement) ? PagePlacement
            : ReferenceEquals(sender, NavGeneral) ? PageGeneral
            : ReferenceEquals(sender, NavWeather) ? PageWeather
            : ReferenceEquals(sender, NavAbout) ? PageAbout
            : PageStyle;

        foreach (FrameworkElement other in Pages.Children)
            other.Visibility = ReferenceEquals(other, page) ? Visibility.Visible : Visibility.Collapsed;

        PageScroll.ScrollToTop();
        if (ReferenceEquals(page, PageStyle)) ShowStylePage();
        if (ReferenceEquals(page, PagePlacement)) ShowPlacement();
        if (!_ready) return;

        var slide = new TranslateTransform();
        page.RenderTransform = slide;
        slide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(12, 0, TimeSpan.FromMilliseconds(240))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        });
        page.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)));
    }

    private void OnMinimize(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void OnCloseWindow(object sender, RoutedEventArgs e) => Close();

    private void OnQuit(object sender, RoutedEventArgs e) => Application.Current.Shutdown();

    private void OnCustomize(object sender, RoutedEventArgs e) => NavColors.IsChecked = true;

    private void OnOpenLink(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string address }) Open(address);
    }

    private void OnOpenFolder(object sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(AppSettings.DataFolder);
        }
        catch
        {
        }

        Open(AppSettings.DataFolder);
    }

    private static void Open(string target)
    {
        try
        {
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true })?.Dispose();
        }
        catch
        {
        }
    }

    private void ShowPlace()
    {
        PlaceText.Text = _settings.Location?.Name ?? "Not set yet";
        PlaceButton.Content = _settings.Location is null ? "Set" : "Change";
        PlaceEditor.Visibility = Visibility.Collapsed;
    }

    private void OnStartupToggle(object sender, RoutedEventArgs e)
    {
        if (!_ready) return;

        bool wanted = StartupToggle.IsChecked == true;
        if (!AutoStart.Set(wanted))
        {
            StartupToggle.IsChecked = AutoStart.Enabled;
            StartupNote.Text = "Windows didn't allow that change";
        }
    }

    private void OnHoverToggle(object sender, RoutedEventArgs e)
    {
        if (!_ready) return;

        _settings.OpenOnHover = HoverToggle.IsChecked == true;
        _settings.Save();
    }

    private void OnBarsToggle(object sender, RoutedEventArgs e)
    {
        if (!_ready) return;

        _settings.ShowVisualizer = BarsToggle.IsChecked == true;
        _settings.Save();
    }

    private void OnGlassToggle(object sender, RoutedEventArgs e)
    {
        if (!_ready) return;

        _settings.Glass = GlassToggle.IsChecked == true;
        GlassRow.Visibility = _settings.Glass ? Visibility.Visible : Visibility.Collapsed;
        _settings.Save();
    }

    private void OnGlassTintChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_ready) return;

        int tint = (int)Math.Round(GlassSlider.Value);
        if (tint == _settings.GlassTint) return;

        _settings.GlassTint = tint;
        GlassValue.Text = tint + "%";
        _settings.Save();
    }

    private void OnReserveToggle(object sender, RoutedEventArgs e)
    {
        if (!_ready) return;

        _settings.ReserveBarSpace = ReserveToggle.IsChecked == true;
        _settings.Save();
    }

    private bool _capturingShortcut;
    private bool _fillingPlacement;

    // Sets the Placement page's controls from what is saved. Runs once, before _ready.
    private void FillPlacement()
    {
        RadioButton position = _settings.Position switch
        {
            IslandPosition.Left => PositionLeft,
            IslandPosition.Right => PositionRight,
            _ => PositionCenter,
        };
        position.IsChecked = true;

        RadioButton rule = _settings.WhenFullscreen switch
        {
            FullscreenRule.Nothing => RuleNothing,
            FullscreenRule.Tuck => RuleTuck,
            FullscreenRule.Hide => RuleHide,
            _ => RuleFade,
        };
        rule.IsChecked = true;

        FadeSlider.Value = _settings.FullscreenOpacity;
        ShowPlacement();
    }

    // Repaints the parts of the Placement page that depend on something else: the screens that
    // are connected, the current style, the chosen rule and the shortcut.
    private void ShowPlacement()
    {
        bool eclipse = _settings.Style == IslandStyle.Eclipse;
        PositionPanel.IsEnabled = !eclipse;
        PositionRow.Opacity = eclipse ? 0.5 : 1;
        PositionNote.Text = eclipse
            ? "Eclipse always spans the whole top edge"
            : "Which part of the top edge it hangs from";

        var screens = Screens.All();
        string current = Screens.Find(_settings.Screen).Device;
        _fillingPlacement = true;
        ScreenPanel.Children.Clear();
        foreach (ScreenInfo screen in screens)
        {
            var choice = new RadioButton
            {
                Style = (Style)FindResource("Segment"),
                GroupName = "Screen",
                Content = screen.Label,
                Tag = screen,
                IsChecked = screen.Device == current,
            };
            choice.Checked += OnScreenChecked;
            ScreenPanel.Children.Add(choice);
        }
        _fillingPlacement = false;

        ScreenPanel.IsEnabled = screens.Count > 1;
        ScreenNote.Text = screens.Count > 1
            ? "Which screen it lives on"
            : "Only one screen is connected right now";

        FullscreenRule rule = _settings.WhenFullscreen;
        RuleNote.Text = rule switch
        {
            FullscreenRule.Nothing => "Stays put, on top of the game",
            FullscreenRule.Tuck => "Slides off the top. Point at the top edge to bring it back",
            FullscreenRule.Hide => "Gone until you leave the game",
            _ => "Turns see-through, and clicks pass straight through it",
        };
        FadeSlider.IsEnabled = rule == FullscreenRule.Fade;
        FadeRow.Opacity = rule == FullscreenRule.Fade ? 1 : 0.5;
        FadeValue.Text = _settings.FullscreenOpacity + "%";

        ShowShortcut();
    }

    private void ShowShortcut()
    {
        string shortcut = _settings.Shortcut ?? "";
        bool set = shortcut.Length > 0;

        ShortcutButton.Content = _capturingShortcut ? "Press keys…" : set ? shortcut.Replace("+", " + ") : "Set a shortcut";
        ShortcutOff.Visibility = set && !_capturingShortcut ? Visibility.Visible : Visibility.Collapsed;
        ShortcutNote.Text = _capturingShortcut ? "Hold Ctrl or Alt and press another key. Esc cancels."
            : !set ? "No shortcut right now"
            : _settings.ShortcutTaken ? "Another app already uses that one. Pick a different shortcut."
            : "Works in any app, games included. Click it to change it.";
    }

    private void OnPositionChecked(object sender, RoutedEventArgs e)
    {
        if (!_ready) return;

        _settings.Position = ReferenceEquals(sender, PositionLeft) ? IslandPosition.Left
            : ReferenceEquals(sender, PositionRight) ? IslandPosition.Right
            : IslandPosition.Center;
        _settings.Save();
    }

    private void OnScreenChecked(object sender, RoutedEventArgs e)
    {
        if (!_ready || _fillingPlacement || ((RadioButton)sender).Tag is not ScreenInfo screen) return;

        _settings.Screen = screen.Primary ? null : screen.Device;
        _settings.Save();
    }

    private void OnRuleChecked(object sender, RoutedEventArgs e)
    {
        if (!_ready) return;

        _settings.WhenFullscreen = ReferenceEquals(sender, RuleNothing) ? FullscreenRule.Nothing
            : ReferenceEquals(sender, RuleTuck) ? FullscreenRule.Tuck
            : ReferenceEquals(sender, RuleHide) ? FullscreenRule.Hide
            : FullscreenRule.Fade;
        ShowPlacement();
        _settings.Save();
    }

    private void OnFadeChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_ready) return;

        int level = (int)Math.Round(FadeSlider.Value);
        if (level == _settings.FullscreenOpacity) return;

        _settings.FullscreenOpacity = level;
        FadeValue.Text = level + "%";
        _settings.Save();
    }

    private void OnShortcutButton(object sender, RoutedEventArgs e)
    {
        if (_capturingShortcut)
        {
            EndShortcutCapture();
            return;
        }

        _capturingShortcut = true;
        _settings.ShortcutPaused = true;
        _settings.Notify();
        ShortcutButton.Focus();
        ShowShortcut();
    }

    private void EndShortcutCapture()
    {
        _capturingShortcut = false;
        _settings.ShortcutPaused = false;
        _settings.Notify();
        ShowShortcut();
    }

    private void OnShortcutLostFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (_capturingShortcut) EndShortcutCapture();
    }

    private void OnShortcutKeyDown(object sender, KeyEventArgs e)
    {
        if (!_capturingShortcut) return;
        e.Handled = true;

        Key key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (Hotkey.IsModifier(key)) return;

        ModifierKeys modifiers = Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Shift);
        if (key == Key.Escape && modifiers == ModifierKeys.None)
        {
            EndShortcutCapture();
            return;
        }

        if (!Hotkey.IsUsable(modifiers, key))
        {
            ShortcutNote.Text = "That needs Ctrl or Alt held down too. Try again, or press Esc.";
            return;
        }

        _capturingShortcut = false;
        _settings.ShortcutPaused = false;
        _settings.Shortcut = Hotkey.Format(modifiers, key);
        _settings.Save();
        ShowShortcut();
    }

    private void OnShortcutOff(object sender, RoutedEventArgs e)
    {
        _capturingShortcut = false;
        _settings.ShortcutPaused = false;
        _settings.Shortcut = "";
        _settings.Save();
        ShowShortcut();
    }

    private void OnStyleChecked(object sender, RoutedEventArgs e)
    {
        if (!_ready) return;

        _settings.Style = ReferenceEquals(sender, StyleDashboard) ? IslandStyle.Dashboard
            : ReferenceEquals(sender, StyleEclipse) ? IslandStyle.Eclipse
            : IslandStyle.Classic;
        BuildColors();
        ShowStylePage();
        _settings.Save();
    }

    private string StyleName => _settings.Style switch
    {
        IslandStyle.Dashboard => "Hyprland",
        IslandStyle.Eclipse => "Eclipse",
        _ => "Dynamic",
    };

    // Redraws the three style cards in their current colours, and the rows under them.
    private void ShowStylePage()
    {
        PreviewClassic.Child = StylePreview.Build(_settings, IslandStyle.Classic);
        PreviewDashboard.Child = StylePreview.Build(_settings, IslandStyle.Dashboard);
        PreviewEclipse.Child = StylePreview.Build(_settings, IslandStyle.Eclipse);

        PaletteTitle.Text = "Colors for " + StyleName;
        PaletteName.Text = CurrentPalette() ?? "Your own mix";

        bool eclipse = _settings.Style == IslandStyle.Eclipse;
        ReserveToggle.IsEnabled = eclipse;
        ReserveRow.Children[0].Opacity = eclipse ? 1 : 0.5;
    }

    // The name of the ready-made palette the current style is wearing, or null for a mix of the user's own.
    private string? CurrentPalette()
    {
        IslandStyle style = _settings.Style;
        var slots = Palette.SlotsFor(style);
        if (!slots.Any(slot => Palette.IsSet(_settings, style, slot.Key))) return DefaultPalette;

        foreach (ColorPreset preset in Palette.Presets)
        {
            bool same = slots.All(slot => preset.Colors.TryGetValue(slot.Key, out string? hex)
                ? Palette.IsSet(_settings, style, slot.Key) && Palette.Get(_settings, style, slot.Key) == Palette.Parse(hex)
                : !Palette.IsSet(_settings, style, slot.Key));
            if (same) return preset.Name;
        }

        return null;
    }

    private void BuildColors()
    {
        IslandStyle style = _settings.Style;
        ColorsTitle.Text = $"For {StyleName}. Each style keeps its own set.";

        _fillingPalettes = true;
        PresetPanel.Children.Clear();
        PresetPanel.Children.Add(PaletteTile(DefaultPalette, null));
        foreach (ColorPreset preset in Palette.Presets) PresetPanel.Children.Add(PaletteTile(preset.Name, preset));
        _fillingPalettes = false;

        SlotGrid.Children.Clear();
        RadioButton? first = null;
        RadioButton? same = null;
        foreach (ColorSlot slot in Palette.SlotsFor(style))
        {
            var content = new Grid();
            content.Children.Add(new TextBlock { Text = slot.Label, VerticalAlignment = VerticalAlignment.Center });
            content.Children.Add(new TextBlock
            {
                FontFamily = new FontFamily("Cascadia Mono, Consolas"),
                FontSize = 11.5,
                Foreground = (Brush)FindResource("DimTextBrush"),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
            });

            var row = new RadioButton
            {
                Style = (Style)FindResource("SlotRow"),
                Content = content,
                Tag = slot,
                Background = new SolidColorBrush(Palette.Get(_settings, style, slot.Key)),
            };
            AutomationProperties.SetName(row, slot.Label);
            row.Checked += OnSlotChecked;
            SlotGrid.Children.Add(row);

            first ??= row;
            if (slot.Key == _editingSlot) same = row;
        }

        _editingSlot = null;
        (same ?? first)!.IsChecked = true;
    }

    private RadioButton PaletteTile(string name, ColorPreset? preset)
    {
        var defaults = new AppSettings();
        Color Shown(string key) => preset is not null && preset.Colors.TryGetValue(key, out string? hex)
            ? Palette.Parse(hex)
            : Palette.Get(defaults, _settings.Style, key);

        var dots = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (string key in new[] { Palette.Accent, Palette.Text, Palette.Soft })
        {
            dots.Children.Add(new Ellipse
            {
                Width = 9,
                Height = 9,
                Margin = new Thickness(0, 0, 4, 0),
                Fill = new SolidColorBrush(Shown(key)),
            });
        }

        var content = new StackPanel();
        content.Children.Add(dots);
        content.Children.Add(new TextBlock
        {
            Text = name,
            FontSize = 11.5,
            Margin = new Thickness(0, 7, 0, 0),
            Foreground = new SolidColorBrush(Shown(Palette.Text)),
        });

        var tile = new RadioButton
        {
            Style = (Style)FindResource("PaletteTile"),
            Content = content,
            Tag = preset,
            Background = new SolidColorBrush(Shown(Palette.Background)),
        };
        AutomationProperties.SetName(tile, name);
        tile.Checked += OnPaletteChecked;
        return tile;
    }

    private void OnPaletteChecked(object sender, RoutedEventArgs e)
    {
        if (_fillingPalettes) return;

        if (((RadioButton)sender).Tag is ColorPreset preset) Palette.Apply(_settings, _settings.Style, preset);
        else Palette.Reset(_settings, _settings.Style);

        ShowColors();
        _settings.Save();
    }

    // Repaints the rows, the palette tiles and the editor from what is saved.
    private void ShowColors()
    {
        foreach (RadioButton row in SlotGrid.Children)
        {
            var slot = (ColorSlot)row.Tag;
            Color shown = Palette.Get(_settings, _settings.Style, slot.Key);
            if (row.Background is not SolidColorBrush fill || fill.Color != shown)
                row.Background = new SolidColorBrush(shown);
            ((TextBlock)((Grid)row.Content).Children[1]).Text = Palette.Hex(shown);
        }

        string? palette = CurrentPalette();
        _fillingPalettes = true;
        foreach (RadioButton tile in PresetPanel.Children)
            tile.IsChecked = AutomationProperties.GetName(tile) == palette;
        _fillingPalettes = false;

        if (_editingSlot is null) return;

        Color color = Palette.Get(_settings, _settings.Style, _editingSlot);
        EditorSwatch.Background = new SolidColorBrush(color);
        _fillingEditor = true;
        Picker.Color = color;
        if (!Palette.TryParse(HexBox.Text, out Color typed) || typed != color) HexBox.Text = Palette.Hex(color);
        _fillingEditor = false;
    }

    private void OnSlotChecked(object sender, RoutedEventArgs e)
    {
        var slot = (ColorSlot)((RadioButton)sender).Tag;
        _editingSlot = slot.Key;
        EditorTitle.Text = slot.Label;
        EditorNote.Text = slot.Note;
        ShowColors();
    }

    private void OnPickerChanged(Color color)
    {
        if (_editingSlot is null) return;

        Palette.Set(_settings, _settings.Style, _editingSlot, color);
        ShowColors();
        _settings.PreviewColors();
    }

    private void OnHexChanged(object sender, TextChangedEventArgs e)
    {
        if (_fillingEditor || _editingSlot is null) return;
        if (HexBox.Text.Trim().TrimStart('#').Length != 6 || !Palette.TryParse(HexBox.Text, out Color color)) return;

        Palette.Set(_settings, _settings.Style, _editingSlot, color);
        ShowColors();
        _settings.Save();
    }

    private void OnHexKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter && e.Key != Key.Escape) return;

        e.Handled = true;
        if (_editingSlot is not null) HexBox.Text = Palette.Hex(Palette.Get(_settings, _settings.Style, _editingSlot));
        HexBox.SelectAll();
    }

    private void OnSlotDefault(object sender, RoutedEventArgs e)
    {
        if (_editingSlot is null) return;

        Palette.Clear(_settings, _settings.Style, _editingSlot);
        ShowColors();
        _settings.Save();
    }

    private void OnUnitsChecked(object sender, RoutedEventArgs e)
    {
        if (!_ready) return;

        _settings.Units = ReferenceEquals(sender, UnitsCelsius) ? TemperatureUnits.Celsius
            : ReferenceEquals(sender, UnitsFahrenheit) ? TemperatureUnits.Fahrenheit
            : TemperatureUnits.Auto;
        _settings.Save();
    }

    private void OnPlaceButton(object sender, RoutedEventArgs e)
    {
        if (IsEditingPlace)
        {
            ShowPlace();
            return;
        }

        PlaceBox.Text = "";
        PlaceHint.Text = PlaceHelp;
        PlaceButton.Content = "Cancel";
        PlaceEditor.Visibility = Visibility.Visible;
        PlaceBox.Focus();
    }

    private void OnPlaceBoxTextChanged(object sender, TextChangedEventArgs e) =>
        PlacePlaceholder.Visibility = PlaceBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;

    private async void OnPlaceBoxKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            ShowPlace();
            return;
        }

        if (e.Key != Key.Enter) return;
        e.Handled = true;

        string query = PlaceBox.Text.Trim();
        if (query.Length == 0 || _lookingUp) return;

        _lookingUp = true;
        PlaceHint.Text = "Looking it up…";
        try
        {
            string homeCountry = RegionInfo.CurrentRegion.TwoLetterISORegionName;
            WeatherLocation? place = await WeatherService.FindPlaceAsync(query, homeCountry);
            if (place is null)
            {
                PlaceHint.Text = WeatherService.LooksLikePostalCode(query)
                    ? $"Couldn't find the code “{query}”. Check it, or type your city instead."
                    : $"Couldn't find “{query}”. Try another spelling, or add a region: Paris, Texas";
                return;
            }

            PlaceEditor.Visibility = Visibility.Collapsed;
            _settings.Location = place;
            _settings.Save();
        }
        catch
        {
            PlaceHint.Text = "Couldn't reach the weather service. Press Enter to try again.";
        }
        finally
        {
            _lookingUp = false;
        }
    }

    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}
