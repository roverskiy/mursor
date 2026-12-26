using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Kotik
{
    /// <summary>Общий вид окон: тёплые цвета, круглые углы, свои кнопки и переключатели.</summary>
    static class Look
    {
        public static Brush Of(string c) { var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(c)); b.Freeze(); return b; }
        public static readonly Brush Paper = Of("#FFF8EE"), Card = Of("#FFFFFF"), Ink = Of("#3B2E2A"), Faint = Of("#76645A"), Edge = Of("#EFDFCB"), Sky = Of("#DFE8FB"), Warm = Of("#DC7430");

        const string Styles = @"<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
<Style x:Key='Focus'><Setter Property='Control.Template'><Setter.Value><ControlTemplate><Border CornerRadius='12' BorderThickness='2' BorderBrush='#5B78C7' Margin='-3'/></ControlTemplate></Setter.Value></Setter></Style>
<Style TargetType='CheckBox'><Setter Property='FocusVisualStyle' Value='{StaticResource Focus}'/><Setter Property='Cursor' Value='Hand'/><Setter Property='Foreground' Value='#3B2E2A'/><Setter Property='Template'><Setter.Value>
<ControlTemplate TargetType='CheckBox'><Grid Background='Transparent'><Grid.ColumnDefinitions><ColumnDefinition/><ColumnDefinition Width='Auto'/></Grid.ColumnDefinitions>
<ContentPresenter VerticalAlignment='Center' Margin='0,5,12,5'/>
<Border x:Name='T' Grid.Column='1' Width='42' Height='24' CornerRadius='12' Background='#CDBFB2' VerticalAlignment='Center'><Ellipse x:Name='K' Width='18' Height='18' Fill='White' HorizontalAlignment='Left' Margin='3,0,3,0'/></Border></Grid>
<ControlTemplate.Triggers><Trigger Property='IsChecked' Value='True'><Setter TargetName='T' Property='Background' Value='#DC7430'/><Setter TargetName='K' Property='HorizontalAlignment' Value='Right'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
<Style x:Key='Part' TargetType='RadioButton'><Setter Property='FocusVisualStyle' Value='{StaticResource Focus}'/><Setter Property='Cursor' Value='Hand'/><Setter Property='Foreground' Value='#3B2E2A'/><Setter Property='Template'><Setter.Value>
<ControlTemplate TargetType='RadioButton'><Border x:Name='B' CornerRadius='10' Background='Transparent' Padding='4,6,4,7'><ContentPresenter HorizontalAlignment='Center'/></Border>
<ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='B' Property='Background' Value='#FBEBD8'/></Trigger><Trigger Property='IsChecked' Value='True'><Setter TargetName='B' Property='Background' Value='#FFD3A6'/><Setter Property='FontWeight' Value='SemiBold'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
<Style x:Key='Round' TargetType='RadioButton'><Setter Property='FocusVisualStyle' Value='{StaticResource Focus}'/><Setter Property='Cursor' Value='Hand'/><Setter Property='Template'><Setter.Value>
<ControlTemplate TargetType='RadioButton'><Border x:Name='B' CornerRadius='30' BorderThickness='3' BorderBrush='Transparent' Padding='2'><ContentPresenter/></Border>
<ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='B' Property='BorderBrush' Value='#F3D9BC'/></Trigger><Trigger Property='IsChecked' Value='True'><Setter TargetName='B' Property='BorderBrush' Value='#DC7430'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
<Style TargetType='Button'><Setter Property='FocusVisualStyle' Value='{StaticResource Focus}'/><Setter Property='Cursor' Value='Hand'/><Setter Property='Foreground' Value='#3B2E2A'/><Setter Property='Background' Value='#FFE3C4'/><Setter Property='Padding' Value='14,6,14,7'/><Setter Property='Template'><Setter.Value>
<ControlTemplate TargetType='Button'><Border x:Name='B' CornerRadius='11' Background='{TemplateBinding Background}' Padding='{TemplateBinding Padding}'><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border>
<ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='B' Property='Background' Value='#FFD3A6'/></Trigger><Trigger Property='IsPressed' Value='True'><Setter TargetName='B' Property='Background' Value='#F8BF87'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.45'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
</ResourceDictionary>";
        public static ResourceDictionary Dress() { return (ResourceDictionary)XamlReader.Parse(Styles); }
        public static TextBlock Text(string s, double size, Brush b, bool bold) { return new TextBlock { Text = Lang.T(s), FontSize = size, Foreground = b, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap }; }
    }

    /// <summary>Что окно настроек умеет попросить у программы.</summary>
    public sealed class SettingsLinks
    {
        public Action Reopen = delegate { }, Changed = delegate { }, Key = delegate { }, ToggleAuto = delegate { };
        public Action<double> Sample = delegate { };
        public Action<string> Renamed = delegate { };
        public Brain Brain; public Func<string> BrainError = () => null; public Action Teach = delegate { }, Unteach = delegate { };
        public Func<bool> Auto = () => false, HasKey = () => false;
        public string[] CollarNames; public Color[] Collars;
    }

    /// <summary>Окно настроек. Кукла слева показывает выбор сразу, а настоящий кот меняется только по кнопке «Применить».</summary>
    public sealed class SettingsWindow : Window
    {
        readonly Memory real, mem; Memory start; bool auto; readonly Cat cat; readonly SettingsLinks link;
        readonly CatView model = new CatView { Doll = true }; readonly System.Windows.Shapes.Ellipse rug = new System.Windows.Shapes.Ellipse { Fill = Look.Of("#C3D2F4") }; readonly Cat doll = new Cat(3); readonly TextBox name; readonly Border[] fill = new Border[4];
        readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) }; DateTime was = DateTime.UtcNow;
        readonly TextBlock keyText = Look.Text("", 13.5, Look.Ink, false), days = Look.Text("", 12.5, Look.Faint, false); readonly Button brainButton = new Button { Margin = new Thickness(8, 0, 0, 0) }, keyButton = new Button { Margin = new Thickness(8, 0, 0, 0) }, apply = new Button { Content = Lang.T("Применить") }, undo = new Button { Content = Lang.T("Отменить") };
        public FrameworkElement Sheet;

        public SettingsWindow(Memory m, Cat c, SettingsLinks l)
        {
            real = m; mem = m.Copy(); if (mem.Lang == "") mem.Lang = Lang.Code; start = mem.Copy(); cat = c; link = l; auto = link.Auto(); // mem — черновик
            Title = Lang.T("Настройки котика"); WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.WidthAndHeight; WindowStartupLocation = WindowStartupLocation.CenterScreen;

            // Слева — сам кот, кличка и самочувствие
            var left = new StackPanel { Width = 236, Margin = new Thickness(18, 18, 18, 22), VerticalAlignment = VerticalAlignment.Center };
            var stage = new Canvas { Width = 236, Height = 228, ClipToBounds = true };
            stage.Children.Add(rug); stage.Children.Add(model); Grow(mem.Zoom);
            left.Children.Add(stage);
            left.Children.Add(Label("Кличка"));
            name = new TextBox { Text = mem.Name, MaxLength = 24, FontSize = 21, FontWeight = FontWeights.SemiBold, Foreground = Look.Ink, BorderThickness = new Thickness(0), Background = Brushes.Transparent, TextAlignment = TextAlignment.Center, CaretBrush = Look.Ink };
            AutomationProperties.SetName(name, Lang.T("Кличка кота"));
            var frame = new Border { Child = name, Background = Brushes.White, BorderBrush = Look.Of("#A4B9E8"), BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(13), Padding = new Thickness(8, 5, 8, 6), Margin = new Thickness(0, 3, 0, 5) };
            name.GotKeyboardFocus += delegate { frame.BorderBrush = Look.Warm; };
            name.LostKeyboardFocus += delegate { frame.BorderBrush = Look.Of("#A4B9E8"); if (Memory.Clean(name.Text) == "") name.Text = mem.Name; };
            name.TextChanged += delegate { Marks(); };
            name.KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Enter) { Commit(); name.SelectAll(); e.Handled = true; } };
            left.Children.Add(frame);
            days.TextAlignment = TextAlignment.Center; days.Margin = new Thickness(0, 0, 0, 12); left.Children.Add(days);
            string[] what = { "Сытость", "Силы", "Веселье", "Любовь" }; string[] tint = { "#E98A3C", "#5BAA6A", "#5F8BE0", "#E8688A" };
            for (int i = 0; i < 4; i++)
            {
                var row = new Grid { Margin = new Thickness(0, 7, 0, 7) }; row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(74) }); row.ColumnDefinitions.Add(new ColumnDefinition());
                row.Children.Add(Look.Text(what[i], 13, Look.Ink, false));
                fill[i] = new Border { Background = Look.Of(tint[i]), CornerRadius = new CornerRadius(5), HorizontalAlignment = HorizontalAlignment.Left };
                var bar = new Border { Height = 10, CornerRadius = new CornerRadius(5), Background = Brushes.White, VerticalAlignment = VerticalAlignment.Center, Child = fill[i] }; Grid.SetColumn(bar, 1); row.Children.Add(bar); left.Children.Add(row);
            }

            // Справа — настройки
            var right = new StackPanel { Width = 452, Margin = new Thickness(18, 14, 18, 18) };
            var head = new Grid { Margin = new Thickness(4, 0, 0, 8) }; head.Children.Add(Look.Text("Настройки", 20, Look.Ink, true));
            var close = new Button { Content = "✕", Width = 32, Height = 32, Padding = new Thickness(0), HorizontalAlignment = HorizontalAlignment.Right, Background = Brushes.Transparent, IsCancel = true }; AutomationProperties.SetName(close, Lang.T("Закрыть")); close.Click += delegate { Close(); };
            head.Children.Add(close); right.Children.Add(head);

            var look = new StackPanel();
            look.Children.Add(Label("Окрас"));
            var coats = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(-4, 3, 0, 6) };
            for (int i = 0; i < Skin.All.Length; i++)
            {
                int n = i; var pic = new System.Windows.Shapes.Ellipse { Width = 46, Height = 46, Fill = new ImageBrush(Art.Portrait(i)) { Stretch = Stretch.UniformToFill } };
                var pad = new Grid(); pad.Children.Add(new System.Windows.Shapes.Ellipse { Width = 46, Height = 46, Fill = Look.Sky }); pad.Children.Add(pic);
                coats.Children.Add(Pick("coat", pad, Skin.All[i].Name, mem.Skin == i, delegate { mem.Skin = n; Done(); }));
            }
            look.Children.Add(coats);
            look.Children.Add(Label("Ошейник"));
            var bands = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(-4, 3, 0, 6) };
            for (int i = 0; i < link.Collars.Length; i++)
            {
                int n = i; var dot = new Grid(); dot.Children.Add(new System.Windows.Shapes.Ellipse { Width = 26, Height = 26, Fill = i == 0 ? Look.Paper : new SolidColorBrush(link.Collars[i]), Stroke = i == 0 ? Look.Faint : null, StrokeThickness = 1.4 });
                if (i == 0) dot.Children.Add(new System.Windows.Shapes.Line { X1 = 6, Y1 = 20, X2 = 20, Y2 = 6, Stroke = Look.Faint, StrokeThickness = 1.6 });
                bands.Children.Add(Pick("band", dot, link.CollarNames[i], mem.Collar == i, delegate { mem.Collar = n; Done(); }));
            }
            look.Children.Add(bands);
            look.Children.Add(Parts("Размер", new[] { "Маленький", "Обычный", "Большой" }, new[] { 0.7, 1, 1.4 }, mem.Zoom, delegate(double v) { mem.Zoom = v; Done(); }));
            look.Children.Add(Switch("Колпак в новогодние праздники", mem.Hat, delegate(bool on) { mem.Hat = on; Done(); }));
            right.Children.Add(Card(look));

            var noise = new StackPanel();
            noise.Children.Add(Parts("Громкость", new[] { "Без звука", "Тихо", "Обычно", "Громко" }, new[] { 0, 0.22, 0.5, 1 }, mem.Volume, delegate(double v) { mem.Volume = v; Done(); link.Sample(v); }));
            noise.Children.Add(Switch("Стук клавиш, когда печатает", mem.Taps, delegate(bool on) { mem.Taps = on; Done(); }));
            right.Children.Add(Card(noise));

            var ways = new Grid(); ways.ColumnDefinitions.Add(new ColumnDefinition()); ways.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(26) }); ways.ColumnDefinitions.Add(new ColumnDefinition());
            for (int i = 0; i < 3; i++) ways.RowDefinitions.Add(new RowDefinition());
            CheckBox[] all =
            {
                Switch("Лежанка в углу", mem.Cot, delegate(bool on) { mem.Cot = on; Done(); }), Switch("Смотрит видео", mem.Watch, delegate(bool on) { mem.Watch = on; Done(); }),
                Switch("Толкает курсор", mem.Nudge, delegate(bool on) { mem.Nudge = on; Done(); }), Switch("Прилетают бабочки", mem.Moths, delegate(bool on) { mem.Moths = on; Done(); }),
                Switch("Вместе с Windows", auto, delegate(bool on) { auto = on; Done(); })
            };
            all[4].ToolTip = Lang.T("Запускать котика при включении компьютера");
            for (int i = 0; i < all.Length; i++) { Grid.SetRow(all[i], i / 2); Grid.SetColumn(all[i], i % 2 * 2); ways.Children.Add(all[i]); }
            right.Children.Add(Card(ways));

            var brain = new DockPanel(); foreach (Button b in new[] { keyButton, brainButton }) { DockPanel.SetDock(b, Dock.Right); brain.Children.Add(b); }
            brainButton.Click += delegate { TeachClick(); }; keyText.VerticalAlignment = VerticalAlignment.Center; brain.Children.Add(keyText); keyButton.Click += delegate { link.Key(); };
            var words = new DockPanel { Margin = new Thickness(0, 0, 0, 8) }; var tongue = Parts("", new[] { "Русский", "Українська" }, new double[] { 0, 1 }, Lang.Uk ? 1 : 0, delegate(double v) { mem.Lang = v == 1 ? "uk" : "ru"; Done(); });
            tongue.Children.RemoveAt(0); tongue.Margin = new Thickness(0); tongue.Width = 236; DockPanel.SetDock(tongue, Dock.Right); words.Children.Add(tongue); TextBlock tag = Look.Text("Язык", 13.5, Look.Ink, false); tag.VerticalAlignment = VerticalAlignment.Center; words.Children.Add(tag);
            var speech = new StackPanel(); speech.Children.Add(words); speech.Children.Add(brain); right.Children.Add(Card(speech));

            var foot = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 2, 0, 0) };
            foreach (Button b in new[] { undo, apply }) { b.MinWidth = 118; b.Margin = new Thickness(10, 0, 0, 0); b.FontWeight = FontWeights.SemiBold; foot.Children.Add(b); }
            apply.Background = Look.Of("#F8BF87"); apply.Click += delegate { Commit(); }; undo.Click += delegate { Close(); };
            var last = new DockPanel(); var news = Update.Make(); news.Margin = new Thickness(0, 2, 0, 0); DockPanel.SetDock(news, Dock.Left); last.Children.Add(news); last.Children.Add(foot); right.Children.Add(last);

            var both = new DockPanel(); var side = new Border { Background = Look.Sky, CornerRadius = new CornerRadius(20, 0, 0, 20), Child = left }; DockPanel.SetDock(side, Dock.Left); both.Children.Add(side); both.Children.Add(right);
            var sheet = new Border { Background = Look.Paper, CornerRadius = new CornerRadius(20), Child = both, Margin = new Thickness(18), Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 22, ShadowDepth = 4, Opacity = 0.32 } };
            sheet.Resources = Look.Dress(); TextElementFont(sheet); Sheet = sheet;
            Done();
            // На невысоком экране окно уменьшается целиком
            sheet.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); double room = SystemParameters.WorkArea.Height - 10;
            if (sheet.DesiredSize.Height > room) sheet.LayoutTransform = new ScaleTransform(room / sheet.DesiredSize.Height, room / sheet.DesiredSize.Height);
            Content = sheet;
            sheet.MouseLeftButtonDown += delegate { Keyboard.ClearFocus(); if (Mouse.LeftButton == MouseButtonState.Pressed) DragMove(); };
            PreviewKeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Escape) Close(); };

            doll.Act = Act.Sit; doll.ActLen = 1e9; doll.Face = 1; Refresh(); Step(0.03);
            timer.Tick += delegate { DateTime now = DateTime.UtcNow; Step(Math.Min(0.1, (now - was).TotalSeconds)); was = now; };
            Loaded += delegate { was = DateTime.UtcNow; timer.Start(); Activate(); };
            Loaded += delegate { System.Threading.ThreadPool.QueueUserWorkItem(delegate { foreach (Skin k in Skin.All) if (!shut) Art.Doll(k); if (shut) Art.ForgetDolls(); }); };
            Closed += delegate { shut = true; timer.Stop(); Art.ForgetDolls(); };
        }

        static void TextElementFont(FrameworkElement e) { TextBlock.SetFontFamily(e, new FontFamily("Segoe UI")); TextBlock.SetFontSize(e, 13.5); TextBlock.SetForeground(e, Look.Ink); }

        /// <summary>Поставить курсор в кличку.</summary>
        public void EditName() { Dispatcher.BeginInvoke(new Action(delegate { name.Focus(); name.SelectAll(); }), DispatcherPriority.Input); }

        volatile bool shut; bool sure; DateTime sureTill;
        void TeachClick()
        {
            if (link.Brain == null) return;
            if (!link.Brain.Ready || link.Brain.Loading) link.Teach(); else if (!sure) { sure = true; sureTill = DateTime.UtcNow.AddSeconds(5); } else { sure = false; link.Unteach(); }
            Refresh();
        }

        bool Dirty { get { return Memory.Clean(name.Text) != "" && Memory.Clean(name.Text) != start.Name || !mem.SameLook(start) || auto != link.Auto(); } }
        void Marks() { apply.IsEnabled = Dirty; }

        /// <summary>«Применить»: черновик становится настоящими настройками.</summary>
        void Commit()
        {
            string s = Memory.Clean(name.Text); bool spoke = mem.Lang != start.Lang, renamed = s != "" && s != start.Name; if (s != "") mem.Name = s;
            if (!Dirty) { name.Text = mem.Name; return; }
            real.TakeLook(mem); if (renamed) real.Name = s; if (auto != link.Auto()) link.ToggleAuto();
            link.Changed(); start = real.Copy(); name.Text = real.Name; Done(); if (renamed) link.Renamed(s); if (spoke) link.Reopen();
        }

        void Done() { Refresh(); Marks(); }

        /// <summary>Подтягивает то, что могло измениться и без этого окна.</summary>
        public void Refresh()
        {
            Skin coat = Skin.All[Math.Max(0, Math.Min(Skin.All.Length - 1, mem.Skin))]; model.Skin = coat;
            model.Hat = mem.Hat && Memory.Holidays(DateTime.Now);
            model.Collar = mem.Collar > 0 && mem.Collar < link.Collars.Length ? (Color?)link.Collars[mem.Collar] : null;
            bool on = link.HasKey(), own = link.Brain != null && link.Brain.Ready, busy = link.Brain != null && link.Brain.Loading; string bad = link.BrainError();
            if (DateTime.UtcNow > sureTill) sure = false;
            keyText.Text = busy ? Lang.F("Учится болтать: {0}%", (int)(link.Brain.Progress * 100)) : !string.IsNullOrEmpty(bad) ? Lang.F("Не вышло: {0}", bad) : on ? Lang.T("Отвечает Claude") : own ? Lang.T("Болтает сам, без интернета") : Lang.T("Знает простые команды");
            keyText.TextWrapping = TextWrapping.Wrap; keyButton.Content = on ? "Claude ✓" : "Claude…"; keyButton.ToolTip = Lang.T("Подключить Claude своим ключом");
            brainButton.Content = busy ? Lang.T("Остановить") : own ? sure ? Lang.T("Точно убрать?") : Lang.T("Забыть речь") : Lang.T("Научить болтать · 3 ГБ");
            brainButton.ToolTip = own ? Lang.T("Стереть нейронку с диска и освободить 3 ГБ") : Lang.T("Скачать нейронку. Она работает на этом компьютере: без интернета, ключей и оплаты. Нужно около 4 ГБ свободной памяти");
            if (real.Name != start.Name && Memory.Clean(name.Text) == start.Name) { start.Name = mem.Name = real.Name; name.Text = real.Name; } // сменили словами в разговоре
            int n = Math.Max(1, (int)(DateTime.UtcNow - mem.Born.ToUniversalTime()).TotalDays + 1); days.Text = Lang.F("С тобой уже {0} {1}", n, Lang.T(Memory.Days(n)));
        }

        /// <summary>Кукла того же размера, что и кот на экране; маленькая стоит чуть выше, чтобы быть посередине.</summary>
        void Grow(double z)
        {
            z = Math.Max(0.5, Math.Min(1.85, z)); double floor = 208 - (1.85 - z) * 38, w = Math.Min(212, 40 + 124 * z), h = w * 0.19;
            model.Zoom = z; model.Width = model.Height = CatView.Side * z; Canvas.SetLeft(model, 118 - 6 * z / 1.85 - CatView.AX * z); Canvas.SetTop(model, floor - CatView.AY * z);
            rug.Width = w; rug.Height = h; Canvas.SetLeft(rug, 118 - w / 2); Canvas.SetTop(rug, floor - h * 0.6); model.InvalidateVisual();
        }

        double slow;
        public void Step(double dt)
        {
            double gap = Math.Min(1.85, mem.Zoom) - model.Zoom; if (gap != 0) Grow(Math.Abs(gap) < 0.004 ? model.Zoom + gap : model.Zoom + gap * (1 - Math.Exp(-dt * 14))); // плавно растёт или уменьшается
            doll.ActT += dt;
            Point at = IsVisible ? Mouse.GetPosition(model) : new Point(400, 60); double x = at.X - CatView.AX * model.Zoom, y = at.Y - 115 * model.Zoom, d = Math.Max(60, Math.Sqrt(x * x + y * y));
            model.LookX = x / d; model.LookY = y / d; model.Tick(dt, doll, 0);
            if ((slow -= dt) > 0) return;
            slow = 1; Refresh(); double[] v = { 1 - cat.Hunger, cat.Energy, cat.Fun, cat.Love };
            for (int i = 0; i < 4; i++) { fill[i].Width = 10 + 152 * Math.Max(0, Math.Min(1, v[i])); }
        }

        static TextBlock Label(string s) { TextBlock t = Look.Text(s, 12.5, Look.Faint, false); t.Margin = new Thickness(2, 2, 0, 0); return t; }
        static Border Card(UIElement e) { return new Border { Child = e, Background = Look.Card, BorderBrush = Look.Edge, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(15), Padding = new Thickness(14, 9, 14, 10), Margin = new Thickness(0, 0, 0, 10) }; }

        static CheckBox Switch(string text, bool on, Action<bool> act)
        {
            var c = new CheckBox { Content = Lang.T(text), IsChecked = on }; c.Checked += delegate { act(true); }; c.Unchecked += delegate { act(false); }; return c;
        }

        static RadioButton Pick(string group, UIElement pic, string title, bool on, Action act)
        {
            var r = new RadioButton { GroupName = group, Content = pic, ToolTip = Lang.T(title), IsChecked = on, Margin = new Thickness(0, 0, 3, 0) }; r.SetResourceReference(StyleProperty, "Round");
            AutomationProperties.SetName(r, Lang.T(title)); r.Checked += delegate { act(); }; return r;
        }

        static StackPanel Parts(string title, string[] names, double[] values, double now, Action<double> act)
        {
            var p = new StackPanel { Margin = new Thickness(0, 0, 0, 5) }; p.Children.Add(Label(title));
            var g = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1 };
            for (int i = 0; i < names.Length; i++)
            {
                double v = values[i]; var r = new RadioButton { GroupName = title, Content = Lang.T(names[i]), IsChecked = Math.Abs(now - v) < 0.01 }; r.SetResourceReference(StyleProperty, "Part"); r.Checked += delegate { act(v); }; g.Children.Add(r);
            }
            p.Children.Add(new Border { Child = g, Background = Look.Paper, CornerRadius = new CornerRadius(12), Padding = new Thickness(2), Margin = new Thickness(0, 3, 0, 0) }); return p;
        }
    }
}
