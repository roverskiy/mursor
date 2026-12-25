using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Kotik
{
    /// <summary>Покадровая съёмка целых сценок в выдуманном мире: видно, как кот движется, без мыши и настоящих окон.</summary>
    static class Film
    {
        const int N = 12, W = 170, H = 200;

        static WorldState World(params Plat[] more) { var w = new WorldState { CursorX = 900, CursorY = 500 }; w.Plats.Add(new Plat { L = 0, R = 1500, Y = 800 }); w.Plats.AddRange(more); return w; }

        static void Put(DrawingContext dc, FrameworkElement v, double x, double y, int w, int h)
        {
            v.Measure(new Size(w, h)); v.Arrange(new Rect(0, 0, w, h));
            var b = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); b.Render(v); dc.DrawImage(b, new Rect(x, y, w, h));
        }

        /// <summary>act вызывается каждый шаг. Снимается от from секунд через каждые step.</summary>
        static void Scene(DrawingContext dc, int row, WorldState w, Cat c, Action<double> act, double from, double step, int skin, bool hat)
        {
            var v = new CatView { Skin = Skin.All[skin], Hat = hat, Collar = skin % 2 == 0 ? (Color?)Colors.Crimson : null }; int shot = 0; double t = 0;
            for (int i = 0; shot < N && i < 60 * 60; i++)
            {
                double dt = 1 / 60.0; t += dt; act(t); c.Tick(dt, w);
                double lx = w.CursorX - c.X, ly = w.CursorY - c.Y + 60; if (c.Moth != null) { lx = c.Moth.X - c.X; ly = c.Moth.Y - c.Y + 60; } if (c.Ball != null) { lx = c.Ball.X - c.X; ly = c.Ball.Y - c.Y + 60; }
                double d = Math.Max(60, Math.Sqrt(lx * lx + ly * ly)); v.LookX = lx / d; v.LookY = ly / d; v.Squint = c.Moth != null && c.Moth.OnCat;
                v.Tick(dt, c, 0);
                if (t < from + shot * step) continue;
                double ox = shot * W + W / 2 - c.X, oy = row * H + 176 - (c.Y > 700 ? 800 : c.Y); shot++;
                dc.PushClip(new RectangleGeometry(new Rect((shot - 1) * W, row * H, W, H)));
                foreach (Plat p in w.Plats) dc.DrawLine(new Pen(Brushes.SlateGray, 1), new Point(p.L + ox, p.Y + oy), new Point(p.R + ox, p.Y + oy));
                if (c.Cot != null) Put(dc, new CotView(), c.Cot.X + ox - CotView.W / 2, c.Cot.Y + oy - CotView.Down, (int)CotView.W, (int)CotView.H);
                if (c.Crate != null && c.Act != Act.Box) Put(dc, new CrateView(), c.Crate.X + ox - 66, c.Crate.Y + oy - 47, 132, 54);
                Put(dc, v, c.X + ox - 120, c.Y + oy - 176, 240, 240);
                if (c.Ball != null) Put(dc, new BallView { Turn = c.Ball.Turn }, c.Ball.X + ox - 18, c.Ball.Y + oy - 32, 36, 36);
                if (c.Moth != null) Put(dc, new MothView { T = c.Moth.T, Kind = c.Moth.Color, Rest = c.Moth.OnCat }, c.Moth.X + ox - 18, c.Moth.Y + oy - 18, 36, 36);
                dc.Pop();
            }
        }

        static Cat Ready(int seed, WorldState w, double x) { var c = new Cat(seed) { X = x, Y = 780 }; for (int i = 0; i < 120; i++) c.Tick(1 / 60.0, w); return c; }

        /// <summary>Несколько поз крупно, чтобы сравнить с образцом.</summary>
        public static void Big(string path)
        {
            const int w = 600, h = 540; const double z = 4.1; Act[] acts = { Act.Walk, Act.Sit, Act.Run, Act.Scratch, Act.Groom, Act.Sleep, Act.Beg, Act.Loaf }; double[] at = { 0.62, 1, 0.15, 0.5, 1.2, 1, 0.35, 0.3 };
            var d = new DrawingVisual();
            using (DrawingContext dc = d.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0xFB, 0xF9, 0xF3)), null, new Rect(0, 0, 4 * w, 2 * h));
                for (int i = 0; i < acts.Length; i++)
                {
                    var v = new CatView { Zoom = z, LookX = 0.4, LookY = -0.3 }; v.Show(acts[i], at[i], 1, false);
                    dc.PushClip(new RectangleGeometry(new Rect(i % 4 * w, i / 4 * h, w, h))); Put(dc, v, i % 4 * w + 320 - CatView.AX * z, i / 4 * h + 490 - CatView.AY * z, (int)(240 * z), (int)(240 * z)); dc.Pop();
                }
            }
            var b = new RenderTargetBitmap(4 * w, 2 * h, 96, 96, PixelFormats.Pbgra32); b.Render(d);
            var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b));
            using (FileStream f = File.Create(path)) e.Save(f);
        }

        /// <summary>Каждое занятие отдельной строкой, крупно и во времени. part — какая часть списка.</summary>
        /// <summary>Ходьба и лазание: полтора круга шагов подряд.</summary>
        static void Stroll(string path)
        {
            const int w = 190, h = 180, n = 13, rows = 4; const double z = 1.5; var d = new DrawingVisual();
            using (DrawingContext dc = d.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0xC9, 0xD8, 0xE6)), null, new Rect(0, 0, n * w, rows * h));
                for (int r = 0; r < rows; r++)
                {
                    var c = new Cat(1) { X = 500, Y = 500 }; c.Act = r == 2 ? Act.Climb : Act.Walk; c.ActLen = 9; var v = new CatView { Zoom = z, LookX = 0.8, LookY = -0.2, Skin = Skin.All[r == 3 ? 5 : 0] }; int shot = 0;
                    for (int i = 0; shot < n; i++)
                    {
                        c.ActT += 1 / 60.0; c.Stride += 0.9 * z; v.Tick(1 / 60.0, c, 0); if (i < 60 + (r == 1 ? 39 : 0) || i % 3 > 0) continue;
                        dc.PushClip(new RectangleGeometry(new Rect(shot * w, r * h, w, h))); Put(dc, v, shot * w + w / 2 - CatView.AX * z, r * h + 168 - CatView.AY * z - (r == 2 ? 40 : 0), (int)(240 * z), (int)(240 * z)); dc.Pop(); shot++;
                    }
                }
            }
            var b = new RenderTargetBitmap(n * w, rows * h, 96, 96, PixelFormats.Pbgra32); b.Render(d);
            var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b));
            using (FileStream f = File.Create(path)) e.Save(f);
        }

        /// <summary>Поворот морды назад: каждый второй кадр при 60 кадрах в секунду.</summary>
        static void Glances(string path)
        {
            const int w = 150, h = 170, n = 17; const double z = 1.5; Act[] acts = { Act.Loaf, Act.Loaf, Act.Sit, Act.Hang, Act.Stalk }; var d = new DrawingVisual(); CatView.ForceCurl = true;
            using (DrawingContext dc = d.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0xC9, 0xD8, 0xE6)), null, new Rect(0, 0, n * w, acts.Length * h));
                for (int r = 0; r < acts.Length; r++)
                {
                    var c = new Cat(1) { X = 500, Y = 500 }; c.Act = acts[r]; c.ActLen = 9; var v = new CatView { Zoom = z, LookX = 0.8, LookY = -0.2, Hat = r == 1, Collar = r == 1 ? (Color?)Color.FromRgb(0x7A, 0x4F, 0xC8) : null };
                    for (int i = 0; i < 150; i++) { c.ActT += 1 / 60.0; v.Tick(1 / 60.0, c, 0); }
                    v.LookX = -0.8;
                    for (int i = 0; i < n * 2; i++) { c.ActT += 1 / 60.0; v.Tick(1 / 60.0, c, 0); if (i % 2 > 0) continue; dc.PushClip(new RectangleGeometry(new Rect(i / 2 * w, r * h, w, h))); Put(dc, v, i / 2 * w + w / 2 - 20 - CatView.AX * z, r * h + 158 - CatView.AY * z, (int)(240 * z), (int)(240 * z)); dc.Pop(); }
                }
            }
            var b = new RenderTargetBitmap(n * w, acts.Length * h, 96, 96, PixelFormats.Pbgra32); b.Render(d);
            var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b));
            using (FileStream f = File.Create(path)) e.Save(f);
        }

        /// <summary>Проверка на падения: кот рисуется до первого шага и после любой смены занятия, лицом в обе стороны.</summary>
        static void Sturdy(string path)
        {
            Array acts = Enum.GetValues(typeof(Act)); int drawn = 0; var size = new Size(240, 240); var spot = new Rect(size);
            var fresh = new CatView(); fresh.Measure(size); fresh.Arrange(spot); drawn++;
            foreach (Act a in acts)
                foreach (Act b in acts)
                {
                    var c = new Cat(drawn) { X = 500, Y = 500 }; var v = new CatView { LookX = 0.5, LookY = -0.2 }; c.Act = a; c.ActLen = 2;
                    for (int i = 0; i < 14; i++)
                    {
                        if (i == 4) { c.Act = b; c.ActT = 0; c.ClawWall = drawn % 2 == 0; } if (i == 8 && drawn % 3 == 0) c.Face = -c.Face;
                        c.ActT += 1 / 40.0; c.Stride += 2; v.Tick(1 / 40.0, c, i); v.InvalidateVisual(); v.Measure(size); v.Arrange(spot); v.UpdateLayout(); drawn++;
                    }
                }
            // Сколько стоит один кадр в каждом занятии
            var cost = new System.Text.StringBuilder(); var w = new System.Diagnostics.Stopwatch();
            foreach (Act a in acts)
            {
                var c = new Cat(3) { X = 500, Y = 500 }; var v = new CatView { LookX = 0.5, LookY = -0.2 }; c.Act = a; c.ActLen = 5; var ms = new System.Collections.Generic.List<double>();
                for (int i = 0; i < 120; i++)
                {
                    c.ActT += 1 / 60.0; c.Stride += 1.5; w.Restart(); v.Tick(1 / 60.0, c, 0); v.InvalidateVisual(); v.Measure(size); v.Arrange(spot); v.UpdateLayout(); ms.Add(w.Elapsed.TotalMilliseconds);
                }
                ms.Sort(); cost.Append(a + " " + ms[60].ToString("0.0") + "/" + ms[114].ToString("0.0") + "/" + ms[119].ToString("0.0") + "  ");
            }
            File.WriteAllText(path, "ок: нарисовано " + drawn + "\r\nмс на кадр (середина/95%/худший): " + cost);
        }

        /// <summary>Переходы между позами: каждый второй кадр при 60 кадрах в секунду.</summary>
        static void Swaps(string path)
        {
            Act[,] go = { { Act.Sit, Act.Walk }, { Act.Walk, Act.Sit }, { Act.Sit, Act.Loaf }, { Act.Loaf, Act.Stretch }, { Act.Sit, Act.Eat }, { Act.Eat, Act.Sit }, { Act.Sit, Act.Itch }, { Act.Loaf, Act.Roll }, { Act.Roll, Act.Sit } };
            const int w = 170, h = 165, n = 12; const double z = 1.35; int rows = go.GetLength(0); var d = new DrawingVisual(); CatView.ForceCurl = true;
            using (DrawingContext dc = d.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0xC9, 0xD8, 0xE6)), null, new Rect(0, 0, n * w, rows * h));
                for (int r = 0; r < rows; r++)
                {
                    var c = new Cat(1) { X = 500, Y = 500 }; c.Act = go[r, 0]; c.ActLen = 9; var v = new CatView { Zoom = z, LookX = 0.5, LookY = -0.2 };
                    for (int i = 0; i < 70; i++) { c.ActT += 1 / 60.0; if (c.Act == Act.Walk) c.Stride += 0.9; v.Tick(1 / 60.0, c, 0); }
                    c.Act = go[r, 1]; c.ActT = 0; c.ActLen = 3;
                    for (int i = 0; i < n * 2; i++)
                    {
                        c.ActT = i / 60.0; if (c.Act == Act.Walk) c.Stride += 0.9; v.Tick(1 / 60.0, c, 0); if (i % 2 > 0) continue;
                        dc.PushClip(new RectangleGeometry(new Rect(i / 2 * w, r * h, w, h))); Put(dc, v, i / 2 * w + w / 2 - CatView.AX * z, r * h + 150 - CatView.AY * z, (int)(240 * z), (int)(240 * z)); dc.Pop();
                    }
                }
            }
            var b = new RenderTargetBitmap(n * w, rows * h, 96, 96, PixelFormats.Pbgra32); b.Render(d);
            var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b));
            using (FileStream f = File.Create(path)) e.Save(f);
        }

        public static void Acts(string path, int part)
        {
            if (part == 3) { Swaps(path); return; }
            if (part == 4) { Sturdy(path); return; }
            if (part == 5) { Glances(path); return; }
            if (part == 6) { Stroll(path); return; }
            Act[][] all = { new[] { Act.Sit, Act.Hiss, Act.Watch, Act.Pet, Act.Loaf, Act.Sleep, Act.Yawn, Act.Itch }, new[] { Act.Eat, Act.Bat, Act.Beg, Act.Type, Act.Dance, Act.Box, Act.Roll, Act.Hang }, new[] { Act.Climb, Act.Mount, Act.Held, Act.Jump, Act.Stretch, Act.Stalk, Act.Scratch, Act.Spin } };
            const int w = 210, h = 200, n = 10; const double z = 1.6; Act[] acts = all[part]; var d = new DrawingVisual(); CatView.ForceCurl = true;
            using (DrawingContext dc = d.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0xC9, 0xD8, 0xE6)), null, new Rect(0, 0, n * w, acts.Length * h));
                for (int r = 0; r < acts.Length; r++)
                {
                    Act a = acts[r]; var c = new Cat(1) { X = 500, Y = 500 }; c.Act = Act.Sit; c.ActLen = 9; var v = new CatView { Zoom = z, LookX = 0.5, LookY = -0.2 };
                    for (int i = 0; i < 30; i++) { c.ActT += 1 / 60.0; v.Tick(1 / 60.0, c, 0); }
                    double len = a == Act.Yawn ? 2.6 : a == Act.Stretch ? 2.7 : a == Act.Mount ? 0.62 : a == Act.Jump ? 0.7 : a == Act.Box ? 8 : a == Act.Type ? 2.2 : a == Act.Itch ? 1 : a == Act.Hiss ? 1.5 : 3, from = a == Act.Sleep || a == Act.Loaf ? 1.5 : 0; c.Act = a; c.ActT = 0; c.ActLen = len; c.ClawWall = true; int shot = 0, keys = 0;
                    for (int i = 0; shot < n; i++)
                    {
                        c.ActT = i / 60.0; if (a == Act.Climb || a == Act.Spin) c.Stride = i * 1.7; if (a == Act.Jump) c.VY = -560 + 1120 * i / 42.0; if (a == Act.Type && i > 70 && i % 9 == 0) keys++;
                        v.Tick(1 / 60.0, c, keys); if (c.ActT < from + shot * len / n) continue;
                        dc.PushClip(new RectangleGeometry(new Rect(shot * w, r * h, w, h))); Put(dc, v, shot * w + w / 2 - CatView.AX * z, r * h + 185 - CatView.AY * z - (a == Act.Climb || a == Act.Mount || a == Act.Hang ? 40 : 0), (int)(240 * z), (int)(240 * z)); dc.Pop(); shot++;
                    }
                }
            }
            var b = new RenderTargetBitmap(n * w, acts.Length * h, 96, 96, PixelFormats.Pbgra32); b.Render(d);
            var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b));
            using (FileStream f = File.Create(path)) e.Save(f);
        }

        /// <summary>Переходы между позами крупно по времени: здесь видны рывки.</summary>
        public static void Moves(string path)
        {
            const int rows = 9; var d = new DrawingVisual();
            using (DrawingContext dc = d.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0xC9, 0xD8, 0xE6)), null, new Rect(0, 0, N * W, rows * H));
                Action<double> none = delegate { };
                WorldState w = World(); w.CursorX = 760; w.CursorY = 780; Cat a = Ready(1, w, 500); a.Command("sit", w); Cat a0 = a; WorldState w0 = w; bool go = false;
                Scene(dc, 0, w, a, delegate(double t) { if (!go && t > 1) { go = true; a0.Command("come", w0); } }, 0.98, 0.05, 0, false); // встал и пошёл
                w = World(); a = Ready(5, w, 600); a.Command("loaf", w); bool up = false; Cat a1 = a; WorldState w1 = w;
                Scene(dc, 1, w, a, delegate(double t) { if (!up && t > 1.4) { up = true; a1.Command("sit", w1); } }, 0.05, 0.2, 0, false); // лёг булкой и встал
                w = World(); a = Ready(1, w, 600); a.Command("sit", w); Cat a2 = a;
                Scene(dc, 2, w, a, delegate(double t) { if (t > 0.5) a2.Face = -1; }, 0.45, 0.04, 0, false); // поворот сидя
                w = World(new Plat { Id = (IntPtr)1, L = 500, R = 1000, Y = 420, WL = 500, WR = 1000, WB = 760 }); w.CursorX = 700; w.CursorY = 400; a = Ready(2, w, 440); a.Command("come", w);
                Scene(dc, 3, w, a, none, 0.2, 0.3, 0, false); // лезет на окно
                a = Ready(2, w, 440); a.Command("come", w); for (int i = 0; i < 3000 && !(a.Act == Act.Climb && a.Y < 460); i++) a.Tick(1 / 60.0, w);
                Scene(dc, 4, w, a, none, 0.02, 0.08, 0, false); // перелезает через край
                w = World(); a = Ready(3, w, 600); a.Command("sleep", w); CatView.ForceCurl = true;
                Scene(dc, 5, w, a, none, 2.35, 0.1, 0, false); // зевнул и лёг
                w = World(); a = Ready(3, w, 600); a.Command("stretch", w);
                Scene(dc, 6, w, a, none, 0.9, 0.18, 0, false); // потянулся
                w = World(); a = Ready(3, w, 600); a.Bowl = new Bowl { X = 660, Y = 800 }; a.Feed(a.Bowl); for (int i = 0; i < 600 && a.Act != Act.Eat; i++) a.Tick(1 / 60.0, w);
                Scene(dc, 7, w, a, none, 0.02, 0.08, 0, false); // ест
                w = World(new Plat { Id = (IntPtr)1, L = 640, R = 1000, Y = 640, WL = 640, WR = 1000, WB = 760 }); w.CursorX = 760; w.CursorY = 620; a = Ready(2, w, 600); a.Command("come", w); for (int i = 0; i < 900 && a.Act != Act.Crouch; i++) a.Tick(1 / 60.0, w);
                Scene(dc, 8, w, a, none, 0.02, 0.085, 0, false); // прыжок на окно
            }
            var b = new RenderTargetBitmap(N * W, rows * H, 96, 96, PixelFormats.Pbgra32); b.Render(d);
            var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b));
            using (FileStream f = File.Create(path)) e.Save(f);
        }

        public static void Write(string path)
        {
            const int rows = 11; var d = new DrawingVisual();
            using (DrawingContext dc = d.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0xC9, 0xD8, 0xE6)), null, new Rect(0, 0, N * W, rows * H));
                Action<double> none = delegate { };
                // 0. Носят на руках туда-сюда
                WorldState w = World(); Cat a = Ready(1, w, 600); a.Grab(); WorldState w0 = w;
                Scene(dc, 0, w, a, delegate(double t) { w0.CursorX = 600 + 260 * Math.Sin(t * 5); w0.CursorY = 500; }, 0.3, 0.12, 0, true);
                // 1. Отпустили: падение и посадка
                w = World(); a = Ready(1, w, 600); a.Grab(); w.CursorX = 600; w.CursorY = 560; a.Tick(0.016, w); a.Release(200, 0);
                Scene(dc, 1, w, a, none, 0.02, 0.07, 1, false);
                // 2. Окно пропало из-под лап
                w = World(new Plat { Id = (IntPtr)1, L = 400, R = 900, Y = 560, WL = 400, WR = 900, WB = 780 }); a = new Cat(3) { X = 600, Y = 500 }; for (int i = 0; i < 60; i++) a.Tick(1 / 60.0, w); a.Command("sit", w); WorldState w2 = w;
                Scene(dc, 2, w, a, delegate(double t) { if (t > 0.3 && w2.Plats.Count > 1) w2.Plats.RemoveAt(1); }, 0.2, 0.09, 4, false);
                // 3. Бросили клубок
                w = World(); a = Ready(4, w, 500); a.Energy = 1; a.Ball = new Ball { X = 560, Y = 600, VX = 320, VY = -300 }; a.Fetch(w);
                Scene(dc, 3, w, a, none, 0.4, 0.3, 6, true);
                // 4. Запрыгивает в коробку и играет в прятки
                w = World(); a = Ready(5, w, 420); a.Crate = new Crate { X = 640, Y = 800 }; a.Command("box", w);
                Scene(dc, 4, w, a, none, 1.9, 0.17, 0, true);
                w = World(); a = Ready(5, w, 620); a.Crate = new Crate { X = 640, Y = 800 }; a.Command("box", w); WorldState w5 = w; Cat a5 = a;
                Scene(dc, 5, w, a, delegate(double t) { if (t > 13) w5.Typing = true; }, 4, 0.9, 5, false);
                // 6. Бабочка: охота; 7 — посадка на нос
                w = World(); a = Ready(6, w, 700); a.Energy = 1; a.Moth = new Moth(3) { X = 900, Y = 600 }; a.Command("sit", w); a.Spot(w);
                Scene(dc, 6, w, a, none, 1.2, 0.22, 2, false);
                w = World(); a = Ready(6, w, 700); a.Moth = new Moth(5) { X = 800, Y = 600 }; a.Command("sit", w); Cat a7 = a;
                Scene(dc, 7, w, a, delegate { if (a7.Act == Act.Sit && a7.ActT > 20) a7.ActT = 1; }, 9, 1, 0, true);
                // 8. Погладили хвост, потом голову
                w = World(); a = Ready(8, w, 700); a.Command("sit", w); Cat a8 = a;
                Scene(dc, 8, w, a, delegate(double t) { if (t > 0.4 && t < 0.42) a8.Stroke(200, "tail"); if (t > 3) a8.Stroke(3, "head"); }, 0.3, 0.38, 3, true);
                // 9. Запрыгивает в лежанку; 10 — занятия в ней
                w = World(); a = Ready(9, w, 760); a.Cot = new Cot { X = 640 }; a.Tick(0.016, w); a.Command("cot", w); Cat a9 = a;
                Scene(dc, 9, w, a, none, 0.4, 0.24, 0, true);
                Act[] cosy = { Act.Loaf, Act.Sleep, Act.Sit, Act.Look, Act.Groom, Act.Yawn, Act.Knead, Act.Stretch, Act.Pet, Act.Type, Act.Roll, Act.Beg }; WorldState w9 = w;
                Scene(dc, 10, w, a, delegate(double t) { int n = Math.Min(11, (int)(t / 1.5)); if (a9.InCot) { a9.Act = cosy[n]; a9.ActT = t - n * 1.5; a9.ActLen = 2.6; w9.Typing = cosy[n] == Act.Type; } }, 1.3, 1.5, 0, true);
            }
            var b = new RenderTargetBitmap(N * W, rows * H, 96, 96, PixelFormats.Pbgra32); b.Render(d);
            var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b));
            using (FileStream f = File.Create(path)) e.Save(f);
        }
    }
}
