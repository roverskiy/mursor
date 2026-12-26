using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace Kotik
{
    static class Native
    {
        [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr h, int i, int v);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint f);
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr h);
    }

    /// <summary>Прозрачное окно поверх остальных, которое не забирает фокус.</summary>
    class Overlay : Window
    {
        public IntPtr Handle; readonly bool ghost;
        public Overlay(bool clickThrough)
        {
            ghost = clickThrough;
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
            ShowInTaskbar = false; ShowActivated = false; Topmost = true; ResizeMode = ResizeMode.NoResize;
            Left = Top = -5000;
        }
        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            Handle = new WindowInteropHelper(this).Handle;
            Native.SetWindowLong(Handle, -20, Native.GetWindowLong(Handle, -20) | 0x08000000 | 0x80 | (ghost ? 0x20 : 0));
        }
        int atX = int.MinValue, atY;
        /// <summary>Двигает окно за один раз по обеим осям, в точках экрана.</summary>
        public void Place(double x, double y)
        {
            if (Handle == IntPtr.Zero) return; // окна ещё нет
            int ix = (int)Math.Round(x), iy = (int)Math.Round(y); if (ix == atX && iy == atY) return;
            atX = ix; atY = iy; Native.SetWindowPos(Handle, IntPtr.Zero, ix, iy, 0, 0, 0x1 | 0x4 | 0x10);
        }
        bool through;
        /// <summary>Пропускать ли нажатия мыши к тому, что под окном.</summary>
        public void Through(bool on)
        {
            if (on == through || Handle == IntPtr.Zero) return;
            through = on; int now = Native.GetWindowLong(Handle, -20); Native.SetWindowLong(Handle, -20, on ? now | 0x20 : now & ~0x20);
        }
        /// <summary>Ставит окно сразу под другим, не мелькая поверх него.</summary>
        public void Beneath(Overlay o) { if (IsVisible && o.IsVisible) Native.SetWindowPos(Handle, o.Handle, 0, 0, 0, 0, 0x1 | 0x2 | 0x10); }
        public void Raise() { if (IsVisible) Native.SetWindowPos(Handle, (IntPtr)(-1), 0, 0, 0, 0, 0x1 | 0x2 | 0x10); }
    }

    sealed class Bubble : Overlay
    {
        readonly TextBlock text = new TextBlock { TextWrapping = TextWrapping.Wrap, MaxWidth = 230, FontSize = 14, FontFamily = new FontFamily("Segoe UI"), Foreground = new SolidColorBrush(Color.FromRgb(0x2B, 0x26, 0x30)) };
        public double Life;
        public Bubble() : base(true)
        {
            SizeToContent = SizeToContent.WidthAndHeight;
            var box = new Border { Background = Brushes.White, BorderBrush = new SolidColorBrush(Color.FromRgb(0x2B, 0x26, 0x30)), BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(14), Padding = new Thickness(12, 7, 12, 8), Child = text };
            var tail = new System.Windows.Shapes.Path { Data = Geometry.Parse("M0,0 L7,9 L14,0"), Fill = Brushes.White, Stroke = box.BorderBrush, StrokeThickness = 2, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, -2, 0, 0) };
            var all = new StackPanel(); all.Children.Add(box); all.Children.Add(tail);
            Content = all;
        }
        public void Say(string s)
        {
            if (string.IsNullOrEmpty(s)) return;
            text.Text = s; Life = 2.6 + s.Length * 0.065;
            if (!IsVisible) Show();
        }
    }

    /// <summary>Строка ввода рядом с котом.</summary>
    sealed class ChatBox : Window
    {
        readonly TextBox box = new TextBox { Width = 270, FontSize = 14, FontFamily = new FontFamily("Segoe UI"), BorderThickness = new Thickness(0), Background = Brushes.Transparent, MaxLength = 1000, VerticalAlignment = VerticalAlignment.Center };
        public event Action<string> Said;
        TextBlock hint; string hello;
        public new void Name(string cat) { hello = Lang.F("Скажи что-нибудь: {0}…", cat); if (hint != null) hint.Text = hello; Title = Lang.T("Мурсор — разговор"); System.Windows.Automation.AutomationProperties.SetName(box, Lang.T("Сказать коту")); }
        public ChatBox(string name)
        {
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ShowInTaskbar = false; Topmost = true;
            SizeToContent = SizeToContent.WidthAndHeight;
            Name(name); hint = new TextBlock { Text = hello, Foreground = Brushes.Gray, FontSize = 14, FontFamily = box.FontFamily, IsHitTestVisible = false, Margin = new Thickness(3, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            var grid = new Grid(); grid.Children.Add(hint); grid.Children.Add(box);
            Content = new Border { Background = Brushes.White, BorderBrush = new SolidColorBrush(Color.FromRgb(0x2B, 0x26, 0x30)), BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(14), Padding = new Thickness(10, 7, 10, 8), Child = grid };
            box.TextChanged += delegate { hint.Visibility = box.Text == "" ? Visibility.Visible : Visibility.Collapsed; };
            box.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Escape) Hide();
                if (e.Key != Key.Enter || box.Text.Trim() == "") return;
                string t = box.Text.Trim(); box.Text = "";
                if (Said != null) Said(t);
            };
            Deactivated += delegate { Hide(); };
        }
        public void Open(double x, double y)
        {
            Rect a = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
            Left = Math.Max(a.Left + 8, Math.Min(a.Right - 312, x - 150)); Top = Math.Max(a.Top + 8, Math.Min(a.Bottom - 44, y));
            Show(); Activate(); box.Focus();
        }
    }

    sealed class App
    {
        readonly Memory mem = Memory.Load();
        readonly WinWorld world;
        readonly Cat cat = new Cat(Environment.TickCount);
        readonly CatView view = new CatView();
        readonly BowlView bowlView = new BowlView();
        readonly Overlay win = new Overlay(false), bowlWin = new Overlay(true), ballWin = new Overlay(false), crateWin = new Overlay(false), mothWin = new Overlay(true), cotWin = new Overlay(true), iconWin = new Overlay(true);
        readonly CotView cotView = new CotView(); readonly IconView iconView = new IconView(); readonly TaskIcons icons = new TaskIcons(); double shotIn;
        readonly CrateView crateView = new CrateView(); readonly MothView mothView = new MothView(); double mothIn = 420; Point crateOff; Act before;
        readonly BallView ballView = new BallView(); double ballVX, ballVY; Point ballAt;
        readonly Bubble bubble = new Bubble();
        readonly Mind mind;
        readonly Sound sound = new Sound();
        readonly VideoSpy spy = new VideoSpy();
        double crunch, spyIn;
        readonly ChatBox chat;
        readonly Forms.NotifyIcon tray = new Forms.NotifyIcon();
        readonly Forms.ContextMenuStrip menu = new Forms.ContextMenuStrip();
        readonly DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Render);
        readonly Stopwatch clock = Stopwatch.StartNew();
        double last, saveIn = 60, raiseIn = 2;
        double lowRaise; bool hidden, thinking, pressed; readonly Hello hello = new Hello(Environment.TickCount);
        Point pressAt, prev; double prevT, vx, vy;

        System.Collections.Generic.List<double> pace = Environment.GetEnvironmentVariable("KOTIK_PACE") == "1" ? new System.Collections.Generic.List<double>() : null; // замер ровности кадров
        string todo; // занятие из командной строки: Mursor.exe --do scratch

        App(double scale, string first)
        {
            todo = first; Lang.Use(mem.Lang);
            world = new WinWorld(scale);
            mind = new Mind(mem);
            chat = new ChatBox(mem.Name);
            cat.Hunger = mem.Hunger; cat.Energy = mem.Energy; cat.Fun = mem.Fun; cat.Love = mem.Love;
            if (mem.Seen > DateTime.MinValue.AddYears(1)) cat.Away((DateTime.UtcNow - mem.Seen.ToUniversalTime()).TotalHours);
            cat.Say = delegate(string why) { if (!hidden && !thinking) bubble.Say(mind.Remark(why)); if (why == "thanks") { mem.Meals++; mem.Ate(DateTime.Now); view.Hearts(5); } };
            cat.Noise = delegate(string n) { if (n == "land") sound.Play("land", 0.35, 0.1); else if (n == "hiss" || n == "fly") sound.Play(n, 0.9, 0.04); else sound.Play(n, 0.8, 0.06); };
            view.Tapped = delegate { if (mem.Taps) sound.Play("tap", 0.45, 0.08); };
            view.Scratched = delegate { sound.Play("scratch", 0.4, 0.1); };
            win.Content = view; bowlWin.Content = bowlView; ballWin.Content = ballView; crateWin.Content = crateView; mothWin.Content = mothView; cotWin.Content = cotView; iconWin.Content = iconView; iconWin.Width = IconView.W; iconWin.Height = IconView.H;
            cat.Tapped = delegate(double x, int side, bool big) { sound.Play(big ? "land" : "tap", 0.35, 0.08); if (Math.Abs(iconView.Taken - x) < 6 && !(world.CursorY > cat.Y - 60 && Math.Abs(world.CursorX - x) < 60)) iconView.Tap(side, big); };
            cat.FavX = mem.FavX;
            Apply();

            Rect a = SystemParameters.WorkArea;
            cat.X = a.Left + a.Width * 0.7; cat.Y = a.Top - 20;

            win.MouseLeftButtonDown += Down; win.MouseMove += Move; win.MouseLeftButtonUp += Up;
            win.LostMouseCapture += delegate { if (pressed) { pressed = false; cat.Release(0, 0); } };
            win.MouseRightButtonUp += delegate { OpenMenu(); };
            chat.Said += Talk;
            crateWin.MouseLeftButtonDown += delegate { if (cat.Crate == null) return; cat.Crate.Held = true; crateOff = new Point(cat.Crate.X - world.CursorX, cat.Crate.Y - world.CursorY); crateWin.CaptureMouse(); };
            crateWin.MouseLeftButtonUp += delegate { crateWin.ReleaseMouseCapture(); };
            crateWin.LostMouseCapture += delegate { if (cat.Crate == null || !cat.Crate.Held) return; cat.Crate.Held = false; mem.CrateX = cat.Crate.X; };
            crateWin.MouseRightButtonUp += delegate { OpenMenu(); };
            if (mem.CrateX >= 0) cat.Crate = new Crate { X = mem.CrateX, Y = SystemParameters.WorkArea.Bottom, Zoom = mem.Zoom };
            ballWin.MouseLeftButtonDown += delegate { if (cat.Ball == null) return; cat.Ball.Held = true; ballVX = ballVY = 0; ballAt = new Point(world.CursorX, world.CursorY); ballWin.CaptureMouse(); };
            ballWin.MouseLeftButtonUp += delegate { ballWin.ReleaseMouseCapture(); };
            ballWin.LostMouseCapture += delegate { Throw(); };
            ballWin.MouseRightButtonUp += delegate { OpenMenu(); };

            tray.Icon = Icon(32); tray.Visible = true;
            menu.Opening += delegate { BuildMenu(); };
            BuildMenu();
            tray.ContextMenuStrip = menu;
            tray.MouseClick += delegate(object s, Forms.MouseEventArgs e) { if (e.Button == Forms.MouseButtons.Left) OpenChat(); };

            win.Show();
            timer.Interval = TimeSpan.FromMilliseconds(15);
            timer.Tick += delegate { double now = clock.Elapsed.TotalSeconds; Frame(now - last); };
            timer.Start();
            SystemEvents.SessionEnding += delegate { Save(); };
        }

        Skin Coat { get { return Skin.All[Math.Max(0, Math.Min(Skin.All.Length - 1, mem.Skin))]; } }
        Skin making; bool dressed; // какой окрас сейчас готовится
        void Apply()
        {
            Lang.Use(mem.Lang);
            Skin coat = Coat;
            if (Art.Has(coat) || !dressed) { view.Skin = coat; dressed = true; }
            else if (making != coat)
            {
                making = coat;
                Art.Prepare(coat, view.Skin, win.Dispatcher, delegate { if (making == coat) making = null; if (Coat == coat) { view.Skin = coat; if (settings != null) settings.Refresh(); } else Apply(); });
            }
            mem.Zoom = Math.Max(0.5, Math.Min(2, mem.Zoom));
            view.Zoom = bowlView.Zoom = cat.Zoom = mem.Zoom;
            win.Width = win.Height = CatView.Side * mem.Zoom;
            ballView.Zoom = mem.Zoom; ballWin.Width = ballWin.Height = BallView.Side * mem.Zoom; if (cat.Ball != null) cat.Ball.Zoom = mem.Zoom;
            view.Collar = mem.Collar > 0 && mem.Collar < Collars.Length ? (Color?)Collars[mem.Collar] : null;
            if (!mem.Cot) { cat.Cot = null; cotWin.Hide(); } else { if (cat.Cot == null) cat.Cot = new Cot(); cat.Cot.Zoom = mem.Zoom; }
            cotView.Zoom = mem.Zoom; cotWin.Width = CotView.W * mem.Zoom; cotWin.Height = CotView.H * mem.Zoom; cotView.InvalidateVisual();
            crateView.Zoom = mothView.Zoom = mem.Zoom; crateWin.Width = CrateView.W * mem.Zoom; crateWin.Height = CrateView.H * mem.Zoom; mothWin.Width = mothWin.Height = MothView.Side * mem.Zoom; if (cat.Crate != null) cat.Crate.Zoom = mem.Zoom;
            bowlWin.Width = 60 * mem.Zoom; bowlWin.Height = 34 * mem.Zoom;
            view.Hat = mem.Hat && Memory.Holidays(DateTime.Now);
            cat.NudgeCursor = mem.Nudge; sound.Volume = mem.Volume; spy.Enabled = mem.Watch;
            chat.Name(mem.Name); tray.Text = "Мурсор: " + (mem.Name.Length > 40 ? mem.Name.Substring(0, 40) : mem.Name);
        }

        static readonly string[] CollarNames = { "Без ошейника", "Красный", "Синий", "Зелёный", "Фиолетовый" };
        static readonly Color[] Collars = { Colors.Transparent, Color.FromRgb(0xE2, 0x3F, 0x4B), Color.FromRgb(0x3E, 0x7B, 0xE0), Color.FromRgb(0x3F, 0xA8, 0x5B), Color.FromRgb(0x92, 0x5B, 0xD6) };

        // ---------- Клубок ----------

        void GiveBall()
        {
            if (cat.Ball != null) { cat.Ball.X = cat.X + cat.Face * 90 * mem.Zoom; cat.Ball.Y = cat.Y - 150 * mem.Zoom; cat.Ball.VX = cat.Face * 150; cat.Ball.VY = 0; cat.Ball.Resting = false; }
            else cat.Ball = new Ball { X = cat.X + cat.Face * 90 * mem.Zoom, Y = cat.Y - 150 * mem.Zoom, VX = cat.Face * 150, Zoom = mem.Zoom, Bounced = delegate(double v) { sound.Play("land", Math.Min(0.3, v / 3000), 0.15); } };
            cat.Fetch(world);
        }

        void Throw()
        {
            if (cat.Ball == null || !cat.Ball.Held) return;
            cat.Ball.Held = false; cat.Ball.VX = Math.Max(-1500, Math.Min(1500, ballVX)); cat.Ball.VY = Math.Max(-1500, Math.Min(1200, ballVY));
            cat.Fetch(world);
        }

        void GiveBox()
        {
            if (cat.Crate == null)
            {
                Rect a = SystemParameters.WorkArea; double x = cat.X + cat.Face * 190 * mem.Zoom;
                if (x < a.Left + 90 || x > a.Right - 90) x = cat.X - cat.Face * 190 * mem.Zoom;
                cat.Crate = new Crate { X = x, Y = Math.Min(cat.Y, a.Bottom) - 160, Zoom = mem.Zoom }; mem.CrateX = x; Save();
            }
            cat.Command("box", world);
        }
        void TakeBox() { cat.Crate = null; mem.CrateX = -1; crateWin.Hide(); Save(); }

        void FreeMoth(bool asked)
        {
            if (cat.Moth == null) cat.Moth = new Moth(Environment.TickCount) { X = cat.X + cat.Face * 330, Y = cat.Y - 260 };
            if (asked) cat.Command("moth", world); else cat.Spot(world);
        }

        /// <summary>Значки панели задач: где стоят, снимок того, к которому идёт кот, и его качание.</summary>
        void ShowIcon(double dt)
        {
            double first; System.Collections.Generic.List<Rect> all = icons.Look(out first); icons.Near = cat.Lowered || cat.Goal == Goal.Icon;
            var spots = new System.Collections.Generic.List<Spot>(); Rect mine = Rect.Empty;
            foreach (Rect r in all) { var s = new Spot { X = (r.Left + r.Width / 2) / Scale, Y = (r.Top + r.Height / 2) / Scale }; spots.Add(s); if (Math.Abs(s.X - cat.IconX) < 6) mine = r; }
            world.Icons = spots;
            if (cat.Cot != null) cat.Cot.High = first / Scale < cat.Cot.X + 80 * mem.Zoom; // слева кнопки — не загораживать их
            double news = icons.News(); if (news >= 0) cat.News(news / Scale, world);

            if (cat.Goal != Goal.Icon && !iconView.Moving) iconView.Taken = -1;
            // Снимать, пока кот не подошёл и не закрыл значок собой
            if (cat.Goal == Goal.Icon && !mine.IsEmpty && !iconView.Moving && (shotIn -= dt) < 0 && Math.Abs(cat.X - cat.IconX) > 100 * mem.Zoom)
            {
                shotIn = 0.4;
                try { iconView.Take((int)(mine.Left + mine.Width / 2), (int)(mine.Top + mine.Height / 2), Scale); iconView.Taken = cat.IconX; } catch (Exception) { iconView.Taken = -1; }
            }
            if (iconView.Moving && mine.IsEmpty) iconView.Still();
            iconView.Tick(dt);
            if (iconView.Moving)
            {
                if (!iconWin.IsVisible) { iconWin.Show(); iconWin.Beneath(win); }
                iconWin.Place(Math.Round(mine.Left + mine.Width / 2) - IconView.W / 2 * Scale, Math.Round(mine.Top + mine.Height / 2) - IconView.H / 2 * Scale);
            }
            else if (iconWin.IsVisible) iconWin.Hide();
        }

        void ShowToys(double dt)
        {
            double z = mem.Zoom; Crate c = cat.Crate;
            if (c != null && c.Held) { c.X = world.CursorX + crateOff.X; c.Y = world.CursorY + crateOff.Y; }
            bool seen = c != null && cat.Act != Act.Box; // пока кот внутри, коробку рисует он сам
            if (seen) { crateWin.Left = c.X - CrateView.W / 2 * z; crateWin.Top = c.Y - 47 * z; if (!crateWin.IsVisible) crateWin.Show(); }
            else if (crateWin.IsVisible) crateWin.Hide();

            Cot bed = cat.Cot;
            if (bed != null)
            {
                bed.X = SystemParameters.WorkArea.Left + 76 * z;
                if (!double.IsNaN(bed.Y)) { if (!cotWin.IsVisible) { cotWin.Show(); cotWin.Beneath(win); } cotWin.Place((bed.X - CotView.W / 2 * z) * Scale, (bed.Y - CotView.Down * z) * Scale); }
            }
            ShowIcon(dt);

            Moth m = cat.Moth; view.Squint = m != null && m.OnCat;
            if (m == null)
            {
                if (mothWin.IsVisible) mothWin.Hide();
                // Сама прилетает днём, раз в четверть часа или реже, и только когда кот и хозяин не заняты
                if (mem.Moths && (mothIn -= dt) < 0 && cat.Goal == Goal.None && !world.Video && !world.Typing && world.Hour >= 8 && world.Hour < 22 && (cat.Act == Act.Sit || cat.Act == Act.Look || cat.Act == Act.Loaf)) { mothIn = 900 + new Random().Next(1500); FreeMoth(false); }
                return;
            }
            mothView.T = m.T; mothView.Kind = m.Color; mothView.Rest = m.OnCat; mothView.Tilt = Math.Max(-35, Math.Min(35, m.VX * 0.12)); mothView.InvalidateVisual();
            mothWin.Left = m.X - 18 * z; mothWin.Top = m.Y - 18 * z; if (!mothWin.IsVisible) mothWin.Show();
        }

        /// <summary>Просьба или команда. Чего нет — появляется.</summary>
        void Do(string what)
        {
            if (what == "settings" || what == "name") { OpenSettings(what == "name"); return; }
            if (what == "chat") { OpenChat(); return; }
            if (what == "menu") { BuildMenu(); Native.SetForegroundWindow(menu.Handle); menu.Show(300, 300); return; } // для проверки вида
            if (what == "ball" && cat.Ball == null) GiveBall(); else if (what == "box") GiveBox(); else if (what == "moth") FreeMoth(true); else cat.Command(what, world);
        }

        void ShowBall(double dt)
        {
            Ball b = cat.Ball;
            if (b == null) { if (ballWin.IsVisible) ballWin.Hide(); return; }
            double z = mem.Zoom;
            if (b.Held && dt > 0)
            {
                double k = 1 - Math.Exp(-dt * 25);
                ballVX += ((world.CursorX - ballAt.X) / dt - ballVX) * k; ballVY += ((world.CursorY - ballAt.Y) / dt - ballVY) * k;
                ballAt = new Point(world.CursorX, world.CursorY); b.X = ballAt.X; b.Y = ballAt.Y + Ball.R * z;
            }
            ballWin.Left = b.X - 18 * z; ballWin.Top = b.Y - 31.9 * z;
            if (Math.Abs(ballView.Turn - b.Turn) > 0.01) { ballView.Turn = b.Turn; ballView.InvalidateVisual(); }
            if (!ballWin.IsVisible) ballWin.Show();
        }

        void Save()
        {
            mem.FavX = cat.FavX; if (cat.Crate != null) mem.CrateX = cat.Crate.X; view.Hat = mem.Hat && Memory.Holidays(DateTime.Now);
            mem.Hunger = cat.Hunger; mem.Energy = cat.Energy; mem.Fun = cat.Fun; mem.Love = cat.Love;
            mem.Save();
        }

        // Пока кот движется, кадры идут вместе с обновлением экрана, иначе — по редкому таймеру
        bool synced; TimeSpan shown;
        void Sync(bool on)
        {
            if (on == synced) return;
            synced = on; shown = TimeSpan.Zero;
            if (on) { timer.Stop(); CompositionTarget.Rendering += OnScreen; } else { CompositionTarget.Rendering -= OnScreen; timer.Start(); }
        }
        void OnScreen(object o, EventArgs e)
        {
            TimeSpan at = ((RenderingEventArgs)e).RenderingTime;
            if (shown == TimeSpan.Zero) { shown = at; return; }
            double dt = (at - shown).TotalSeconds;
            if (dt < 0.0115) return; // на экране 144 Гц рисуется каждый второй кадр
            shown = at;
            Frame(Math.Abs(clock.Elapsed.TotalSeconds - last - dt) > 0.2 ? clock.Elapsed.TotalSeconds - last : dt);
        }

        void Frame(double dt)
        {
            last = clock.Elapsed.TotalSeconds;
            if (pace != null) { pace.Add(dt * 1000); if (pace.Count == 900) { File.WriteAllLines(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "pace.txt"), pace.ConvertAll(v => v.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)).ToArray()); pace = null; } }
            if (dt > 30) cat.Away(dt / 3600); // компьютер спал
            double real = Math.Min(dt, 1); dt = Math.Min(dt, 0.1);
            world.Update(dt);
            if (cat.Grounded || cat.Act == Act.Climb || cat.Act == Act.Mount) world.Follow(cat.Ground);

            bool hide = mem.Hidden || world.FullScreen;
            if (hide != hidden)
            {
                hidden = hide;
                if (hide) { sound.Hush(); win.Hide(); bubble.Hide(); bowlWin.Hide(); ballWin.Hide(); crateWin.Hide(); mothWin.Hide(); cotWin.Hide(); iconWin.Hide(); chat.Hide(); } else win.Show();
            }
            if (hello.Step(real, world.FullScreen, mem.Hidden) && sound.Play("hello", 0.75, 0.04)) view.Meow();
            if ((saveIn -= dt) < 0) { saveIn = 60; Save(); }
            // Сидящему коту хватает 30 кадров, спящему 12: так программа почти не тратит батарею.
            bool calm = cat.Act == Act.Sit || cat.Act == Act.Look || cat.Act == Act.Watch || cat.Act == Act.Pet || cat.Act == Act.Eat || cat.Act == Act.Loaf || cat.Act == Act.Hang || cat.Act == Act.Box;
            int wait = hidden ? 250 : iconView.Moving || view.Swinging || cat.Ball != null && cat.Ball.Moving || cat.Moth != null || cat.Crate != null && cat.Crate.Moving ? 15 : cat.Act == Act.Sleep ? 80 : calm && !view.Turning ? 28 : 15;
            Sync(wait == 15);
            if (timer.Interval.Milliseconds != wait) timer.Interval = TimeSpan.FromMilliseconds(wait);
            if (hidden) return;

            if ((spyIn -= dt) < 0) { spyIn = 0.25; Watch(); }
            if (todo != null && cat.Grounded && cat.Act != Act.Land && !(todo == "icon" && world.Icons.Count == 0)) { Do(todo); todo = null; }
            world.Dinner = mem.Dinner(DateTime.Now);
            cat.Tick(dt, world);
            double z = mem.Zoom, hx = cat.X + cat.Face * 12 * z, hy = cat.Y - 60 * z;
            double dx = world.CursorX - hx, dy = world.CursorY - hy, d = Math.Max(60, Math.Sqrt(dx * dx + dy * dy));
            if (cat.Act == Act.Watch)
            {
                double at = clock.Elapsed.TotalSeconds; // взгляд бродит по видео
                dx = (world.VL + world.VR) / 2 + Math.Sin(at * 0.7) * (world.VR - world.VL) * 0.3 - hx; dy = (world.VT + world.VB) / 2 + Math.Sin(at * 0.43) * 80 - hy;
                d = Math.Max(60, Math.Sqrt(dx * dx + dy * dy));
            }
            if (cat.Ball != null && (cat.Goal == Goal.Ball || cat.Ball.Held)) { dx = cat.Ball.X - hx; dy = cat.Ball.Y - hy; d = Math.Max(60, Math.Sqrt(dx * dx + dy * dy)); }
            if (cat.Moth != null && cat.Act != Act.Watch) { dx = cat.Moth.X - hx; dy = cat.Moth.Y - hy; d = Math.Max(60, Math.Sqrt(dx * dx + dy * dy)); }
            view.LookX = dx / d; view.LookY = dy / d; view.Idle = cat.Goal == Goal.Ball || cat.Moth != null ? 0 : world.CursorStill;
            view.Tick(dt, cat, world.Hits);
            sound.Purr(cat.Purring);
            if (cat.Act == Act.Eat && (crunch -= dt) < 0) { crunch = 0.38; sound.Play("crunch", 0.5, 0.12); }
            win.Place((cat.X - CatView.AX * z) * Scale, (cat.Y - CatView.AY * z) * Scale);

            ShowBall(dt); ShowToys(dt);
            if (cat.Act != before) { before = cat.Act; if (view.Collar != null && (before == Act.Run || before == Act.Land || before == Act.Itch || before == Act.Spin || before == Act.Dance)) sound.Play("bell", 0.22, 0.04); }
            if (cat.Bowl != null)
            {
                bowlWin.Left = cat.Bowl.X - 30 * z; bowlWin.Top = cat.Bowl.Y - 32 * z;
                if (Math.Abs(bowlView.Food - cat.Bowl.Food) > 0.02) { bowlView.Food = cat.Bowl.Food; bowlView.InvalidateVisual(); }
                if (!bowlWin.IsVisible) bowlWin.Show();
            }
            else if (bowlWin.IsVisible) bowlWin.Hide();

            if (bubble.IsVisible)
            {
                bubble.Life -= dt;
                if (bubble.Life < 0 && !thinking) bubble.Hide();
                Forms.Screen s = Forms.Screen.FromPoint(new System.Drawing.Point((int)(cat.X * Scale), (int)(cat.Y * Scale) - 5));
                double bl = s.Bounds.Left / Scale, br = s.Bounds.Right / Scale, bt = s.Bounds.Top / Scale;
                bubble.Left = Math.Max(bl + 4, Math.Min(br - bubble.ActualWidth - 4, hx - bubble.ActualWidth / 2));
                double top = cat.Y - 104 * z - bubble.ActualHeight;
                bubble.Top = Math.Max(bt + 4, top);
            }
            // Внизу кот стоит поверх панели задач, но значки под ним нажимаются
            bool over = false;
            if (cat.Lowered && !pressed && !cat.InCot) foreach (Plat p in world.Plats) if (p.Floor && cat.X >= p.L && cat.X <= p.R && cat.Y - p.Y < 200 && world.CursorY > p.Y) over = true;
            win.Through(over);
            if ((cat.Lowered || cotWin.IsVisible) && (lowRaise -= dt) < 0) { lowRaise = cat.Lowered ? 0.2 : 0.5; if (!menu.Visible) { win.Raise(); cotWin.Beneath(win); iconWin.Beneath(win); } }
            if ((raiseIn -= dt) < 0) { raiseIn = 2; if (!menu.Visible) { bowlWin.Raise(); crateWin.Raise(); win.Raise(); cotWin.Beneath(win); iconWin.Beneath(win); mothWin.Raise(); ballWin.Raise(); bubble.Raise(); } }
        }

        /// <summary>Идёт ли рядом видео. Свои окна исключаются, иначе кот засмотрелся бы на себя.</summary>
        void Watch()
        {
            var mine = new System.Collections.Generic.List<Box>();
            foreach (Window o in new Window[] { win, bubble, bowlWin, ballWin, crateWin, mothWin, cotWin, iconWin, chat })
                if (o.IsVisible) mine.Add(new Box((int)(o.Left * Scale), (int)(o.Top * Scale), (int)((o.Left + o.ActualWidth) * Scale), (int)((o.Top + o.ActualHeight) * Scale)));
            Box b;
            world.Video = spy.Look(mine, out b); world.Music = spy.Music;
            if (world.Video) { world.VL = b.L / Scale; world.VT = b.T / Scale; world.VR = b.R / Scale; world.VB = b.B / Scale; }
        }

        static double Scale = 1;

        // ---------- Мышь ----------

        void Down(object s, MouseButtonEventArgs e)
        {
            if (e.ClickCount == 2) { pressed = false; win.ReleaseMouseCapture(); OpenChat(); return; }
            pressed = true; pressAt = prev = new Point(world.CursorX, world.CursorY); prevT = clock.Elapsed.TotalSeconds; vx = vy = 0;
            win.CaptureMouse();
        }

        /// <summary>Где тронули: у головы, у хвоста или по спине.</summary>
        string Zone(Point at)
        {
            double rx = (at.X - cat.X) * cat.Face / mem.Zoom, ry = (cat.Y - at.Y) / mem.Zoom;
            return rx < -26 && ry < (cat.Act == Act.Walk ? 90 : 62) ? "tail" : ry > 42 ? "head" : "back";
        }

        Point strokeAt;
        void Move(object s, MouseEventArgs e)
        {
            var at = new Point(world.CursorX, world.CursorY);
            if (!pressed)
            {
                double d = (at - strokeAt).Length; strokeAt = at;
                if (d < 80)
                {
                    cat.Stroke(d, Zone(at));
                }
                return;
            }
            if (cat.Act != Act.Held) { if ((at - pressAt).Length > 7) cat.Grab(); else return; }
            double t = clock.Elapsed.TotalSeconds, dt = t - prevT;
            if (dt < 0.012) return;
            vx = vx * 0.5 + (at.X - prev.X) / dt * 0.5; vy = vy * 0.5 + (at.Y - prev.Y) / dt * 0.5;
            prev = at; prevT = t;
        }

        void Up(object s, MouseButtonEventArgs e)
        {
            if (!pressed) return;
            pressed = false;
            win.ReleaseMouseCapture();
            if (cat.Act != Act.Held) { cat.Stroke(200, Zone(pressAt)); return; }
            bool stopped = clock.Elapsed.TotalSeconds - prevT > 0.12;
            cat.Release(stopped ? 0 : vx, stopped ? 0 : vy);
        }

        // ---------- Еда и разговоры ----------

        void Feed()
        {
            if (cat.Bowl != null) { bubble.Say(mind.Remark("nofood")); return; }
            Plat f = null;
            foreach (Plat p in world.Plats) if (p.Floor && (f == null || Math.Abs(cat.X - (p.L + p.R) / 2) < Math.Abs(cat.X - (f.L + f.R) / 2))) f = p;
            if (f == null) return;
            double x = cat.X + (cat.X > (f.L + f.R) / 2 ? -170 : 170);
            bowlView.Food = 1; bowlView.InvalidateVisual();
            cat.Feed(new Bowl { X = Math.Max(f.L + 110, Math.Min(f.R - 110, x)), Y = f.Y });
        }

        void OpenChat() { if (!hidden && mem.GetKey() == "") brain.Wake(); if (!hidden) chat.Open(cat.X, cat.Y + 6); }

        void Talk(string text)
        {
            if (thinking) return;
            string key = mem.GetKey();
            if (key == "" && brain.Ready)
            {
                Reply quick = mind.Quick(text, cat); if (quick != null) { Answer(quick); return; }
                thinking = true; bubble.Say("…"); string ask = mind.LocalRequest(text, cat);
                ThreadPool.QueueUserWorkItem(delegate
                {
                    string wrong; Reply said = brain.Ask(ask, out wrong);
                    win.Dispatcher.BeginInvoke((Action)delegate
                    {
                        thinking = false; if (said != null) mind.Keep(text, said.Say); else { said = mind.Simple(text, cat); said.Say += " (" + wrong + ")"; }
                        Answer(said);
                    });
                });
                return;
            }
            if (key == "") { Answer(mind.Simple(text, cat)); Apply(); return; } // могли сменить кличку словами
            thinking = true; bubble.Say("…");
            string body = mind.Request(text, cat);
            ThreadPool.QueueUserWorkItem(delegate
            {
                string error;
                Reply r = Mind.Ask("https://api.anthropic.com/v1/messages", key, body, out error);
                win.Dispatcher.BeginInvoke((Action)delegate
                {
                    thinking = false;
                    if (r != null) mind.Keep(text, r.Say);
                    else { r = mind.Simple(text, cat); r.Say += " (" + error + ")"; }
                    Answer(r);
                });
            });
        }

        void Answer(Reply r)
        {
            mem.Remember(r.Remember);
            Do(r.Action);
            sound.Play(r.Say.IndexOf("мяу", StringComparison.OrdinalIgnoreCase) >= 0 || r.Say.IndexOf("няв", StringComparison.OrdinalIgnoreCase) >= 0 ? "meow" : "chirp", 0.6, 0.08);
            bubble.Say(r.Say);
            Apply(); Save();
        }

        // ---------- Меню ----------

        void OpenMenu() { BuildMenu(); Native.SetForegroundWindow(menu.Handle); menu.Show(Forms.Cursor.Position); }

        Forms.ToolStripMenuItem Item(string text, Action a) { return Item(text, a, false); }
        Forms.ToolStripMenuItem Item(string text, Action a, bool on)
        {
            var i = new Forms.ToolStripMenuItem(Lang.T(text)) { Checked = on };
            if (a != null) i.Click += delegate { a(); };
            return i;
        }

        int faceSkin = -1; System.Drawing.Image face; readonly MenuPaint paint = new MenuPaint(Scale); readonly System.Drawing.Font menuFont = new System.Drawing.Font("Segoe UI", 10f);
        readonly Brain brain = new Brain(Memory.BrainHome); string brainError;
        void Teach()
        {
            if (brain.Loading) { brain.Cancel(); return; }
            brainError = null;
            brain.Fetch(delegate(string error)
            {
                win.Dispatcher.BeginInvoke((Action)delegate { brainError = error; if (settings != null) settings.Refresh(); if (error == null && !hidden) bubble.Say(Lang.T("Я научился болтать! Спроси что-нибудь")); });
            });
        }
        void Unteach() { try { brain.Erase(); brainError = null; } catch (Exception) { brainError = Lang.T("не всё удалилось, попробуй ещё раз"); } }

        SettingsWindow settings; DispatcherTimer hush;
        SettingsLinks Links()
        {
            return new SettingsLinks
            {
                Brain = brain, BrainError = () => brainError, Teach = Teach, Unteach = Unteach,
                Changed = delegate { Apply(); Save(); }, Key = KeyWindow, Auto = Auto, ToggleAuto = ToggleAuto, HasKey = () => mem.GetKey() != "", Collars = Collars, CollarNames = CollarNames,
                Sample = delegate(double v)
                {
                    sound.Volume = v; sound.Play("meow", 0.7, 0.05); // послушать выбранную громкость, а потом вернуть настоящую
                    if (hush != null) hush.Stop(); hush = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.6) }; hush.Tick += delegate { hush.Stop(); sound.Volume = mem.Volume; }; hush.Start();
                }, Renamed = delegate(string n) { if (!hidden) bubble.Say(Lang.F("{0}? Мне нравится!", n)); }, Reopen = Reopen
            };
        }
        /// <summary>Сменили язык: окно настроек открывается заново на том же месте.</summary>
        void Reopen() { if (settings == null) return; double x = settings.Left, y = settings.Top; settings.Close(); OpenSettings(false); settings.Left = x; settings.Top = y; }
        void OpenSettings(bool rename)
        {
            if (settings == null)
            {
                settings = new SettingsWindow(mem, cat, Links()); settings.Closed += delegate { settings = null; };
                settings.Icon = Art.Portrait(Array.IndexOf(Skin.All, Coat)); settings.Show();
            }
            settings.Activate(); if (rename) settings.EditName();
        }

        void BuildMenu()
        {
            menu.Items.Clear();
            if (faceSkin != mem.Skin) { faceSkin = mem.Skin; using (var m = new MemoryStream(Png(Art.Portrait(Array.IndexOf(Skin.All, Coat))))) using (var b = new System.Drawing.Bitmap(m)) face = new System.Drawing.Bitmap(b); }
            var head = new HeadItem(face, mem.Name, new[] { 1 - cat.Hunger, cat.Energy, cat.Fun }, Scale); head.Click += delegate { OpenSettings(false); };
            menu.Items.Add(head);
            menu.Items.Add(Item("Покормить", Feed));
            menu.Items.Add(Item("Поиграть", delegate { cat.Command("play", world); }));
            menu.Items.Add(Item("Поговорить…", OpenChat));
            menu.Items.Add(Item("Позвать к себе", delegate { cat.Command("come", world); }));
            menu.Items.Add(Item("Уложить спать", delegate { cat.Command("sleep", world); }));
            menu.Items.Add(new Forms.ToolStripSeparator());
            Forms.ToolStripMenuItem toys = Item("Игрушки", null);
            toys.DropDownItems.Add(Item("Клубок", delegate { if (cat.Ball == null) GiveBall(); else { cat.Ball = null; ballWin.Hide(); } }, cat.Ball != null));
            toys.DropDownItems.Add(Item("Коробка", delegate { if (cat.Crate == null) GiveBox(); else TakeBox(); }, cat.Crate != null));
            toys.DropDownItems.Add(Item("Выпустить бабочку", delegate { FreeMoth(true); }));
            menu.Items.Add(toys);
            Forms.ToolStripMenuItem show = Item("Показать", null);
            string[] tricks = { "icon", "Трогать значки на панели", "cot", "Полежать в лежанке", "scratch", "Точить когти", "groom", "Умываться", "hang", "Свесить лапы с окна", "loaf", "Лечь буханкой", "roll", "Валяться пузом вверх", "knead", "Месить лапками", "itch", "Чесать ухо", "spin", "Ловить свой хвост", "dance", "Танцевать", "yawn", "Зевнуть", "stretch", "Потянуться" };
            for (int i = 0; i < tricks.Length; i += 2) { string what = tricks[i]; show.DropDownItems.Add(Item(tricks[i + 1], delegate { cat.Command(what, world); })); }
            show.DropDownItems.Add(Item(cat.Lowered ? "Вернуться наверх" : "Спуститься к краю экрана", delegate { cat.Command("low", world); }));
            menu.Items.Add(show);
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add(Item("Сменить кличку…", delegate { OpenSettings(true); }));
            menu.Items.Add(Item("Настройки…", delegate { OpenSettings(false); }));
            menu.Items.Add(Item(mem.Hidden ? "Показать котика" : "Спрятать котика", delegate { mem.Hidden = !mem.Hidden; Save(); }));
            menu.Items.Add(Item("Выход", Quit));
            menu.ShowImageMargin = false; ((Forms.ToolStripDropDownMenu)show.DropDown).ShowImageMargin = false; paint.Dress(menu, menuFont);
        }

        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        static string Exe { get { return "\"" + Process.GetCurrentProcess().MainModule.FileName + "\""; } }
        static bool Auto() { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && (k.GetValue(Setup.Short) as string) == Exe; }
        static void ToggleAuto()
        {
            bool on = Auto();
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey)) if (on) k.DeleteValue(Setup.Short, false); else k.SetValue(Setup.Short, Exe);
        }

        void KeyWindow()
        {
            var w = new Window { Resources = Look.Dress(), Background = Look.Paper, Foreground = Look.Ink, Title = Lang.T("Мурсор: подключить Claude"), SizeToContent = SizeToContent.WidthAndHeight, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterScreen, Topmost = true, FontSize = 14, FontFamily = new FontFamily("Segoe UI") };
            var p = new StackPanel { Margin = new Thickness(20), Width = 400 };
            p.Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, Text = Lang.T("С ключом Claude API кот понимает обычную речь, а не только простые команды. Ключ создаётся на platform.claude.com, каждый ответ оплачивается с вашего счёта там. В Claude уходят только ваши сообщения коту, его состояние и то, что он запомнил.") });
            var box = new PasswordBox { Margin = new Thickness(0, 14, 0, 14), Padding = new Thickness(6) };
            System.Windows.Automation.AutomationProperties.SetName(box, Lang.T("Ключ Claude API"));
            p.Children.Add(box);
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var off = new Button { Content = Lang.T("Отключить"), Padding = new Thickness(14, 5, 14, 5), Margin = new Thickness(0, 0, 8, 0), IsEnabled = mem.Key != "" };
            var ok = new Button { Content = Lang.T("Сохранить"), Padding = new Thickness(14, 5, 14, 5), IsDefault = true };
            off.Click += delegate { mem.SetKey(""); Save(); w.Close(); };
            ok.Click += delegate { if (box.Password.Trim() != "") { mem.SetKey(box.Password.Trim()); Save(); } w.Close(); };
            row.Children.Add(off); row.Children.Add(ok); p.Children.Add(row);
            w.Content = p; w.Loaded += delegate { w.Activate(); box.Focus(); };
            w.Show();
        }

        void Quit() { Save(); brain.Dispose(); tray.Visible = false; Application.Current.Shutdown(); }

        // ---------- Картинки ----------

        static RenderTargetBitmap Draw(Act a, double t, int face, Skin skin, double zoom) { return Draw(a, t, face, skin, zoom, -1, true); }
        static RenderTargetBitmap Draw(Act a, double t, int face, Skin skin, double zoom, double degrees, bool floor, double fall = 0)
        {
            var v = new CatView { Skin = skin, Zoom = zoom };
            v.Fall = fall; if (a == Act.Sleep) v.Back(!floor);
            v.Show(a, t, face, floor);
            if (degrees >= 0) v.Spin(degrees);
            v.Measure(new Size(CatView.Side * zoom, CatView.Side * zoom)); v.Arrange(new Rect(0, 0, CatView.Side * zoom, CatView.Side * zoom));
            var b = new RenderTargetBitmap((int)(CatView.Side * zoom), (int)(CatView.Side * zoom), 96, 96, PixelFormats.Pbgra32);
            b.Render(v);
            return b;
        }

        static byte[] Face(int size) { return Face(size, Skin.All[0]); }
        static byte[] Face(int size, Skin skin) { return Png(Portrait(skin, size)); }
        static byte[] Png(BitmapSource pic)
        {
            var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(pic));
            using (var m = new MemoryStream()) { e.Save(m); return m.ToArray(); }
        }
        static BitmapSource Portrait(Skin skin, int size)
        {
            // Голова сидящего кота занимает квадрат 74 на 74 вокруг точки (146, 110)
            double z = size / 74.0;
            var crop = new CroppedBitmap(Draw(Act.Sit, 0, 1, skin, z), new Int32Rect((int)(109 * z), (int)(73 * z), size, size));
            crop.Freeze(); return crop;
        }

        static System.Drawing.Icon Icon(int size)
        {
            using (var m = new MemoryStream(Face(size))) using (var b = new System.Drawing.Bitmap(m)) return System.Drawing.Icon.FromHandle(b.GetHicon());
        }

        static void WriteIcon(string path)
        {
            int[] sizes = { 16, 24, 32, 48, 64, 128, 256 };
            using (var w = new BinaryWriter(File.Create(path)))
            {
                w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
                var data = new byte[sizes.Length][]; int at = 6 + 16 * sizes.Length;
                for (int i = 0; i < sizes.Length; i++)
                {
                    data[i] = Face(sizes[i]);
                    w.Write((byte)(sizes[i] % 256)); w.Write((byte)(sizes[i] % 256)); w.Write((short)0); w.Write((short)1); w.Write((short)32); w.Write(data[i].Length); w.Write(at);
                    at += data[i].Length;
                }
                foreach (byte[] d in data) w.Write(d);
            }
        }

        /// <summary>Лист со всеми позами, чтобы проверять рисунок глазами.</summary>
        static void WriteSheet(string path)
        {
            Array acts = Enum.GetValues(typeof(Act));
            const int cols = 7, side = 200;
            int rows = (acts.Length + Skin.All.Length + cols - 1) / cols;
            var d = new DrawingVisual();
            using (DrawingContext c = d.RenderOpen())
            {
                c.DrawRectangle(new SolidColorBrush(Color.FromRgb(0xC9, 0xD8, 0xE6)), null, new Rect(0, 0, cols * side, rows * side));
                for (int i = 0; i < acts.Length + Skin.All.Length; i++)
                {
                    bool pose = i < acts.Length;
                    Act a = pose ? (Act)acts.GetValue(i) : Act.Sit;
                    double x = i % cols * side, y = i / cols * side;
                    c.DrawImage(Draw(a, 0.4, 1, pose ? Skin.All[0] : Skin.All[i - acts.Length], 1), new Rect(x - 20, y - 5, 240, 240));
#pragma warning disable 618
                    c.DrawText(new FormattedText(pose ? a.ToString() : "skin", System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 13, Brushes.Black), new Point(x + 6, y + 4));
#pragma warning restore 618
                }
            }
            var b = new RenderTargetBitmap(cols * side, rows * side, 96, 96, PixelFormats.Pbgra32); b.Render(d);
            var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b));
            using (FileStream f = File.Create(path)) e.Save(f);
        }

        /// <summary>Покадровая лента: шаг, галоп и клавиатура.</summary>
        static void WriteStrip(string path)
        {
            Act[] acts = { Act.Walk, Act.Run, Act.Jump, Act.Land, Act.Sleep, Act.Sleep, Act.Sit, Act.Type }; double[] from = { 1, 1, 0, 0, 1, 1.2, 1, 1.2 }, len = { 0.792, 0.5, 1, 0.2, 5, 5, 0.1, 0.6 };
            const int n = 8, w = 190, h = 150;
            var d = new DrawingVisual();
            using (DrawingContext c = d.RenderOpen())
            {
                c.DrawRectangle(new SolidColorBrush(Color.FromRgb(0xC9, 0xD8, 0xE6)), null, new Rect(0, 0, n * w, acts.Length * h));
                for (int r = 0; r < acts.Length; r++)
                {
                    c.DrawLine(new Pen(Brushes.SlateGray, 1), new Point(0, r * h + 136), new Point(n * w, r * h + 136));
                    for (int i = 0; i < n; i++) c.DrawImage(Draw(acts[r], from[r] + len[r] * i / n, 1, Skin.All[0], 1, acts[r] == Act.Spin ? i * 360.0 / n : acts[r] == Act.Sit ? i * 180.0 / (n - 1) : -1, r != 5, acts[r] == Act.Jump ? -800 + i * 1600.0 / (n - 1) : 0), new Rect(i * w - 25, r * h - 40, 240, 240));
                }
            }
            var b = new RenderTargetBitmap(n * w, acts.Length * h, 96, 96, PixelFormats.Pbgra32); b.Render(d);
            var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b));
            using (FileStream f = File.Create(path)) e.Save(f);
        }

        /// <summary>Все окрасы в разных позах, с ошейниками и разным взглядом.</summary>
        static void WriteLooks(string path)
        {
            Act[] acts = { Act.Sit, Act.Sit, Act.Look, Act.Walk, Act.Run, Act.Sleep, Act.Type, Act.Beg, Act.Groom, Act.Dance }; const int w = 170, h = 150;
            double[] lx = { 0, 1, -1, 0.5, 0, 0, 0, 0, 0, 0 }, ly = { 0, -0.9, 0.6, 0, 0, 0, 0, 0, 0, 0 };
            var d = new DrawingVisual();
            using (DrawingContext c = d.RenderOpen())
            {
                c.DrawRectangle(new SolidColorBrush(Color.FromRgb(0xC9, 0xD8, 0xE6)), null, new Rect(0, 0, acts.Length * w, Skin.All.Length * h));
                for (int r = 0; r < Skin.All.Length; r++) for (int i = 0; i < acts.Length; i++)
                {
                    var v = new CatView { Skin = Skin.All[r], LookX = lx[i], LookY = ly[i], Collar = r % 2 == 1 ? (Color?)Collars[1 + r / 2] : null };
                    v.Show(acts[i], 1.3, 1, true); v.Measure(new Size(240, 240)); v.Arrange(new Rect(0, 0, 240, 240));
                    var one = new RenderTargetBitmap(240, 240, 96, 96, PixelFormats.Pbgra32); one.Render(v); c.DrawImage(one, new Rect(i * w - 35, r * h - 40, 240, 240));
                }
            }
            var b = new RenderTargetBitmap(acts.Length * w, Skin.All.Length * h, 96, 96, PixelFormats.Pbgra32); b.Render(d);
            var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b));
            using (FileStream f = File.Create(path)) e.Save(f);
        }

        [STAThread]
        static void Main(string[] args)
        {
            Lang.Use("");
            if (args.Length == 2 && args[0] == "--sheet") { WriteSheet(args[1]); return; }
            if (args.Length == 2 && args[0] == "--setup-look")
            {
                Window q = Setup.Build(true); var f = (FrameworkElement)q.Content; q.Content = null; f.Resources = Look.Dress(); var back = new Border { Background = Look.Paper, Child = f }; TextBlock.SetFontFamily(back, new FontFamily("Segoe UI")); TextBlock.SetFontSize(back, 14);
                back.Measure(new Size(2000, 2000)); back.Arrange(new Rect(back.DesiredSize)); back.UpdateLayout(); var shot = new RenderTargetBitmap((int)back.ActualWidth, (int)back.ActualHeight, 96, 96, PixelFormats.Pbgra32); shot.Render(back); File.WriteAllBytes(args[1], Png(shot)); return;
            }
            if (args.Length == 2 && args[0] == "--faces") // мордочки всех окрасов в ряд, для src/art/faces.png
            {
                var row = new DrawingVisual(); using (DrawingContext dc = row.RenderOpen()) for (int i = 0; i < Skin.All.Length; i++) dc.DrawImage(Portrait(Skin.All[i], 128), new Rect(i * 128, 0, 128, 128));
                var all = new RenderTargetBitmap(128 * Skin.All.Length, 128, 96, 96, PixelFormats.Pbgra32); all.Render(row); File.WriteAllBytes(args[1], Png(all)); return;
            }
            if (args.Length == 2 && args[0] == "--settings")
            {
                var born = new Memory { Born = DateTime.UtcNow.AddDays(-4) }; var sw = new SettingsWindow(born, new Cat(1), new SettingsLinks { Collars = Collars, CollarNames = CollarNames }); for (int i = 0; i < 20; i++) sw.Step(0.05);
                FrameworkElement f = sw.Sheet; sw.Content = null; f.Measure(new Size(2000, 2000)); f.Arrange(new Rect(f.DesiredSize)); f.UpdateLayout();
                var shot = new RenderTargetBitmap((int)(f.ActualWidth + 36) * 3 / 2, (int)(f.ActualHeight + 36) * 3 / 2, 144, 144, PixelFormats.Pbgra32); shot.Render(f);
                var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(shot)); using (FileStream o = File.Create(args[1])) png.Save(o); return;
            }
            if (args.Length == 2 && args[0] == "--strip") { WriteStrip(args[1]); return; }
            if (args.Length == 2 && args[0] == "--looks") { WriteLooks(args[1]); return; }
            if (args.Length == 2 && args[0] == "--film") { Film.Write(args[1]); return; }
            if (args.Length == 2 && args[0].StartsWith("--acts")) { Film.Acts(args[1], args[0][6] - '0'); return; }
            if (args.Length == 2 && args[0] == "--big") { Film.Big(args[1]); return; }
            if (args.Length == 2 && args[0] == "--moves") { Film.Moves(args[1]); return; }
            if (args.Length == 2 && args[0] == "--icon") { WriteIcon(args[1]); return; }
            if (Setup.Run(args)) return;
            bool first; // второй кот не нужен
            using (new Mutex(true, "Mursor.OneCat", out first))
            {
                if (!first) return;
                Forms.Application.EnableVisualStyles();
                using (System.Drawing.Graphics g = System.Drawing.Graphics.FromHwnd(IntPtr.Zero)) Scale = g.DpiX / 96.0;
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                var cat = new App(Scale, args.Length == 2 && args[0] == "--do" ? args[1] : null);
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey, true)) // прежнее имя программы в автозапуске
                    if (k != null && k.GetValue("Kotik") != null) { k.DeleteValue("Kotik", false); k.SetValue(Setup.Short, Exe); }
                // Установщик и удаление просят кота сохраниться и выйти
                var quit = new EventWaitHandle(false, EventResetMode.AutoReset, "Mursor.Quit");
                ThreadPool.RegisterWaitForSingleObject(quit, delegate { app.Dispatcher.BeginInvoke((Action)cat.Quit); }, null, -1, true);
                app.Run();
            }
        }
    }
}
