// PinStart.exe - the settings window. Edits the pinned list and controls the background agent.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

namespace PinStart
{
    static class GuiProgram
    {
        [STAThread]
        static void Main()
        {
            bool createdNew;
            using (var mutex = new Mutex(true, Names.GuiMutex, out createdNew))
            {
                if (!createdNew)
                {
                    Native.ActivateOtherInstance();
                    return;
                }
                var app = new Application();
                app.ShutdownMode = ShutdownMode.OnMainWindowClose;
                app.DispatcherUnhandledException += delegate(object s, DispatcherUnhandledExceptionEventArgs e)
                {
                    Util.Log("gui", "Unhandled: " + e.Exception);
                    MessageBox.Show("Something went wrong:\n\n" + e.Exception.Message + "\n\nDetails are in " + Paths.LogFile,
                                    "PinStart", MessageBoxButton.OK, MessageBoxImage.Error);
                    e.Handled = true;
                };
                try
                {
                    app.Run(new MainWindow());
                }
                catch (Exception ex)
                {
                    Util.Log("gui", "Fatal: " + ex);
                    MessageBox.Show("PinStart couldn't start:\n\n" + ex.Message, "PinStart", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }
    }

    sealed class MainWindow : Window
    {
        const string IconFont = "Segoe Fluent Icons, Segoe MDL2 Assets";

        Config config;
        bool dark;
        bool updating;
        DateTime suppressStatusUntil = DateTime.MinValue;
        int listGeneration;
        readonly Dictionary<string, ImageSource> iconCache = new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);
        readonly DispatcherTimer timer = new DispatcherTimer();

        // controls we update later
        CheckBox runToggle, startupToggle;
        TextBlock runDesc, startupDesc;
        Button resetButton;
        StackPanel pinsPanel;
        Border problemCard;
        TextBlock problemText;
        readonly List<TextBlock> missingLabels = new List<TextBlock>();

        public MainWindow()
        {
            Title = "PinStart";
            Width = 720;
            Height = 800;
            MinWidth = 540;
            MinHeight = 500;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
            FontSize = 14;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);

            Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Parse(Styles.Xaml));
            SetResourceReference(ForegroundProperty, "TextPrimary");
            ApplyBrushes();
            LoadWindowIcon();

            try { config = Config.Load(); }
            catch (Exception ex)
            {
                Util.Log("gui", "Config unreadable: " + ex.Message);
                MessageBox.Show("The PinStart settings file couldn't be read, so an empty list is shown.\n\n" +
                                ex.Message + "\n\nAdding or changing a pin will replace " + Paths.ConfigFile,
                                "PinStart", MessageBoxButton.OK, MessageBoxImage.Warning);
                config = new Config();
            }

            Content = BuildLayout();
            RebuildPins();
            RefreshStatus();

            SourceInitialized += delegate { ApplyBackdrop(); };
            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
            Closed += delegate
            {
                SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
                timer.Stop();
            };

            timer.Interval = TimeSpan.FromMilliseconds(1500);
            timer.Tick += delegate { RefreshStatus(); };
            timer.Start();

            AllowDrop = true;
            DragOver += OnDragOver;
            Drop += OnDrop;
        }

        // ================================================================ theme

        void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(delegate
            {
                ApplyBrushes();
                ApplyBackdrop();
            }));
        }

        static bool SystemUsesDarkApps()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    if (k == null) return false;
                    object v = k.GetValue("AppsUseLightTheme");
                    return v is int && (int)v == 0;
                }
            }
            catch { return false; }
        }

        // Windows stores 8 shades of the accent colour: light3, light2, light1, base, dark1, dark2, dark3, unused.
        static Color AccentShade(int index, Color fallback)
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent"))
                {
                    var b = k == null ? null : k.GetValue("AccentPalette") as byte[];
                    if (b != null && b.Length >= 32)
                        return Color.FromRgb(b[index * 4], b[index * 4 + 1], b[index * 4 + 2]);
                }
            }
            catch { }
            return fallback;
        }

        void SetBrush(string key, uint argb)
        {
            SetBrush(key, Color.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb));
        }

        void SetBrush(string key, Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            Resources[key] = b;
        }

        static Color WithAlpha(Color c, byte a) { return Color.FromArgb(a, c.R, c.G, c.B); }

        void ApplyBrushes()
        {
            dark = SystemUsesDarkApps();
            if (dark)
            {
                Color accent = AccentShade(1, Color.FromRgb(0x60, 0xCD, 0xFF));
                SetBrush("Accent", accent);
                SetBrush("AccentHover", WithAlpha(accent, 0xE6));
                SetBrush("AccentPressed", WithAlpha(accent, 0xCC));
                SetBrush("AccentText", 0xFF000000);
                SetBrush("LinkText", accent);
                SetBrush("TextPrimary", 0xFFFFFFFF);
                SetBrush("TextSecondary", 0xC5FFFFFF);
                SetBrush("TextTertiary", 0x87FFFFFF);
                SetBrush("CardFill", 0x0DFFFFFF);
                SetBrush("CardStroke", 0x1A000000);
                SetBrush("ControlFill", 0x0FFFFFFF);
                SetBrush("ControlFillHover", 0x15FFFFFF);
                SetBrush("ControlFillPressed", 0x08FFFFFF);
                SetBrush("ControlStroke", 0x18FFFFFF);
                SetBrush("SubtleHover", 0x0FFFFFFF);
                SetBrush("SubtlePressed", 0x0AFFFFFF);
                SetBrush("ToggleOffFill", 0x00000000);
                SetBrush("ToggleOffFillHover", 0x0FFFFFFF);
                SetBrush("ToggleOffStroke", 0x9AFFFFFF);
                SetBrush("ToggleOffKnob", 0xCDFFFFFF);
                SetBrush("ToolTipFill", 0xFF2C2C2C);
                SetBrush("ToolTipStroke", 0x33000000);
                SetBrush("ScrollThumb", 0x8BFFFFFF);
                SetBrush("Caution", 0xFFFCE100);
                SetBrush("Success", 0xFF6CCB5F);
                SetBrush("Badge", 0x14FFFFFF);
                SetBrush("SolidBackground", 0xFF202020);
            }
            else
            {
                Color accent = AccentShade(4, Color.FromRgb(0x00, 0x5F, 0xB8));
                SetBrush("Accent", accent);
                SetBrush("AccentHover", WithAlpha(accent, 0xE6));
                SetBrush("AccentPressed", WithAlpha(accent, 0xCC));
                SetBrush("AccentText", 0xFFFFFFFF);
                SetBrush("LinkText", accent);
                SetBrush("TextPrimary", 0xE4000000);
                SetBrush("TextSecondary", 0x9E000000);
                SetBrush("TextTertiary", 0x72000000);
                SetBrush("CardFill", 0xB3FFFFFF);
                SetBrush("CardStroke", 0x0F000000);
                SetBrush("ControlFill", 0xB3FFFFFF);
                SetBrush("ControlFillHover", 0x80F9F9F9);
                SetBrush("ControlFillPressed", 0x4DF9F9F9);
                SetBrush("ControlStroke", 0x24000000);
                SetBrush("SubtleHover", 0x09000000);
                SetBrush("SubtlePressed", 0x06000000);
                SetBrush("ToggleOffFill", 0x05000000);
                SetBrush("ToggleOffFillHover", 0x0A000000);
                SetBrush("ToggleOffStroke", 0x72000000);
                SetBrush("ToggleOffKnob", 0x9E000000);
                SetBrush("ToolTipFill", 0xFFF9F9F9);
                SetBrush("ToolTipStroke", 0x0F000000);
                SetBrush("ScrollThumb", 0x72000000);
                SetBrush("Caution", 0xFF9D5D00);
                SetBrush("Success", 0xFF0F7B0F);
                SetBrush("Badge", 0x0A000000);
                SetBrush("SolidBackground", 0xFFF3F3F3);
            }
        }

        void ApplyBackdrop()
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero) return;
            int build = Native.OsBuild();
            bool mica = false;

            try
            {
                int darkFlag = dark ? 1 : 0;
                Native.DwmSetWindowAttribute(hwnd, build >= 18985 ? 20 : 19, ref darkFlag, 4);

                if (build >= 22000)
                {
                    var src = HwndSource.FromHwnd(hwnd);
                    if (src != null && src.CompositionTarget != null)
                        src.CompositionTarget.BackgroundColor = Colors.Transparent;
                    var margins = new Native.MARGINS { Left = -1, Right = -1, Top = -1, Bottom = -1 };
                    Native.DwmExtendFrameIntoClientArea(hwnd, ref margins);

                    int hr;
                    if (build >= 22621)
                    {
                        int type = 2; // DWMSBT_MAINWINDOW = Mica
                        hr = Native.DwmSetWindowAttribute(hwnd, 38, ref type, 4);
                    }
                    else
                    {
                        int on = 1; // DWMWA_MICA_EFFECT on the first Windows 11 release
                        hr = Native.DwmSetWindowAttribute(hwnd, 1029, ref on, 4);
                    }
                    mica = hr == 0;
                }
            }
            catch (Exception ex)
            {
                Util.Log("gui", "Backdrop: " + ex.Message);
            }

            if (mica) Background = Brushes.Transparent;
            else SetResourceReference(BackgroundProperty, "SolidBackground");
        }

        void LoadWindowIcon()
        {
            try
            {
                using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("PinStart.ico"))
                {
                    if (s == null) return;
                    var dec = new IconBitmapDecoder(s, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                    Icon = dec.Frames[0];
                    headerIcon = dec.Frames.OrderByDescending(f => f.PixelWidth).First();
                }
            }
            catch (Exception ex) { Util.Log("gui", "Icon: " + ex.Message); }
        }
        BitmapSource headerIcon;

        // ================================================================ layout helpers

        static FrameworkElement Glyph(string code, double size)
        {
            var t = new TextBlock();
            t.Text = code;
            t.FontFamily = new FontFamily(IconFont);
            t.FontSize = size;
            t.VerticalAlignment = VerticalAlignment.Center;
            t.HorizontalAlignment = HorizontalAlignment.Center;
            return t;
        }

        static TextBlock Text(string s, double size, string brushKey)
        {
            var t = new TextBlock();
            t.Text = s;
            t.FontSize = size;
            t.TextWrapping = TextWrapping.Wrap;
            if (brushKey != null) t.SetResourceReference(TextBlock.ForegroundProperty, brushKey);
            return t;
        }

        static TextBlock SectionTitle(string s)
        {
            var t = Text(s, 14, "TextPrimary");
            t.FontWeight = FontWeights.SemiBold;
            t.Margin = new Thickness(2, 24, 0, 8);
            return t;
        }

        static Border Card(UIElement child)
        {
            var b = new Border();
            b.CornerRadius = new CornerRadius(7);
            b.BorderThickness = new Thickness(1);
            b.Padding = new Thickness(16, 12, 16, 12);
            b.MinHeight = 68;
            b.Margin = new Thickness(0, 0, 0, 4);
            b.SnapsToDevicePixels = true;
            b.SetResourceReference(Border.BackgroundProperty, "CardFill");
            b.SetResourceReference(Border.BorderBrushProperty, "CardStroke");
            b.Child = child;
            return b;
        }

        static Border SettingCard(string glyph, string title, TextBlock description, FrameworkElement control)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var icon = Glyph(glyph, 20);
            icon.Margin = new Thickness(2, 0, 18, 0);
            icon.Width = 22;
            g.Children.Add(icon);

            var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
            texts.Children.Add(Text(title, 14, "TextPrimary"));
            if (description != null)
            {
                description.Margin = new Thickness(0, 1, 0, 0);
                texts.Children.Add(description);
            }
            Grid.SetColumn(texts, 1);
            g.Children.Add(texts);

            if (control != null)
            {
                control.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(control, 2);
                g.Children.Add(control);
            }
            return Card(g);
        }

        CheckBox MakeToggle(string automationName)
        {
            var c = new CheckBox();
            c.Style = (Style)FindResource("Toggle");
            System.Windows.Automation.AutomationProperties.SetName(c, automationName);
            return c;
        }

        Button MakeButton(string label, string styleKey)
        {
            var b = new Button();
            b.Content = label;
            b.Style = (Style)FindResource(styleKey);
            return b;
        }

        Button MakeIconButton(string glyph, string tip)
        {
            var b = new Button();
            b.Content = glyph;
            b.Style = (Style)FindResource("IconButton");
            b.ToolTip = tip;
            System.Windows.Automation.AutomationProperties.SetName(b, tip);
            return b;
        }

        // ================================================================ layout

        UIElement BuildLayout()
        {
            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // ---- header
            var header = new Grid { Margin = new Thickness(40, 18, 40, 4) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            if (headerIcon != null)
            {
                var img = new Image { Source = headerIcon, Width = 44, Height = 44, Margin = new Thickness(0, 0, 16, 0) };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                header.Children.Add(img);
            }
            var titles = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var h1 = Text("PinStart", 28, "TextPrimary");
            h1.FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI");
            h1.FontWeight = FontWeights.SemiBold;
            titles.Children.Add(h1);
            titles.Children.Add(Text("Keep your chosen files at the top of Start's Recommended list.", 13, "TextSecondary"));
            Grid.SetColumn(titles, 1);
            header.Children.Add(titles);
            root.Children.Add(header);

            // ---- scrolling body
            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Padding = new Thickness(40, 0, 28, 28),
                Focusable = false
            };
            Grid.SetRow(scroll, 1);
            root.Children.Add(scroll);

            var body = new StackPanel { MaxWidth = 1000 };
            scroll.Content = body;

            // problem banner (hidden unless something needs attention)
            problemText = Text("", 13, "TextPrimary");
            var problemRow = new DockPanel();
            var warnGlyph = Glyph("\uE7BA", 16);
            warnGlyph.SetResourceReference(TextBlock.ForegroundProperty, "Caution");
            warnGlyph.Margin = new Thickness(0, 0, 12, 0);
            DockPanel.SetDock(warnGlyph, Dock.Left);
            problemRow.Children.Add(warnGlyph);
            problemRow.Children.Add(problemText);
            problemCard = Card(problemRow);
            problemCard.MinHeight = 0;
            problemCard.Margin = new Thickness(0, 16, 0, 0);
            problemCard.Visibility = Visibility.Collapsed;
            body.Children.Add(problemCard);

            // ---- agent
            body.Children.Add(SectionTitle("Background agent"));

            runToggle = MakeToggle("Keep files pinned");
            runToggle.Checked += delegate { OnRunToggle(true); };
            runToggle.Unchecked += delegate { OnRunToggle(false); };
            runDesc = Text("", 12, "TextSecondary");
            body.Children.Add(SettingCard("\uE718", "Keep files pinned", runDesc, runToggle));

            startupToggle = MakeToggle("Start with Windows");
            startupToggle.Checked += delegate { OnStartupToggle(true); };
            startupToggle.Unchecked += delegate { OnStartupToggle(false); };
            startupDesc = Text("Starts the agent when you sign in. It has no window or tray icon.", 12, "TextSecondary");
            body.Children.Add(SettingCard("\uE7E8", "Start with Windows", startupDesc, startupToggle));

            resetButton = MakeButton("Reset now", "StdButton");
            resetButton.Click += delegate { ResetNow(); };
            body.Children.Add(SettingCard("\uE72C", "Rebuild Recent folder",
                Text("Clears the Recent folder and puts your pins back straight away.", 12, "TextSecondary"), resetButton));

            var note = Text("While pinning is on, any other recent files and jump-list history are removed as soon as they appear. " +
                            "This clears recent items in Start, File Explorer and taskbar jump lists.", 12, "TextSecondary");
            note.Margin = new Thickness(2, 6, 0, 0);
            body.Children.Add(note);

            // ---- pins
            body.Children.Add(SectionTitle("Pinned files"));

            var add = MakeButton("Add files…", "AccentButton");
            add.Click += delegate { BrowseForFiles(); };
            body.Children.Add(SettingCard("\uE8E5", "Add files",
                Text("The top of the list shows first in Start. You can also drag files onto this window.", 12, "TextSecondary"), add));

            pinsPanel = new StackPanel();
            body.Children.Add(pinsPanel);

            // ---- footer links
            var links = new WrapPanel { Margin = new Thickness(-8, 20, 0, 0) };
            links.Children.Add(Link("Open Recent folder", delegate { OpenPath(Paths.RecentDir); }));
            links.Children.Add(Link("Open log", delegate
            {
                if (File.Exists(Paths.LogFile)) OpenPath(Paths.LogFile);
                else MessageBox.Show(this, "Nothing has been logged yet.", "PinStart");
            }));
            links.Children.Add(Link("Open settings file", delegate { OpenPath(Paths.ConfigFile); }));
            body.Children.Add(links);

            return root;
        }

        Button Link(string text, RoutedEventHandler click)
        {
            var b = MakeButton(text, "LinkButton");
            b.FontSize = 13;
            b.Click += click;
            return b;
        }

        // ================================================================ pins list

        void RebuildPins()
        {
            pinsPanel.Children.Clear();
            missingLabels.Clear();
            int gen = ++listGeneration;

            if (config.Pins.Count == 0)
            {
                pinsPanel.Children.Add(SettingCard("\uE8A5", "No pinned files yet",
                    Text("Add the files you want at the top of Start. Until then, the Recent folder is kept empty while pinning is on.", 12, "TextSecondary"), null));
                return;
            }

            for (int i = 0; i < config.Pins.Count; i++)
                pinsPanel.Children.Add(PinRow(i, config.Pins[i]));

            // Check which files exist off the UI thread: a disconnected network drive can take seconds to answer.
            var paths = config.Pins.ToList();
            ThreadPool.QueueUserWorkItem(delegate
            {
                var exists = new bool[paths.Count];
                for (int i = 0; i < paths.Count; i++)
                {
                    try { exists[i] = File.Exists(paths[i]) || Directory.Exists(paths[i]); }
                    catch { exists[i] = false; }
                }
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (gen != listGeneration) return;
                    for (int i = 0; i < exists.Length && i < missingLabels.Count; i++)
                        missingLabels[i].Visibility = exists[i] ? Visibility.Collapsed : Visibility.Visible;
                }));
            });
        }

        UIElement PinRow(int index, string path)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // position badge
            var badge = new Border
            {
                Width = 26, Height = 26, CornerRadius = new CornerRadius(13),
                Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center
            };
            badge.SetResourceReference(Border.BackgroundProperty, "Badge");
            var num = Text((index + 1).ToString(CultureInfo.InvariantCulture), 12, "TextSecondary");
            num.FontWeight = FontWeights.SemiBold;
            num.HorizontalAlignment = HorizontalAlignment.Center;
            num.VerticalAlignment = VerticalAlignment.Center;
            num.TextWrapping = TextWrapping.NoWrap;
            badge.Child = num;
            g.Children.Add(badge);

            // file icon
            var img = new Image { Width = 32, Height = 32, Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center };
            img.Source = FileIcon(path);
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            Grid.SetColumn(img, 1);
            g.Children.Add(img);

            // names
            var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            var name = Text(Path.GetFileName(path.TrimEnd('\\')), 14, "TextPrimary");
            name.TextWrapping = TextWrapping.NoWrap;
            name.TextTrimming = TextTrimming.CharacterEllipsis;
            texts.Children.Add(name);
            var folder = Text(Path.GetDirectoryName(path) ?? path, 12, "TextSecondary");
            folder.TextWrapping = TextWrapping.NoWrap;
            folder.TextTrimming = TextTrimming.CharacterEllipsis;
            texts.Children.Add(folder);
            var missing = Text("Not found right now. It's skipped until it's available again.", 12, "Caution");
            missing.Visibility = Visibility.Collapsed;
            missing.Margin = new Thickness(0, 2, 0, 0);
            texts.Children.Add(missing);
            missingLabels.Add(missing);
            texts.ToolTip = path;
            Grid.SetColumn(texts, 2);
            g.Children.Add(texts);

            // actions
            var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var up = MakeIconButton("\uE74A", "Move up");
            up.IsEnabled = index > 0;
            up.Click += delegate { Move(index, -1); };
            var down = MakeIconButton("\uE74B", "Move down");
            down.IsEnabled = index < config.Pins.Count - 1;
            down.Click += delegate { Move(index, 1); };
            var open = MakeIconButton("\uE838", "Show in File Explorer");
            open.Click += delegate { ShowInExplorer(path); };
            var remove = MakeIconButton("\uE711", "Remove pin");
            remove.Click += delegate { RemoveAt(index); };
            actions.Children.Add(up);
            actions.Children.Add(down);
            actions.Children.Add(open);
            actions.Children.Add(remove);
            Grid.SetColumn(actions, 3);
            g.Children.Add(actions);

            var card = Card(g);
            card.Padding = new Thickness(14, 10, 10, 10);
            card.MinHeight = 64;
            return card;
        }

        ImageSource FileIcon(string path)
        {
            string ext = Path.GetExtension(path);
            if (string.IsNullOrEmpty(ext)) ext = ".";
            ImageSource cached;
            if (iconCache.TryGetValue(ext, out cached)) return cached;
            ImageSource result = null;
            try
            {
                // USEFILEATTRIBUTES: decide by extension only, so this never touches a slow or offline drive.
                var info = new Native.SHFILEINFO();
                IntPtr r = Native.SHGetFileInfo("file" + ext, 0x80, ref info, (uint)Marshal.SizeOf(typeof(Native.SHFILEINFO)), 0x100 | 0x10);
                if (r != IntPtr.Zero && info.hIcon != IntPtr.Zero)
                {
                    try
                    {
                        var bmp = Imaging.CreateBitmapSourceFromHIcon(info.hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                        bmp.Freeze();
                        result = bmp;
                    }
                    finally { Native.DestroyIcon(info.hIcon); }
                }
            }
            catch (Exception ex) { Util.Log("gui", "Icon for " + ext + ": " + ex.Message); }
            iconCache[ext] = result;
            return result;
        }

        void Move(int index, int delta)
        {
            int j = index + delta;
            if (j < 0 || j >= config.Pins.Count) return;
            var t = config.Pins[index];
            config.Pins[index] = config.Pins[j];
            config.Pins[j] = t;
            SaveAndApply();
        }

        void RemoveAt(int index)
        {
            if (index < 0 || index >= config.Pins.Count) return;
            config.Pins.RemoveAt(index);
            SaveAndApply();
        }

        void AddPaths(IEnumerable<string> paths)
        {
            int added = 0;
            foreach (var p in paths)
            {
                if (string.IsNullOrWhiteSpace(p)) continue;
                if (config.Pins.Any(x => string.Equals(x, p, StringComparison.OrdinalIgnoreCase))) continue;
                if (string.Equals(Path.GetExtension(p), ".lnk", StringComparison.OrdinalIgnoreCase)) continue;
                config.Pins.Add(p);
                added++;
            }
            if (added > 0) SaveAndApply();
        }

        void BrowseForFiles()
        {
            var dlg = new OpenFileDialog();
            dlg.Title = "Choose files to pin";
            dlg.Multiselect = true;
            dlg.CheckFileExists = true;
            dlg.DereferenceLinks = true;
            dlg.Filter = "All files (*.*)|*.*";
            if (config.Pins.Count > 0)
            {
                try
                {
                    string d = Path.GetDirectoryName(config.Pins[config.Pins.Count - 1]);
                    if (!string.IsNullOrEmpty(d)) dlg.InitialDirectory = d;
                }
                catch { }
            }
            if (dlg.ShowDialog(this) == true) AddPaths(dlg.FileNames);
        }

        void OnDragOver(object sender, DragEventArgs e)
        {
            e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Link : DragDropEffects.None;
            e.Handled = true;
        }

        void OnDrop(object sender, DragEventArgs e)
        {
            var files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files != null) AddPaths(files);
            e.Handled = true;
        }

        void SaveAndApply()
        {
            try
            {
                config.Save();
                Signals.Fire(Names.ReloadEvent);
            }
            catch (Exception ex)
            {
                Util.Log("gui", "Save failed: " + ex);
                MessageBox.Show(this, "Couldn't save your pins:\n\n" + ex.Message, "PinStart", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            RebuildPins();
        }

        // ================================================================ agent control

        void OnRunToggle(bool on)
        {
            if (updating) return;
            suppressStatusUntil = DateTime.UtcNow.AddSeconds(4);
            if (on)
            {
                if (!File.Exists(Paths.AgentPath))
                {
                    MessageBox.Show(this, Names.AgentExe + " wasn't found. It needs to be in the same folder as PinStart.exe.",
                                    "PinStart", MessageBoxButton.OK, MessageBoxImage.Error);
                    SetToggle(runToggle, false);
                    return;
                }
                try
                {
                    Process.Start(new ProcessStartInfo(Paths.AgentPath) { UseShellExecute = false, WorkingDirectory = Paths.AppDir });
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "Couldn't start the agent:\n\n" + ex.Message, "PinStart", MessageBoxButton.OK, MessageBoxImage.Error);
                    SetToggle(runToggle, false);
                }
            }
            else
            {
                Signals.Fire(Names.QuitEvent);
            }
            RefreshStatusSoon();
        }

        void OnStartupToggle(bool on)
        {
            if (updating) return;
            try
            {
                Startup.Set(on);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Couldn't change the startup setting:\n\n" + ex.Message, "PinStart", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            // Turning on startup but leaving the agent off would be confusing, so start it too.
            if (on && !Signals.AgentRunning() && File.Exists(Paths.AgentPath)) SetToggleAndFire(runToggle, true);
            RefreshStatus();
        }

        void ResetNow()
        {
            if (!Signals.Fire(Names.ResetEvent))
                MessageBox.Show(this, "The agent isn't running. Turn on \"Keep files pinned\" first.", "PinStart");
            RefreshStatusSoon();
        }

        void SetToggle(CheckBox t, bool value)
        {
            updating = true;
            try { t.IsChecked = value; }
            finally { updating = false; }
        }

        static void SetToggleAndFire(CheckBox t, bool value)
        {
            t.IsChecked = value; // raises Checked/Unchecked, which runs the handler
        }

        void RefreshStatusSoon()
        {
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
            t.Tick += delegate { t.Stop(); RefreshStatus(); };
            t.Start();
        }

        void RefreshStatus()
        {
            bool running = Signals.AgentRunning();
            if (DateTime.UtcNow >= suppressStatusUntil) SetToggle(runToggle, running);
            SetToggle(startupToggle, Startup.IsEnabled());
            resetButton.IsEnabled = running;

            if (running)
            {
                var st = Util.ReadStatus();
                string text = "Running. Watching your Recent folder for changes.";
                string last;
                DateTime when;
                if (st.TryGetValue("lastReset", out last) &&
                    DateTime.TryParse(last, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out when))
                {
                    string time = when.Date == DateTime.Today ? when.ToString("HH:mm:ss") : when.ToString("d MMM, HH:mm");
                    text = "Running. Last reset at " + time;
                    string pinned;
                    if (st.TryGetValue("pinned", out pinned)) text += " · " + pinned + " pinned";
                    text += ".";
                }
                runDesc.Text = text;
            }
            else
            {
                runDesc.Text = "Stopped. Your Recent folder isn't being reset.";
            }

            // Things worth shouting about
            string problem = null;
            if (!File.Exists(Paths.AgentPath))
                problem = Names.AgentExe + " is missing from " + Paths.AppDir + ". It needs to be in the same folder as PinStart.exe.";
            else if (Startup.IsEnabled() && Startup.PointsElsewhere())
                problem = "\"Start with Windows\" points to a different copy of PinStart. Turn it off and on again to use this one.";
            problemText.Text = problem ?? "";
            problemCard.Visibility = problem == null ? Visibility.Collapsed : Visibility.Visible;
        }

        // ================================================================ shell helpers

        void OpenPath(string path)
        {
            try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
            catch (Exception ex) { MessageBox.Show(this, "Couldn't open " + path + "\n\n" + ex.Message, "PinStart"); }
        }

        void ShowInExplorer(string path)
        {
            try
            {
                if (File.Exists(path)) Process.Start("explorer.exe", "/select,\"" + path + "\"");
                else
                {
                    string d = Path.GetDirectoryName(path);
                    if (d != null && Directory.Exists(d)) Process.Start("explorer.exe", "\"" + d + "\"");
                    else MessageBox.Show(this, "That location isn't available right now:\n\n" + path, "PinStart");
                }
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "PinStart"); }
        }
    }

    static class Native
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct MARGINS { public int Left, Right, Top, Bottom; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct SHFILEINFO
        {
            public IntPtr hIcon;
            public int iIcon;
            public uint dwAttributes;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szDisplayName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string szTypeName;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct OSVERSIONINFOEX
        {
            public int dwOSVersionInfoSize, dwMajorVersion, dwMinorVersion, dwBuildNumber, dwPlatformId;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szCSDVersion;
            public ushort wServicePackMajor, wServicePackMinor, wSuiteMask;
            public byte wProductType, wReserved;
        }

        [DllImport("dwmapi.dll")]
        public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        [DllImport("dwmapi.dll")]
        public static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref MARGINS margins);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr SHGetFileInfo(string path, uint attributes, ref SHFILEINFO info, uint size, uint flags);

        [DllImport("user32.dll")]
        public static extern bool DestroyIcon(IntPtr hIcon);

        [DllImport("user32.dll")]
        static extern bool SetForegroundWindow(IntPtr hwnd);

        [DllImport("user32.dll")]
        static extern bool ShowWindow(IntPtr hwnd, int cmd);

        [DllImport("user32.dll")]
        static extern bool IsIconic(IntPtr hwnd);

        [DllImport("ntdll.dll")]
        static extern int RtlGetVersion(ref OSVERSIONINFOEX info);

        public static int OsBuild()
        {
            try
            {
                var v = new OSVERSIONINFOEX();
                v.dwOSVersionInfoSize = Marshal.SizeOf(typeof(OSVERSIONINFOEX));
                if (RtlGetVersion(ref v) == 0) return v.dwBuildNumber;
            }
            catch { }
            return Environment.OSVersion.Version.Build;
        }

        public static void ActivateOtherInstance()
        {
            try
            {
                int me = Process.GetCurrentProcess().Id;
                foreach (var p in Process.GetProcessesByName("PinStart"))
                {
                    if (p.Id == me) continue;
                    IntPtr h = p.MainWindowHandle;
                    if (h == IntPtr.Zero) continue;
                    if (IsIconic(h)) ShowWindow(h, 9); // SW_RESTORE
                    SetForegroundWindow(h);
                    return;
                }
            }
            catch { }
        }
    }
}
