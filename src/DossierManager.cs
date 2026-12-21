using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace NiHubNative
{
    public sealed class DossierManager : Grid
    {
        static SolidColorBrush ColorOf(string hex)
        {
            var b = (SolidColorBrush)new BrushConverter().ConvertFromString(hex);
            b.Freeze();
            return b;
        }

        static readonly Brush Paper = ColorOf("#F2EEE4");
        static readonly Brush Sheet = ColorOf("#FBF7EE");
        static readonly Brush Inset = ColorOf("#E7E1D3");
        static readonly Brush Ink = ColorOf("#1B1812");
        static readonly Brush Secondary = ColorOf("#4A4234");
        static readonly Brush Muted = ColorOf("#6B6251");
        static readonly Brush Stamp = ColorOf("#D8491D");
        static readonly Brush Deep = ColorOf("#B23A12");
        static readonly Brush Good = ColorOf("#1C6B3A");
        static readonly Brush GoodBg = ColorOf("#E3EFE5");
        static readonly Brush Rule = ColorOf("#941B1812");
        static readonly Brush Faint = ColorOf("#331B1812");
        static readonly Brush RailRule = ColorOf("#44F2EEE4");
        static readonly Brush RailText = ColorOf("#D9F2EEE4");
        static readonly FontFamily Mono = new FontFamily("Cascadia Mono, Consolas");

        readonly IList<NativeWidget> widgets;
        readonly NativeStore store;
        readonly Func<bool> save;
        readonly TextBlock heading;
        readonly TextBlock subtitle;
        readonly TextBlock index;
        readonly TextBlock count;
        readonly TextBox search;
        readonly Button mine;
        readonly Button preferences;
        readonly Button refresh;
        readonly Border searchFrame;
        readonly WrapPanel filterBar;
        readonly ScrollViewer viewport;
        readonly UniformGrid cards;
        readonly StackPanel body;
        readonly Border sidebar;
        readonly ColumnDefinition railWidth;
        readonly TextBlock brandSub;
        readonly TextBlock hostText;
        readonly StackPanel brandWords;
        readonly Dictionary<NativeWidget, FrameworkElement> entries = new Dictionary<NativeWidget, FrameworkElement>();
        readonly Dictionary<string, Button> filterButtons = new Dictionary<string, Button>();
        string activeCategory = "all";
        bool showingPrefs;

        public DossierManager(IList<NativeWidget> source, NativeStore storage, Func<bool> persist)
        {
            widgets = source;
            store = storage;
            save = persist;
            FlowDirection = FlowDirection.RightToLeft;
            Background = PaperBrush();
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            railWidth = new ColumnDefinition { Width = new GridLength(236) };
            ColumnDefinitions.Add(railWidth);
            ColumnDefinitions.Add(new ColumnDefinition());

            var rail = new DockPanel { LastChildFill = true };
            sidebar = new Border { Background = Ink, Padding = new Thickness(13, 16, 13, 14), Child = rail };
            Children.Add(sidebar);
            var brand = new StackPanel { Orientation = Orientation.Horizontal };
            var iconPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "hub.ico");
            if (File.Exists(iconPath))
            {
                try
                {
                    var logo = new Image { Width = 36, Height = 36, Source = new BitmapImage(new Uri(iconPath)), Margin = new Thickness(0, 0, 10, 0) };
                    RenderOptions.SetBitmapScalingMode(logo, BitmapScalingMode.NearestNeighbor);
                    brand.Children.Add(logo);
                }
                catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex.Message); }
            }
            brandWords = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var word = Label("NiHUB", 16, Sheet, true);
            word.FontFamily = new FontFamily("Arial Black, Segoe UI");
            word.FlowDirection = FlowDirection.LeftToRight;
            word.HorizontalAlignment = HorizontalAlignment.Left;
            brandWords.Children.Add(word);
            brandSub = Label("میزبان بومی گجت‌ها", 11, RailText, false);
            brandWords.Children.Add(brandSub);
            brand.Children.Add(brandWords);
            var brandBox = new Border { BorderBrush = RailRule, BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(2, 0, 2, 14), Margin = new Thickness(0, 0, 0, 18), Child = brand };
            DockPanel.SetDock(brandBox, Dock.Top);
            rail.Children.Add(brandBox);

            var bottom = new StackPanel();
            hostText = Label("میزبان بومی فعال است", 11.5, Sheet, false);
            var host = new StackPanel { Orientation = Orientation.Horizontal };
            host.Children.Add(new Border { Background = ColorOf("#5FD08A"), Width = 8, Height = 8, CornerRadius = new CornerRadius(4), Margin = new Thickness(0, 0, 8, 0) });
            host.Children.Add(hostText);
            bottom.Children.Add(new Border { BorderBrush = RailRule, BorderThickness = new Thickness(1), Background = ColorOf("#10F2EEE4"), Padding = new Thickness(9, 8, 9, 8), Child = host, Margin = new Thickness(0, 0, 0, 8) });
            var exit = ActionButton("خروج", false, delegate
            {
                var owner = Window.GetWindow(this);
                if (MessageBox.Show(owner, "میزبان بومی و گجت‌های آن بسته شوند؟", "NiHUB Native", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes) NativeApp.Quit();
            });
            exit.Background = Brushes.Transparent;
            exit.Foreground = Sheet;
            exit.BorderBrush = RailRule;
            exit.ToolTip = "خروج از NiHUB Native";
            bottom.Children.Add(exit);
            var footer = new Border { BorderBrush = RailRule, BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(0, 11, 0, 0), Child = bottom };
            DockPanel.SetDock(footer, Dock.Bottom);
            rail.Children.Add(footer);

            var nav = new StackPanel();
            mine = ActionButton("گجت‌های من", false, delegate { SelectPage(false); });
            preferences = ActionButton("تنظیمات", false, delegate { SelectPage(true); });
            mine.Height = preferences.Height = 42;
            mine.Margin = new Thickness(0, 0, 0, 5);
            mine.ToolTip = "گجت‌های من";
            preferences.ToolTip = "تنظیمات";
            count = Label(Persian.Digits(widgets.Count), 11, Ink, true);
            nav.Children.Add(mine);
            nav.Children.Add(preferences);
            rail.Children.Add(nav);

            var main = new DockPanel { LastChildFill = true };
            Grid.SetColumn(main, 1);
            Children.Add(main);

            var headerStack = new StackPanel();
            var header = new Grid();
            header.ColumnDefinitions.Add(new ColumnDefinition());
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var titles = new StackPanel();
            index = Label("NIHUB · DOSSIER / GADGET INDEX", 10, Deep, true);
            index.FontFamily = Mono;
            index.FlowDirection = FlowDirection.LeftToRight;
            index.HorizontalAlignment = HorizontalAlignment.Left;
            var eyebrow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
            eyebrow.Children.Add(new Border { Width = 7, Height = 7, Background = Stamp, Margin = new Thickness(0, 0, 6, 0) });
            eyebrow.Children.Add(index);
            titles.Children.Add(eyebrow);
            heading = Label("گجت‌های من", 23, Ink, true);
            titles.Children.Add(heading);
            subtitle = Label("", 12, Muted, false);
            subtitle.Margin = new Thickness(0, 2, 0, 0);
            titles.Children.Add(subtitle);
            header.Children.Add(titles);

            var tools = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Bottom };
            Grid.SetColumn(tools, 1);
            search = new TextBox { Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = Ink, FontFamily = Theme.Font, FontSize = 12.5, VerticalContentAlignment = VerticalAlignment.Center, Padding = new Thickness(9, 0, 9, 0), MinWidth = 135, CaretBrush = Deep };
            search.TextChanged += delegate { Filter(); };
            var searchGrid = new Grid();
            var placeholder = Label("جست‌وجو…", 12.5, Muted, false);
            placeholder.IsHitTestVisible = false;
            placeholder.VerticalAlignment = VerticalAlignment.Center;
            placeholder.Margin = new Thickness(9, 0, 9, 0);
            searchGrid.Children.Add(placeholder);
            searchGrid.Children.Add(search);
            search.TextChanged += delegate { placeholder.Visibility = search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; };
            searchFrame = new Border { Width = 224, Height = 34, Background = Sheet, BorderThickness = new Thickness(1), BorderBrush = Rule, Child = searchGrid };
            search.GotKeyboardFocus += delegate { searchFrame.BorderBrush = Ink; };
            search.LostKeyboardFocus += delegate { searchFrame.BorderBrush = Rule; };
            tools.Children.Add(searchFrame);
            refresh = ActionButton("به‌روزرسانی", false, delegate { Reload(); });
            refresh.Margin = new Thickness(8, 0, 0, 0);
            tools.Children.Add(refresh);
            header.Children.Add(tools);
            headerStack.Children.Add(header);

            filterBar = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
            AddFilterChip("all", "همه");
            AddFilterChip("running", "در حال اجرا");
            AddFilterChip("time", "ساعت و تقویم");
            AddFilterChip("system", "سیستم");
            AddFilterChip("tools", "ابزار و صدا");
            headerStack.Children.Add(filterBar);

            var headerBox = new Border { Padding = new Thickness(22, 14, 22, 11), BorderBrush = Ink, BorderThickness = new Thickness(0, 0, 0, 2), Child = headerStack };
            DockPanel.SetDock(headerBox, Dock.Top);
            main.Children.Add(headerBox);

            cards = new UniformGrid { Columns = 2, Rows = 0, HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Top };
            body = new StackPanel { Margin = new Thickness(16.5, 8.5, 16.5, 16.5) };
            viewport = new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, CanContentScroll = false };
            main.Children.Add(viewport);
            SizeChanged += delegate(object sender, SizeChangedEventArgs e) { if (e.WidthChanged) Responsive(); };
            UpdateFilterStyles();
            SelectPage(false);
        }

        void AddFilterChip(string key, string label)
        {
            var btn = ActionButton(label, false, delegate
            {
                activeCategory = key;
                UpdateFilterStyles();
                Filter();
            });
            btn.Height = 27;
            btn.FontSize = 11.5;
            btn.Padding = new Thickness(10, 2, 10, 2);
            btn.Margin = new Thickness(0, 0, 6, 4);
            filterButtons[key] = btn;
            filterBar.Children.Add(btn);
        }

        void UpdateFilterStyles()
        {
            foreach (var pair in filterButtons)
            {
                bool active = pair.Key == activeCategory;
                pair.Value.Background = active ? Ink : Sheet;
                pair.Value.Foreground = active ? Sheet : Secondary;
                pair.Value.BorderBrush = active ? Ink : Faint;
            }
        }

        static Brush PaperBrush()
        {
            var drawing = new DrawingGroup();
            drawing.Children.Add(new GeometryDrawing(Paper, null, new RectangleGeometry(new Rect(0, 0, 26, 26))));
            var pen = new Pen(ColorOf("#0C1B1812"), 1);
            drawing.Children.Add(new GeometryDrawing(null, pen, new LineGeometry(new Point(0.5, 0), new Point(0.5, 26))));
            drawing.Children.Add(new GeometryDrawing(null, pen, new LineGeometry(new Point(0, 0.5), new Point(26, 0.5))));
            drawing.Freeze();
            var brush = new DrawingBrush(drawing) { TileMode = TileMode.Tile, Viewport = new Rect(0, 0, 26, 26), ViewportUnits = BrushMappingMode.Absolute, Stretch = Stretch.Fill };
            brush.Freeze();
            return brush;
        }

        static TextBlock Label(string text, double size, Brush brush, bool bold)
        {
            return Theme.Label(text, size, brush, bold);
        }

        static Button ActionButton(string caption, bool primary, Action action)
        {
            var button = new Button { Content = caption, FontFamily = Theme.Font, FontSize = 12, FontWeight = FontWeights.Bold, Foreground = primary ? Sheet : Ink, Background = primary ? Deep : Sheet, BorderBrush = primary ? Deep : Rule, BorderThickness = new Thickness(1), Height = 34, Padding = new Thickness(11, 3, 11, 3), Cursor = Cursors.Hand, HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center };
            var template = new ControlTemplate(typeof(Button));
            var frame = new FrameworkElementFactory(typeof(Border));
            frame.Name = "Frame";
            frame.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            frame.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
            frame.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
            frame.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
            var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            frame.AppendChild(presenter);
            template.VisualTree = frame;
            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BorderBrushProperty, Stamp, "Frame"));
            template.Triggers.Add(hover);
            var pressed = new Trigger { Property = ButtonBase.IsPressedProperty, Value = true };
            pressed.Setters.Add(new Setter(UIElement.OpacityProperty, 0.72, "Frame"));
            template.Triggers.Add(pressed);
            var focus = new Trigger { Property = UIElement.IsKeyboardFocusedProperty, Value = true };
            focus.Setters.Add(new Setter(Border.BorderBrushProperty, Stamp, "Frame"));
            template.Triggers.Add(focus);
            button.Template = template;
            button.Click += delegate { action(); };
            return button;
        }

        void Responsive()
        {
            bool narrow = ActualWidth > 0 && ActualWidth <= 920;
            double desiredRail = narrow ? 82 : 236;
            if (railWidth.Width.Value != desiredRail) railWidth.Width = new GridLength(desiredRail);
            brandWords.Visibility = hostText.Visibility = narrow ? Visibility.Collapsed : Visibility.Visible;
            mine.Content = narrow ? Persian.Digits(widgets.Count) : "گجت‌های من   " + count.Text;
            preferences.Content = narrow ? "تنظیم" : "تنظیمات";
            mine.Padding = preferences.Padding = new Thickness(narrow ? 2 : 10, 3, narrow ? 2 : 10, 3);
            searchFrame.Width = ActualWidth > 0 && ActualWidth < 1040 ? 156 : 224;
            FitCards();
        }

        void FitCards()
        {
            if (ActualWidth <= 0) return;
            double usable = ActualWidth - railWidth.Width.Value - 33 - SystemParameters.VerticalScrollBarWidth;
            int columns = Math.Max(1, (int)Math.Floor(usable / 318.0));
            if (cards.Columns != columns) cards.Columns = columns;
        }

        void SelectPage(bool prefs)
        {
            showingPrefs = prefs;
            foreach (Button b in new[] { mine, preferences })
            {
                bool selected = (b == preferences) == prefs;
                b.Background = selected ? Paper : Brushes.Transparent;
                b.Foreground = selected ? Ink : RailText;
                b.BorderBrush = selected ? Stamp : RailRule;
                b.BorderThickness = selected ? new Thickness(1, 1, 4, 1) : new Thickness(1);
            }
            heading.Text = prefs ? "تنظیمات" : "گجت‌های من";
            index.Text = prefs ? "NIHUB · DOSSIER / PREFERENCES" : "NIHUB · DOSSIER / GADGET INDEX";
            searchFrame.Visibility = prefs ? Visibility.Collapsed : Visibility.Visible;
            filterBar.Visibility = prefs ? Visibility.Collapsed : Visibility.Visible;
            viewport.ScrollToTop();
            Reload();
        }

        public void Reload()
        {
            body.Children.Clear();
            cards.Children.Clear();
            entries.Clear();
            count.Text = Persian.Digits(widgets.Count);
            if (showingPrefs)
            {
                subtitle.Text = "رفتار میزبان، ظاهر گجت‌ها و وضعیت اجرا";
                body.Children.Add(PreferencesView());
            }
            else
            {
                foreach (NativeWidget widget in widgets)
                {
                    FrameworkElement card = WidgetCard(widget);
                    entries.Add(widget, card);
                    cards.Children.Add(card);
                }
                body.Children.Add(cards);
                Filter();
            }
            Responsive();
        }

        void Filter()
        {
            if (showingPrefs) return;
            string query = search.Text.Trim().Replace('ي', 'ی').Replace('ك', 'ک');
            int matches = 0;
            foreach (var pair in entries)
            {
                NativeWidget w = pair.Key;
                string key = (w.Title + " " + w.Id).Replace('ي', 'ی').Replace('ك', 'ک');
                bool textOk = key.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
                bool catOk = activeCategory == "all"
                    || (activeCategory == "running" && w.IsVisible)
                    || String.Equals(w.Category, activeCategory, StringComparison.OrdinalIgnoreCase);
                bool visible = textOk && catOk;
                pair.Value.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
                if (visible) matches++;
            }
            while (body.Children.Count > 1) body.Children.RemoveAt(1);
            if (matches == 0)
            {
                var empty = Label("چیزی با این فیلتر پیدا نشد", 14, Secondary, true);
                empty.HorizontalAlignment = HorizontalAlignment.Center;
                body.Children.Add(new Border { Background = Sheet, BorderBrush = Rule, BorderThickness = new Thickness(1), Padding = new Thickness(20, 40, 20, 40), Child = empty });
            }
            UpdateSummary();
        }

        void UpdateSummary()
        {
            if (showingPrefs) return;
            subtitle.Text = Persian.Digits(widgets.Count) + " گجت در فهرست · " + Persian.Digits(widgets.Count(w => w.IsVisible)) + " در حال اجرا";
        }

        static Brush CategoryTint(string category)
        {
            if (category == "time") return ColorOf("#1E4E68");
            if (category == "tools") return ColorOf("#8A3A15");
            return ColorOf("#2C5E3B");
        }

        FrameworkElement WidgetCard(NativeWidget widget)
        {
            var stack = new StackPanel();
            var header = new DockPanel();
            var tile = new Border { Width = 38, Height = 38, Background = CategoryTint(widget.Category), BorderBrush = Ink, BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 10, 0) };
            var monogram = Label(widget.Id.Substring(0, Math.Min(2, widget.Id.Length)).ToUpperInvariant(), 14, Sheet, true);
            monogram.FontFamily = Mono;
            monogram.FlowDirection = FlowDirection.LeftToRight;
            monogram.VerticalAlignment = VerticalAlignment.Center;
            monogram.HorizontalAlignment = HorizontalAlignment.Center;
            tile.Child = monogram;
            // In WPF RightToLeft, Dock.Left is inline-start (visual RIGHT).
            DockPanel.SetDock(tile, Dock.Left);
            header.Children.Add(tile);
            var info = new StackPanel();
            info.Children.Add(Label(widget.Title, 13.5, Ink, true));
            var status = Label("", 11, Muted, false);
            var pill = new Border { Padding = new Thickness(6, 1, 6, 1), BorderThickness = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 4, 0, 0), Child = status };
            info.Children.Add(pill);
            header.Children.Add(info);
            stack.Children.Add(header);

            var sizeRow = new DockPanel { Margin = new Thickness(0, 12, 0, 10) };
            var sizeLabel = Label("اندازه", 11, Muted, false);
            sizeLabel.VerticalAlignment = VerticalAlignment.Center;
            sizeLabel.Margin = new Thickness(0, 0, 8, 0);
            DockPanel.SetDock(sizeLabel, Dock.Left);
            sizeRow.Children.Add(sizeLabel);
            var pct = Label("", 11.5, Deep, true);
            pct.MinWidth = 44;
            pct.TextAlignment = TextAlignment.Right;
            pct.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(pct, Dock.Right);
            sizeRow.Children.Add(pct);
            var range = new Slider { Minimum = 50, Maximum = Math.Max(150, Math.Round(widget.Position.Scale * 100)), TickFrequency = 5, IsSnapToTickEnabled = true, IsMoveToPointEnabled = true, Value = Math.Round(widget.Position.Scale * 100), VerticalAlignment = VerticalAlignment.Center, Foreground = Stamp };
            pct.Text = Persian.Digits((int)range.Value) + "٪";
            range.ValueChanged += delegate
            {
                pct.Text = Persian.Digits((int)range.Value) + "٪";
                widget.SetScalePercent((int)range.Value);
            };
            sizeRow.Children.Add(range);
            stack.Children.Add(sizeRow);

            var buttons = new WrapPanel { Orientation = Orientation.Horizontal };
            var toggle = ActionButton("", true, delegate { });
            var pin = ActionButton("", false, delegate { });
            var reset = ActionButton("پیش‌فرض", false, delegate { range.Value = 100; });
            toggle.Height = pin.Height = reset.Height = 30;
            toggle.MinWidth = 54;
            toggle.Padding = pin.Padding = reset.Padding = new Thickness(8, 2, 8, 2);
            toggle.Margin = pin.Margin = reset.Margin = new Thickness(0, 0, 5, 4);
            buttons.Children.Add(toggle);
            buttons.Children.Add(pin);
            buttons.Children.Add(reset);
            if (widget.HasSettings)
            {
                var cfg = ActionButton("تنظیمات", false, delegate { widget.OpenSettings(); });
                cfg.Height = 30;
                cfg.Padding = new Thickness(8, 2, 8, 2);
                cfg.Margin = new Thickness(0, 0, 5, 4);
                cfg.BorderBrush = Stamp;
                cfg.Foreground = Deep;
                buttons.Children.Add(cfg);
            }
            stack.Children.Add(buttons);

            var outer = new Border { Background = Sheet, BorderBrush = Ink, BorderThickness = new Thickness(1), Margin = new Thickness(5.5), Padding = new Thickness(12, 11, 12, 8), Child = stack, VerticalAlignment = VerticalAlignment.Top };
            Action sync = delegate
            {
                bool active = widget.IsVisible;
                status.Text = active ? "در حال اجرا" : "بسته";
                status.Foreground = active ? Good : Secondary;
                pill.Background = active ? GoodBg : Inset;
                pill.BorderBrush = active ? Good : Faint;
                toggle.Content = active ? "بستن" : "اجرا";
                toggle.Foreground = active ? Ink : Sheet;
                toggle.Background = active ? Sheet : Deep;
                toggle.BorderBrush = active ? Rule : Deep;
                pin.Content = widget.Position.Pinned ? "آزاد" : "سنجاق";
                UpdateSummary();
            };
            toggle.Click += delegate
            {
                if (widget.IsVisible) { widget.Enabled = false; widget.Hide(); }
                else widget.ShowWidget();
                save();
                sync();
            };
            pin.Click += delegate
            {
                widget.Position.Pinned = !widget.Position.Pinned;
                widget.Topmost = widget.Position.Pinned;
                save();
                sync();
            };
            DependencyPropertyChangedEventHandler visibility = delegate { sync(); };
            outer.Loaded += delegate { widget.IsVisibleChanged -= visibility; widget.IsVisibleChanged += visibility; sync(); };
            outer.Unloaded += delegate { widget.IsVisibleChanged -= visibility; };
            sync();
            return outer;
        }

        UIElement PreferencesView()
        {
            var panel = new StackPanel { Margin = new Thickness(5.5), MaxWidth = 980, HorizontalAlignment = HorizontalAlignment.Stretch };
            var behavior = new StackPanel();
            behavior.Children.Add(Label("رفتار میزبان", 13, Deep, true));
            var onTop = new CheckBox { Content = "همیشه روی پنجره‌ها", IsChecked = widgets.Count > 0 && widgets.All(w => w.Position.Pinned), Foreground = Ink, FontFamily = Theme.Font, FontSize = 13, Margin = new Thickness(0, 14, 0, 12), Padding = new Thickness(8, 0, 8, 0) };
            onTop.Click += delegate
            {
                foreach (NativeWidget w in widgets) { w.Position.Pinned = onTop.IsChecked == true; w.Topmost = w.Position.Pinned; }
                save();
            };
            behavior.Children.Add(onTop);
            var seconds = new CheckBox { Content = "نمایش ثانیه در ساعت", IsChecked = store.Data.ShowSeconds, Foreground = Ink, FontFamily = Theme.Font, FontSize = 13, Margin = new Thickness(0, 4, 0, 12), Padding = new Thickness(8, 0, 8, 0) };
            seconds.Click += delegate { store.Data.ShowSeconds = seconds.IsChecked == true; save(); };
            behavior.Children.Add(seconds);
            panel.Children.Add(Box(behavior));

            var appearance = new StackPanel();
            appearance.Children.Add(Label("ظاهر گجت‌ها", 13, Deep, true));
            var fontLabel = Label("اندازهٔ قلم یادداشت: " + Persian.Digits(store.Data.NoteFontSize), 12, Secondary, false);
            fontLabel.Margin = new Thickness(0, 12, 0, 4);
            appearance.Children.Add(fontLabel);
            var fontSize = new Slider { Minimum = 11, Maximum = 28, Value = store.Data.NoteFontSize, TickFrequency = 1, IsSnapToTickEnabled = true, IsMoveToPointEnabled = true };
            fontSize.ValueChanged += delegate
            {
                store.Data.NoteFontSize = (int)fontSize.Value;
                fontLabel.Text = "اندازهٔ قلم یادداشت: " + Persian.Digits(store.Data.NoteFontSize);
                foreach (var note in widgets.OfType<NotesWidget>()) note.ApplyFontSize(store.Data.NoteFontSize);
            };
            fontSize.LostMouseCapture += delegate { save(); };
            fontSize.LostKeyboardFocus += delegate { save(); };
            appearance.Children.Add(fontSize);
            panel.Children.Add(Box(appearance));

            var state = new StackPanel();
            state.Children.Add(Label("وضعیت", 13, Deep, true));
            state.Children.Add(Label("گجت‌های باز: " + Persian.Digits(widgets.Count(w => w.IsVisible)), 12, Secondary, false));
            state.Children.Add(Label("نسخه: NiHUB Native 2.1 (مستقل و بدون WebView2)", 12, Secondary, false));
            var path = Label(store.FileName, 11, Muted, false);
            path.FlowDirection = FlowDirection.LeftToRight;
            path.FontFamily = Mono;
            path.TextWrapping = TextWrapping.Wrap;
            path.ToolTip = store.FileName;
            state.Children.Add(path);
            var impBtn = new Button
            {
                Content = "درون‌ریزی چیدمان و تنظیمات از نسخه قبلی (GadgetHub)",
                FontFamily = Theme.Font, FontSize = 11.5, FontWeight = FontWeights.SemiBold,
                Background = Theme.Accent, Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(12, 6, 12, 6),
                Margin = new Thickness(0, 10, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Left,
                Cursor = System.Windows.Input.Cursors.Hand
            };
            impBtn.Click += delegate
            {
                int count = LegacyImporter.ImportReadOnly(store, widgets);
                save();
                foreach (NativeWidget w in widgets)
                {
                    if (w.Enabled) w.ShowWidget();
                    else if (w.IsVisible) w.Hide();
                }
                MessageBox.Show(
                    count > 0 ? ("چیدمان و تنظیمات " + Persian.Digits(count) + " ویجت از نسخه قبلی (GadgetHub) با موفقیت وارد شد.") : "فایل تنظیمات نسخه قبلی (AppData\\Roaming\\GadgetHub\\settings.json) یافت نشد.",
                    "درون‌ریزی از نسخه قبلی", MessageBoxButton.OK, MessageBoxImage.Information);
            };
            state.Children.Add(impBtn);
            panel.Children.Add(Box(state));
            return panel;
        }

        static Border Box(UIElement content)
        {
            return new Border { Background = Sheet, BorderBrush = Rule, BorderThickness = new Thickness(1), Padding = new Thickness(14), Margin = new Thickness(0, 0, 0, 11), Child = content };
        }
    }
}
