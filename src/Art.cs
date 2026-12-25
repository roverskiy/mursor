using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Kotik
{
    /// <summary>Кусок рисунка: кадр целиком, туловище, голова или лапа. X, Y — место в исходном кадре, Eyes — где в нём глаза.</summary>
    public sealed class Cel { public BitmapSource Img; public double X, Y, W, H; public double[] Eyes; public byte[] Pix; public Dictionary<long, Cel> Bent; }

    /// <summary>Рисунки кота. Окрасы получаются перекраской рыжего.</summary>
    public static class Art
    {
        static readonly Dictionary<Skin, Dictionary<string, Cel>> ready = new Dictionary<Skin, Dictionary<string, Cel>>();

        public static Dictionary<string, Cel> For(Skin s)
        {
            Dictionary<string, Cel> d;
            if (ready.TryGetValue(s, out d)) return d;
            if (ready.Count > 1) ready.Clear(); // держим в памяти не больше двух окрасов
            return ready[s] = Load(s);
        }

        public static bool Has(Skin s) { return ready.ContainsKey(s); }

        /// <summary>Готовит окрас в стороне, чтобы кот не замирал, и сообщает, когда можно переодеваться.</summary>
        public static void Prepare(Skin s, Skin worn, System.Windows.Threading.Dispatcher ui, Action done)
        {
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                Dictionary<string, Cel> d = Load(s);
                ui.BeginInvoke((Action)delegate
                {
                    foreach (Skin old in new List<Skin>(ready.Keys)) if (old != worn) ready.Remove(old);
                    ready[s] = d; done();
                });
            });
        }

        /// <summary>Готовая мордочка окраса: все семь лежат в одной картинке в ряд.</summary>
        public static BitmapSource Portrait(int n)
        {
            if (faces == null) using (Stream f = Open("faces.png")) { faces = BitmapDecoder.Create(f, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0]; faces.Freeze(); }
            int q = faces.PixelHeight; var one = new CroppedBitmap(faces, new Int32Rect(n * q, 0, q, q)); one.Freeze(); return one;
        }
        static BitmapSource faces;

        static Stream Open(string name) { return Assembly.GetExecutingAssembly().GetManifestResourceStream("art." + name); }

        // Для окна настроек хватает сидячих рисунков: их мало, поэтому все окрасы готовятся почти сразу
        static readonly Dictionary<Skin, Dictionary<string, Cel>> dolls = new Dictionary<Skin, Dictionary<string, Cel>>();
        public static Dictionary<string, Cel> Doll(Skin s)
        {
            lock (dolls) { Dictionary<string, Cel> d; if (!dolls.TryGetValue(s, out d)) dolls[s] = d = Load(s, true); return d; }
        }
        public static void ForgetDolls() { lock (dolls) dolls.Clear(); }
        static bool Moving(string n) { foreach (string m in new[] { "walk", "run", "climb", "groom", "claw" }) if (n.StartsWith(m)) return true; return false; }

        static Dictionary<string, Cel> Load(Skin s) { return Load(s, false); }
        static Dictionary<string, Cel> Load(Skin s, bool few)
        {
            var jobs = new List<Action>();
            var sheets = new List<byte[]>(); var widths = new List<int>(); var all = new Dictionary<string, Cel>();
            using (var r = new StreamReader(Open("art.txt")))
            {
                string line;
                while ((line = r.ReadLine()) != null)
                {
                    string[] p = line.Split(' '); int n = int.Parse(p[1]); if (few && Moving(p[0])) continue;
                    while (sheets.Count <= n)
                        using (Stream f = Open("art" + sheets.Count + ".png"))
                        {
                            var b = new FormatConvertedBitmap(BitmapDecoder.Create(f, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0], PixelFormats.Bgra32, null, 0);
                            var px = new byte[b.PixelWidth * b.PixelHeight * 4]; b.CopyPixels(px, b.PixelWidth * 4, 0); sheets.Add(px); widths.Add(b.PixelWidth);
                        }
                    int x = int.Parse(p[2]), y = int.Parse(p[3]), w = int.Parse(p[4]), h = int.Parse(p[5]);
                    var c = new Cel { X = int.Parse(p[6]), Y = int.Parse(p[7]), W = w, H = h };
                    if (p.Length > 11) { c.Eyes = new double[4]; for (int i = 0; i < 4; i++) c.Eyes[i] = double.Parse(p[8 + i], CultureInfo.InvariantCulture); }
                    var bit = new byte[w * h * 4];
                    for (int i = 0; i < h; i++) Buffer.BlockCopy(sheets[n], ((y + i) * widths[n] + x) * 4, bit, i * w * 4, w * 4);
                    jobs.Add(delegate
                    {
                        if (s != Skin.All[0]) Paint(bit, c, s, p[0]);
                        BitmapSource img = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, bit, w * 4); img.Freeze(); c.Img = img;
                    });
                    all[p[0]] = c;
                }
            }
            System.Threading.Tasks.Parallel.Invoke(new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, jobs.ToArray());
            return all;
        }

        /// <summary>Рыжее становится мехом окраса, кремовое — грудкой, контур — контуром. Глаза и розовое не трогаем.</summary>
        static void Paint(byte[] b, Cel c, Skin s, string name)
        {
            int w = (int)c.W; double[] e = c.Eyes; bool halfLid = name.StartsWith("half"); bool level = e == null && (name.EndsWith("B") || name == "bow"), run = name.StartsWith("run") || name == "air" || name == "back" || name == "leg" || name == "tail2", low = name.StartsWith("sit") || name.StartsWith("groom"), front = name.StartsWith("front");
            double mx = e == null ? (level ? 314.5 : 307.5) : (e[0] + e[2]) / 2, my = e == null ? (level ? 142.5 : 117) : (e[1] + e[3]) / 2;
            int wash = name.StartsWith("groom") ? int.Parse(name.Substring(5)) : -1; bool shut = wash >= 14 && wash <= 28; // при умывании глаза закрыты, а на их месте бывает лапа
            double[] look = halfLid ? (name.EndsWith("B") ? new[] { 295.0, 142, 334, 143 } : new[] { 289.0, 121, 326, 113 }) : e;
            byte[] calm = Blur(b, w), tail = wash >= 0 && (s.Point != null || s.Spot1 != null) ? TailOf(b, c) : null; bool gloom = s.Fur.R < 110, isTail = name.StartsWith("tail") || name == "tip" || name == "walktail";
            for (int i = 0; i < b.Length; i += 4)
            {
                if (b[i + 3] == 0) continue;
                double bl = b[i], g = b[i + 1], r = b[i + 2], x = c.X + i / 4 % w, y = c.Y + i / 4 / w;
                double lum = (r + g + bl) / 3;
                if (look != null && !shut && !(wash == 13 && y > 121 && x > 300))
                {
                    double ax = (x - look[0] + 1) / 11, ay = (y - look[1] - 1) / 11.2, bx = (x - look[2] + 0.5) / 9.6, by = (y - look[3] - 1) / 11.2, d = Math.Sqrt(Math.Min(ax * ax + ay * ay, bx * bx + by * by));
                    if (d < 1.06 && (lum < 172 || r - bl < 55 || r - bl > 117))
                    {
                        // Радужка светится цветом окраса, в середине остаётся зрачок, блики и обводка не меняются
                        double down = d == Math.Sqrt(ax * ax + ay * ay) ? ay : by, ring = Clamp((d - 0.4) / 0.16) * Clamp((1.02 - d) / 0.1), warmth = Clamp((r - bl - 30) / 25) * Clamp((lum - 30) / 14);
                        double glow = 0.5 + 0.34 * Clamp(down * 0.7 + 0.5) + 0.26 * Clamp((lum - 60) / 110), iris = ring * warmth, pupil = (1 - Clamp((d - 0.4) / 0.16)) * warmth * 0.55;
                        b[i] = Byte((bl + (s.Eye.B * glow - bl) * iris) * (1 - pupil)); b[i + 1] = Byte((g + (s.Eye.G * glow - g) * iris) * (1 - pupil)); b[i + 2] = Byte((r + (s.Eye.R * glow - r) * iris) * (1 - pupil)); continue;
                    }
                }
                double warm = (r - bl) / Math.Max(1, r), cb = calm[i], cg = calm[i + 1], cr = calm[i + 2];
                double pink = Clamp((lum - 100) / 30) * Clamp((0.13 - (cg - cb) / Math.Max(1, cr)) / 0.06) * Clamp((cr - cg - 30) / 18); // по соседям, иначе розовое рассыпается крапинками
                double k = Clamp((warm - 0.17) / 0.17) * (1 - pink);
                Color fur = s.Fur, dark = s.Stripes ? s.Dark : Mix(s.Fur, s.Dark, 0.3), chest = s.Belly; double white = 0, pale = Clamp((0.34 - warm) / 0.17), px = x - mx, py = y - my;
                if (s.Spot1 != null && (isTail || tail != null && tail[i / 4] > 0)) { fur = s.Spot1.Value; dark = Mix(fur, s.Line, 0.25); }
                else if (s.Spot1 != null && name != "arm" && name != "leg")
                {
                    px += 5 * Math.Sin(py * 0.21) + 2.5 * Math.Sin(py * 0.63 + 1); py += 5 * Math.Sin(px * 0.17) + 2 * Math.Sin(px * 0.55);
                    if (In(px + 46, py + 36, 36, 34) || In(px + 105, py - 52, 34, 30) || In(px + 170, py - 5, 60, 80)) { fur = s.Spot1.Value; dark = Mix(fur, s.Line, 0.25); }
                    else if (In(px - 32, py + 44, 30, 32) || In(px + 62, py - 78, 24, 22)) { fur = s.Spot2.Value; dark = Mix(fur, s.Line, 0.3); }
                }
                if (s.Point != null)
                {
                    // Тёмные мордочка, уши, носочки и хвост с мягким краем
                    double at = Math.Max(Mask(px - 5, py - 7), Math.Max(Soft(px + 58, py + 34, 22, 30), Soft(px - 22, py + 54, 20, 30)));
                    if (py > 80 && !name.StartsWith("arm")) at = Math.Max(at, low ? Clamp((y - 243 + 9 * pale) / 9) : Clamp((y - (front ? 240 : run ? 212 : 226)) / 10)); if (name == "arm") at = Clamp((y - 222) / 20);
                    if (name == "loaf" && x > 246) at = Math.Max(at, Clamp((y - 205) / 9) * Clamp((0.42 - warm) / 0.2));
                    if (wash >= 0) at = Math.Max(at, tail[i / 4] / 255.0); if (wash >= 0 && CatView.Lifted(wash, x, y)) at = Math.Max(at, pale);
                    if (name == "leg") at = Clamp((150 - x) / 14); else if (isTail) at = 1; else if (run && x < 192) at = Math.Max(at, Clamp((192 - x) / 30) * Clamp((182 - y) / 22)); else if (!low && !run && !front && name != "loaf" && y < 160) at = Math.Max(at, Clamp((190 - x) / 14) * Clamp((158 - y) / 14));
                    fur = Mix(fur, s.Point.Value, at); dark = Mix(dark, s.Point.Value, at); chest = Mix(chest, s.Point.Value, at * 0.92);
                }
                Color to = lum >= 190 ? Mix(fur, Colors.White, Clamp((lum - 190) / 65) * (fur.R < 110 ? 0.12 : 0.35)) : lum >= 158 ? Mix(dark, fur, (lum - 158) / 32) : Mix(s.Line, dark, Clamp((lum - 72) / 86));
                if (k < 1 && pink < 0.5) white = 1 - k;
                double v = Clamp(lum / 241);
                double nr = to.R * k + (chest.R * v) * white + r * (1 - k - white), ng = to.G * k + (chest.G * v) * white + g * (1 - k - white), nb = to.B * k + (chest.B * v) * white + bl * (1 - k - white);
                if (gloom && pink > 0) { double hide = pink * (py > -10 && py < 60 && Math.Abs(px) > 14 ? 0.8 : 0.3); nr += (fur.R - nr) * hide; ng += (fur.G - ng) * hide; nb += (fur.B - nb) * hide; } // на тёмной шерсти румянец едва виден
                b[i] = Byte(nb); b[i + 1] = Byte(ng); b[i + 2] = Byte(nr);
            }
        }
        static double Mask(double x, double y) { double d = Math.Sqrt(x * x / 1150 + (y > 0 ? y * y / 620 : y * y / 1500)); return Ease01((1.12 - d) / 0.85) * 0.94; }
        static double Ease01(double v) { v = Clamp(v); return v * v * (3 - 2 * v); }

        /// <summary>Рисунок, размытый на пару точек.</summary>
        static byte[] Blur(byte[] b, int w)
        {
            int h = b.Length / 4 / w; var o = new byte[b.Length]; const int R = 2;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = (y * w + x) * 4; if (b[i + 3] == 0) continue; int n = 0, p = 0, q = 0, t = 0;
                    for (int v = Math.Max(0, y - R); v <= Math.Min(h - 1, y + R); v++) for (int u = Math.Max(0, x - R); u <= Math.Min(w - 1, x + R); u++) { int j = (v * w + u) * 4; if (b[j + 3] < 128) continue; n++; p += b[j]; q += b[j + 1]; t += b[j + 2]; }
                    if (n == 0) { o[i] = b[i]; o[i + 1] = b[i + 1]; o[i + 2] = b[i + 2]; } else { o[i] = (byte)(p / n); o[i + 1] = (byte)(q / n); o[i + 2] = (byte)(t / n); }
                }
            return o;
        }

        /// <summary>Где в кадре умывания хвост: заливка от его середины до тёмного контура.</summary>
        static byte[] TailOf(byte[] b, Cel c)
        {
            int w = (int)c.W, h = (int)c.H; var on = new byte[w * h]; var next = new Queue<int>();
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (c.X + x < 172 && c.Y + y > 222) next.Enqueue(y * w + x);
            while (next.Count > 0)
            {
                int i = next.Dequeue(); if (on[i] > 0 || b[i * 4 + 3] < 128 || (b[i * 4] + b[i * 4 + 1] + b[i * 4 + 2]) / 3 < 118) continue;
                int x = i % w, y = i / w; if (c.X + x > 212) continue; on[i] = 255;
                if (x > 0) next.Enqueue(i - 1); if (x < w - 1) next.Enqueue(i + 1); if (y > 0) next.Enqueue(i - w); if (y < h - 1) next.Enqueue(i + w);
            }
            var wide = new byte[w * h]; // контур тоже принадлежит хвосту
            for (int y = 2; y < h - 2; y++) for (int x = 2; x < w - 2; x++) { int n = 0; for (int v = -2; v <= 2; v++) for (int u = -2; u <= 2; u++) if (on[(y + v) * w + x + u] > 0) n++; wide[y * w + x] = on[y * w + x] > 0 ? (byte)255 : (byte)Math.Min(255, n * 25); }
            return wide;
        }

        static bool In(double x, double y, double a, double b) { return x * x / a / a + y * y / b / b < 1; }
        static double Soft(double x, double y, double a, double b) { return Clamp((1 - Math.Sqrt(x * x / a / a + y * y / b / b)) * 2.6); }
        static double Clamp(double v) { return Math.Max(0, Math.Min(1, v)); }
        static byte Byte(double v) { return (byte)Math.Max(0, Math.Min(255, v)); }
        static Color Mix(Color a, Color b, double k) { return Color.FromRgb((byte)(a.R + (b.R - a.R) * k), (byte)(a.G + (b.G - a.G) * k), (byte)(a.B + (b.B - a.B) * k)); }
    }

    public sealed partial class CatView
    {
        const double K = 0.42; // единиц в одной точке рисунка

        // Что нарисовать сейчас: туловище (или весь кот) и куда поставить голову
        string body, from = ""; double swapT = 9, leaveT = 9, offX, offY, glance = 1; bool whole, leaving, soft;

        static readonly Dictionary<string, Point> Feet = new Dictionary<string, Point> // точка на полу под туловищем
        {
            { "walk", P(232, 258) }, { "run", P(225, 261) }, { "groom", P(232, 258) }, { "claw", P(248, 252) }, { "bow", P(248, 251) }, { "stand", P(232, 258) },
            { "sit", P(232, 258) }, { "sitbare", P(232, 258) }, { "situp", P(232, 258) }, { "sititch", P(232, 258) }, { "climb", P(232, 258) }, { "back", P(225, 190) }, { "loaf", P(245, 226) }, { "front", P(256, 258) }, { "frontbare", P(256, 258) }, { "air", P(225, 190) }
        };
        static string Kind(string name) { return name == null ? "" : name.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9'); }
        static int Turnover(double v, int n) { return (int)(v - Math.Floor(v / n) * n) % n; }

        /// <summary>Выбирает рисунок для занятия. Числа позы двигают голову и лапы, поправка off переводит их к рисунку.</summary>
        void Choose()
        {
            string b; double x = 19, y = 2; bool all = false;
            switch (act)
            {
                case Act.Walk: b = "walk" + Turnover(stride / 45 * 13, 13); all = true; break;
                case Act.Climb: case Act.Mount: b = "climb" + Turnover(act == Act.Mount ? actT * 13 : stride / 45 * 13, 13); break;
                case Act.Spin: b = Ringed ? "climb" + Turnover((actT - Notice) * 34, 13) : actT < Notice ? "sit" : "frontbare"; if (b == "frontbare") { x = -1; y = -2; } break; // туловище без головы: см. Ring
                case Act.Run: b = "run" + Turnover(stride / 345 * 21, 21); all = true; break;
                case Act.Jump: case Act.Fall: b = "run" + (speed < -160 ? 3 : speed < 200 ? 9 : 4); all = true; break;
                case Act.Groom: b = "groom" + Turnover(actT / Cat.Wash * 30, 30); all = true; break;
                case Act.Knead: b = "claw" + Turnover(actT * 9, 11); all = true; break;
                case Act.Scratch: b = wall ? "situp" : "claw" + Turnover(actT * 11, 11); all = !wall; x = 2; y = 6; break;
                case Act.Crouch: case Act.Stalk: b = "bow"; x = -1; y = -10; break;
                case Act.Land: b = "bow"; x = 1; y = 4; break;
                case Act.Hiss: b = "bow"; x = 0; y = 0; break;
                case Act.Eat: b = "bow"; x = 1; y = -2; break;
                case Act.Stretch: all = actT / Math.Max(0.1, Math.Min(actLen, 2.7)) > 0.54; b = all ? "stand" : "bow"; x = all ? 3 : 0; y = all ? 4 : -6; all = false; break; // прогнулся, потом потянул заднюю лапу
                case Act.Loaf: b = "loaf"; x = 6.5; y = 5; break;
                case Act.Hang: b = "loaf"; x = 0; y = -2; break;
                case Act.Sleep: b = sleepOnBack ? "back" : "loaf"; x = sleepOnBack ? 8 : 8; y = sleepOnBack ? 3 : -3; break;
                case Act.Roll: b = "back"; x = 9; y = 4; break;
                case Act.Itch: b = "sititch"; x = 16; y = 0; break;
                case Act.Held: b = "air"; x = 0; y = 0; break;
                case Act.Bat: b = "sitbare"; x = 16; y = -3; break;
                case Act.Type: case Act.Stow: case Act.Beg: case Act.Dance: b = "frontbare"; x = -1; y = act == Act.Beg ? 16 : act == Act.Dance ? 14 : -2; break;
                case Act.Box: b = "front"; x = 1; y = -6; break;
                default: b = "sit"; break;
            }
            // Середина разворота — кот виден спереди
            if (Math.Abs(c) < 0.6 && act != Act.Scratch && b != "frontbare" && b != "front" && b != "loaf" && b != "air" && b != "back" && act != Act.Mount && act != Act.Climb && act != Act.Spin) { b = "front"; all = false; x = 1.7 - cur[HX]; y = -65 - cur[HY]; }
            if (Kind(b) != Kind(body))
            {
                string to = Kind(b), was = Kind(body); bool front = to.StartsWith("front") || was.StartsWith("front");
                bool quick = !started || body == null || Turning && front || to == "run" || was == "run" || to == "climb" || was == "climb" || to == "air" || was == "air" || act == Act.Land || act == Act.Box;
                // Спокойный переход: старый рисунок подаётся навстречу новому, потом новый доводит движение
                if (!quick && !leaving) { leaving = true; leaveT = 0; }
                nextKind = to; if (!quick && leaveT < 0.075) return;
                from = was; soft = !quick; leaving = false; swapT = 0;
            }
            else leaving = false;
            body = b; whole = all; offX = x; offY = y;
        }

        string nextKind = "";
        /// <summary>Насколько поднят зад: сидит — нет, стоит — да.</summary>
        static double Rump(string k) { return k == "walk" || k == "run" || k == "claw" || k == "bow" || k == "stand" || k == "climb" ? 1 : k == "loaf" || k == "back" ? 0.35 : 0; }
        static double Tall(string k) { return k == "bow" || k == "claw" ? 0.8 : k == "loaf" ? 0.66 : k == "back" ? 0.6 : 1; }

        /// <summary>Переход между рисунками: наклон вокруг передних лап и сжатие, чтобы очертания встретились.</summary>
        void Meet(string a, string b, double q, out double tilt, out double high)
        {
            tilt = (Rump(b) - Rump(a)) * 7 * q; high = 1 + (Math.Max(0.86, Math.Min(1.14, Math.Sqrt(Tall(b) / Tall(a)))) - 1) * q;
        }

        static string HeadName(string b) { string k = Kind(b); return k == "sit" || k == "sitbare" || k == "situp" || k == "sititch" || k == "climb" || k == "stand" || k == "walk" || k == "run" ? "A" : "B"; }

        static void Put(DrawingContext dc, Cel s, double ox, double oy) { dc.DrawImage(s.Img, new Rect((s.X - ox) * K, (s.Y - oy) * K, s.W * K, s.H * K)); }

        void PutBody(DrawingContext dc, Dictionary<string, Cel> art, string name)
        {
            string k = Kind(name); Point f = Feet[k]; bool pushed = false; double rock = act == Act.Roll ? 1 : 0;
            if (k == "air" || k == "back")
            {
                // На спине рисунок перевёрнут; за шкирку — висит, задние лапы внизу
                if (act == Act.Held) { dc.PushTransform(new TranslateTransform(-3, -30)); dc.PushTransform(new RotateTransform(-62)); }
                else { dc.PushTransform(new TranslateTransform(-14 + Sin(time * 3.2) * 0.8 * rock, -26.5)); dc.PushTransform(new ScaleTransform(1, -1)); }
                pushed = true;
            }
            else if (k == "run" && (act == Act.Jump || act == Act.Fall)) { dc.PushTransform(new TranslateTransform(0, 0)); dc.PushTransform(new RotateTransform(cur[BA] * 0.75, 0, -36)); pushed = true; }
            if ((k == "front" || k == "frontbare") && act == Act.Spin) Held3(dc, art, false);
            else if ((k == "front" || k == "frontbare") && act != Act.Box) PutTail(dc, art, 252, 262, -16, -10); // хвост выглядывает сбоку
            if (k == "loaf" && act == Act.Hang)
            {
                // Хвост свисает с окна
                Cel t = Bend.Do(art["tail2"], 26, Bend.Joint(172, 142, -1, -0.5, 50, 0, tail0 * 0.6), Bend.Joint(122, 112, -1, 0, 40, 0, tail1));
                dc.PushTransform(new TranslateTransform(-27, -9)); dc.PushTransform(new RotateTransform(-112)); Put(dc, t, 172, 142); dc.Pop(); dc.Pop();
            }
            double back = k == "situp" ? 17 : 0; // у стены сидит чуть дальше, чтобы достать лапами
            Put(dc, Bent(art[name], k), f.X + back / K, f.Y);
            if (k == "walk" || k == "climb") Put(dc, Bend.Do(art["walktail"], 26, Bend.Joint(176, 146, -0.4, -1, 44, 0, stepA), Bend.Joint(158, 98, -0.35, -1, 40, 0, stepB)), f.X, f.Y); // хвост качается в такт шагам
            if (k.StartsWith("sit")) PutTail(dc, art, f.X + back / K, f.Y, -20, -18);
            if (k == "loaf" && act != Act.Hang) PutTail(dc, art, 211, 268, -30, -14);
            if (pushed) { dc.Pop(); dc.Pop(); }
        }

        /// <summary>Рисунок с движущимся хвостом и лапами.</summary>
        Cel Bent(Cel s, string k)
        {
            if (k == "bow") return Bend.Do(s, 26, Bend.Joint(178, 136, -0.15, -1, 55, 46, tail0), Bend.Joint(160, 92, 0.1, -1, 45, 46, tail1));
            if (k == "stand") return Bend.Do(s, 26, Bend.Joint(172, 144, -0.3, -1, 50, 46, tail0), Bend.Joint(158, 96, -0.3, -1, 40, 46, tail1), Bend.Joint(196, 196, -0.25, 1, 34, 34, legBack));
            if (k == "air" || k == "back") return Bend.Do(s, 26, Bend.Joint(172, 142, -1, -0.5, 50, 0, tail0), Bend.Joint(122, 112, -1, 0, 40, 0, tail1), Bend.Joint(205, 188, -0.3, 1, 30, 38, kickA), Bend.Joint(258, 196, 0.1, 1, 30, 26, kickB));
            return s;
        }

        /// <summary>Хвост, обёрнутый вокруг лап: кончик живёт отдельно и ложится поверх.</summary>
        void PutTail(DrawingContext dc, Dictionary<string, Cel> art, double ox, double oy, double px, double py)
        {
            Put(dc, Bend.Do(art["tail"], 12, Bend.Joint(184, 214, -1, 0.35, 50, 0, tail0 * 0.25)), ox, oy);
            Put(dc, Bend.Do(art["tip"], 16, Bend.Joint(184, 214, -1, 0.35, 50, 0, tail0 * 0.25), Bend.Joint(148, 254, 1, -0.1, 42, 0, -Math.Max(0, tipUp))), ox, oy);
        }

        /// <summary>Лапа от плеча a до кисти p.</summary>
        void PutArm(DrawingContext dc, Dictionary<string, Cel> art, Point a, Point p, bool mirror)
        {
            double dx = p.X - a.X, dy = p.Y - a.Y, len = Math.Sqrt(dx * dx + dy * dy), turn = Math.Atan2(dy, dx) * 180 / Math.PI - 90;
            dc.PushTransform(new TranslateTransform(a.X, a.Y)); dc.PushTransform(new RotateTransform(turn));
            dc.PushTransform(new ScaleTransform(mirror ? -1 : 1, Math.Max(0.6, Math.Min(1.7, len / 25)))); dc.PushTransform(new RotateTransform(13));
            Put(dc, art["arm"], 267, 191);
            dc.Pop(); dc.Pop(); dc.Pop(); dc.Pop();
        }

        /// <summary>Веки, шапка и ошейник. Начало координат — между глаз.</summary>
        void Dress(DrawingContext dc, Dictionary<string, Cel> art, string h, double grow, bool lids)
        {
            Cel head = art["head" + h]; double[] e = head.Eyes; double mx = (e[0] + e[2]) / 2, my = (e[1] + e[3]) / 2, slope = Math.Atan2(e[3] - e[1], e[2] - e[0]) * 180 / Math.PI;
            double open = cur[EYE] > 0 ? cur[EYE] * lid : 0;
            if (Squint) open = Math.Min(open, 0.6);
            dc.PushTransform(new ScaleTransform(grow, grow));
            if (lids && open < 0.75) Put(dc, Bend.Face(art[(open < 0.32 ? "closed" : "half") + h], h == "B", facing), mx, my);
            dc.PushTransform(new RotateTransform(slope));
            if (Hat) { dc.PushTransform(new TranslateTransform(Mix(-5, middle[h == "B" ? 1 : 0], facing), 0.4)); DrawHat(dc, Skin); dc.Pop(); }
            if (whole && Collar != null) { dc.PushClip(Neck); Band(dc); dc.Pop(); } // голова уже в рисунке: ошейник начинается под подбородком
            dc.Pop(); dc.Pop();
        }

        // Левый край поднятой лапы в кадрах умывания, в точках рисунка: ошейник проходит за ней
        static readonly string[] PawEdge = { "", "", "", "325,149,320,160,321,170,318,185,312,195", "320,139,311,146,312,153,316,160,315,170,312,188", "318,136,305,138,299,146,304,156,312,160,311,190", "318,139,303,141,297,150,302,158,311,162,311,190", "320,142,303,145,297,154,302,161,313,165,311,190", "322,146,304,149,298,157,303,166,315,169,311,192", "322,149,305,152,299,160,304,169,315,172,311,192", "322,149,305,152,299,160,304,169,315,172,311,192", "325,142,306,145,300,154,305,161,316,165,313,190", "325,137,306,139,300,148,305,156,317,160,315,190", "320,122,306,125,304,137,320,143,321,155,319,172,313,192", "325,110,312,118,313,130,323,138,324,150,321,165,315,188", "318,105,315,118,322,132,325,150,322,165,315,188", "330,110,334,140,327,160,320,158,312,187", "338,110,339,138,327,163,319,157,312,187", "342,110,342,132,328,164,320,155,312,189", "335,105,335,132,329,160,321,153,312,189", "328,100,330,128,326,153,318,182", "312,100,320,124,324,153,316,182", "312,102,320,124,324,153,317,182", "316,112,327,132,324,157,316,187", "324,112,332,136,330,163,321,159,312,188", "330,112,335,136,328,163,321,157,312,190", "342,122,344,144,332,165,320,164,311,192", "342,140,343,150,324,173,312,192", "", "" };
        /// <summary>Точка рисунка на поднятой лапе?</summary>
        internal static bool Lifted(int n, double x, double y)
        {
            if (PawEdge[n] == "") return x > 318 && y > 168;
            string[] v = PawEdge[n].Split(','); int last = v.Length / 2 - 1;
            for (int i = 0; i < last; i++) { double x0 = int.Parse(v[i * 2]), y0 = int.Parse(v[i * 2 + 1]), x1 = int.Parse(v[i * 2 + 2]), y1 = int.Parse(v[i * 2 + 3]); if (y >= y0 && y < y1) return x > x0 + (x1 - x0) * (y - y0) / (y1 - y0) - 1; }
            return false;
        }
        static readonly Geometry[] pawAreas = new Geometry[30];
        /// <summary>Повторяет лапу поверх ошейника.</summary>
        void PawAbove(DrawingContext dc, Cel f, Point at)
        {
            int n = int.Parse(body.Substring(5)); if (PawEdge[n] == "") return;
            if (pawAreas[n] == null)
            {
                string[] v = PawEdge[n].Split(','); var p = new List<Point>(); for (int i = 0; i < v.Length; i += 2) p.Add(P((int.Parse(v[i]) - at.X) * K, (int.Parse(v[i + 1]) - at.Y) * K));
                p.Add(P((375 - at.X) * K, p[p.Count - 1].Y)); p.Add(P((375 - at.X) * K, p[0].Y)); Geometry g = Poly(p.ToArray()); g.Freeze(); pawAreas[n] = g;
            }
            dc.PushClip(pawAreas[n]); Put(dc, f, at.X, at.Y); dc.Pop();
        }

        /// <summary>Ошейник под отдельно нарисованной головой: концы петли уходят за неё.</summary>
        void Strap(DrawingContext dc, string h, double slope)
        {
            if (Collar == null || act == Act.Sleep && !sleepOnBack) return;
            dc.PushTransform(new RotateTransform(slope)); dc.PushTransform(new TranslateTransform(facing * (middle[h == "B" ? 1 : 0] + 3.75), 0)); Band(dc); dc.Pop(); dc.Pop();
        }

        // Всё, что ниже подбородка и щеки
        static readonly Geometry Neck = UnderChin();
        static Geometry UnderChin()
        {
            double[] jaw = { -34, -8, -27, 5, -21, 12, -15, 15.6, -10, 17.4, -5, 18.2, 0, 17.8, 5, 16.2, 10, 13, 15, 8, 20, 0 }; var p = new List<Point>();
            for (int i = 0; i < jaw.Length; i += 2) p.Add(P(jaw[i], jaw[i + 1])); p.Add(P(60, 0)); p.Add(P(60, 80)); p.Add(P(-60, 80)); p.Add(P(-60, -8));
            Geometry g = Poly(p.ToArray()); g.Freeze(); return g;
        }

        /// <summary>Петля вокруг шеи: от загривка под щекой к горлу. Дальние концы закрыты головой.</summary>
        void Band(DrawingContext dc)
        {
            string k = Kind(body); double f = k.StartsWith("front") ? 1 : facing, r = k == "climb" ? 6 : k == "back" ? 10 : k == "loaf" ? 3 : act == Act.Held ? 8 : 0; // насколько горло дальше обычного
            Func<double, double, double, double, Point> at = (sx, sy, fx, fy) => P(Mix(sx, fx, f), Mix(sy, fy, f));
            var g = new StreamGeometry();
            using (StreamGeometryContext x = g.Open())
            {
                x.BeginFigure(at(-19.5, 5, -11.5, 11), false, false);
                x.PolyBezierTo(new[] { at(-21.5, 12.5, -12.6, 17), at(-17, 17.6, -9.5, 20.4), at(-9, 19.8, -2.8, 20.4), at(-3.5, 21.4, 3.9, 20.4), at(1.4 + r, 21.4, 7, 17), at(1.2 + r, 12, 5.9, 11) }, true, true);
            }
            g.Freeze();
            double x0 = Mix(-21, -13.5, f), x1 = Mix(2.5 + r, 7.5, f); Color c = Collar.Value, dark = Color.FromRgb((byte)(c.R * 0.64), (byte)(c.G * 0.64), (byte)(c.B * 0.64)), light = Color.FromRgb((byte)(c.R + (255 - c.R) * 0.24), (byte)(c.G + (255 - c.G) * 0.24), (byte)(c.B + (255 - c.B) * 0.24));
            var cloth = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, StartPoint = P(x0, 0), EndPoint = P(x1, 0) }; // к краям лента темнее: она уходит за шею
            cloth.GradientStops.Add(new GradientStop(dark, 0)); cloth.GradientStops.Add(new GradientStop(Collar.Value, 0.38)); cloth.GradientStops.Add(new GradientStop(light, Mix(0.72, 0.5, f))); cloth.GradientStops.Add(new GradientStop(Collar.Value, Mix(0.86, 0.66, f))); cloth.GradientStops.Add(new GradientStop(dark, 1)); cloth.Freeze();
            dc.DrawGeometry(null, Line(Skin.Line, 5.5), g); dc.DrawGeometry(null, new Pen(cloth, 3.7) { LineJoin = PenLineJoin.Round }, g);
            double bx = Mix(-1.8 + r * 0.8, -2.8, f) - tailX * 0.1 * (1 - f), by = Mix(24.4, 23.8, f); Color ink = Color.FromRgb(0x7A, 0x52, 0x10);
            dc.DrawEllipse(B(Color.FromRgb(0xFF, 0xD2, 0x4D)), Line(ink, 1), P(bx, by), 3.4, 3.4);
            dc.DrawLine(Line(ink, 0.9), P(bx - 2.8, by + 0.5), P(bx + 2.8, by + 0.5)); dc.DrawLine(Line(ink, 1.1), P(bx, by + 1.5), P(bx, by + 2.2)); dc.DrawEllipse(Brushes.White, null, P(bx - 1.2, by - 1.4), 0.8, 0.7);
        }

        double facing; static readonly double[] middle = { -6.9, -5.7 }; // насколько морда повёрнута к зрителю; середина головы от точки между глаз
        void PutHead(DrawingContext dc, Dictionary<string, Cel> art, string h, double flip, bool front)
        {
            Cel head = art["head" + h]; double[] e = head.Eyes; double mx = (e[0] + e[2]) / 2, my = (e[1] + e[3]) / 2, at = Attention();
            double x = cur[HX] + offX, y = cur[HY] + offY + headY * 2 * at, turn = cur[HA] + (h == "A" ? 5 : 0) + headY * 8 * at;
            // Взгляд назад: голова плавно проходит через вид прямо, там отражение не заметно
            double see = front || glance >= 0 ? 1 : -1; facing = front ? 0 : 1 - Math.Abs(glance);
            double off = middle[h == "B" ? 1 : 0], xl = x - 12, yl = y; Near(ref x, ref y, false);
            if (!front && glance < 1) { Near(ref xl, ref yl, true); double q = (1 - glance) / 2; x = Mix(x + off, xl - off, q) - see * off; y = Mix(y, yl, q) + facing * 1.4; }
            turn -= facing * (turn + Math.Atan2(e[3] - e[1], e[2] - e[0]) * 180 / Math.PI);
            // На стене голова поднята к морде вверх, а не лежит вместе с телом
            if (Kind(body) == "climb") { double up = Math.Min(1, -cur[ROT] / 90); x = Mix(31.7, 35, up); y = Mix(-59.2, -43, up) + Sin(stride * 0.28) * 0.7 * up; turn = 72 * up; }
            eyeAt = P((x + headX * flip * 1.6 * at) * flip, y);
            dc.PushTransform(new TranslateTransform(x + headX * flip * 1.6 * at, y)); dc.PushTransform(new ScaleTransform(see, 1)); dc.PushTransform(new RotateTransform(turn));
            Strap(dc, h, Math.Atan2(e[3] - e[1], e[2] - e[0]) * 180 / Math.PI);
            bool lv = h == "B"; double back = cur[EAR] * 30, calm = 1 - Math.Min(1, cur[EAR] * 1.4), l = -back - Twitch(0) * 1.8 * calm, r = back + Twitch(1) * 1.8 * calm;
            Put(dc, Bend.Face(Bend.Do(head, 12, lv ? Bend.Joint(267, 116, -0.3, -1, 15, 22, l) : Bend.Joint(256, 104, -0.5, -1, 15, 22, l), lv ? Bend.Joint(341, 114, 0.25, -1, 15, 18, r) : Bend.Joint(329, 90, 0.1, -1, 15, 18, r)), lv, facing), mx, my);
            if (cur[MOUTH] > 0.12) Mouth(dc, art, h, mx, my);
            Dress(dc, art, h, 1, true); facing = 0;
            dc.Pop(); dc.Pop(); dc.Pop();
        }

        /// <summary>Голова не отрывается от туловища: чем дольше стоит рисунок, тем ближе она к своему месту.</summary>
        void Near(ref double x, ref double y, bool aside)
        {
            Point n; string k = Kind(body); double loose = 5 * (1 - Ease(swapT / 0.3)), up = 3, down = 9, left = 10, right = 8;
            if (k == "situp") n = P(11, -64); else if (k == "sit" || k == "sitbare") { n = P(29.8, -62.8); right = 3; if (aside) left = 16; }
            else if (k == "sititch") { n = P(26, -57); up = down = left = right = 3; }
            else if (k == "bow") { n = P(27.9, -45.6 * (act == Act.Crouch || act == Act.Stalk ? 0.8 : 1)); up = 0.5; down = 20; left = 5; loose = 0; }
            else if (k == "stand") { n = P(32.5, -59.5); up = 4; down = 3; left = right = 3; loose = 0; }
            else if (k == "loaf") { n = act == Act.Sleep ? P(23, -25) : act == Act.Hang ? P(26, -25) : P(25.6, -31.5); }
            else if (k == "front" || k == "frontbare") { n = P(1.7, -64); up = act == Act.Box ? 0 : 2.5; down = act == Act.Box ? 60 : 10; }
            else if (k == "air") { n = P(3, -67); left = right = 3; down = 3; loose = 0; }
            else if (k == "back") { n = P(31, -24); up = 2; down = 1; left = right = 2; loose = 0; }
            else return;
            y = Math.Max(n.Y - up - loose * 0.2, Math.Min(n.Y + down + loose, y)); x = Math.Max(n.X - left - loose * 1.5, Math.Min(n.X + right + loose * 0.4, x));
        }

        /// <summary>Сила шипения: нарастает и отпускает вместе со звуком.</summary>
        double Rage() { return act == Act.Hiss ? Ease((actT - 0.06) / 0.14) * (1 - Ease((actT - 0.85) / 0.35)) : 0; }

        void Mouth(DrawingContext dc, Dictionary<string, Cel> art, string h, double mx, double my)
        {
            double mo = cur[MOUTH]; Put(dc, Bend.Face(art["smile" + h], h == "B", facing), mx, my);
            if (mo < 0.7) return;
            // Зевок: широко открытая пасть
            Point m = h == "A" ? P(4.2, 9.6 + mo * 1.6) : P(2.6, 9.4 + mo * 1.6); double w = 2.6 + mo * 1.5, t = mo * 3.6; m.X = Mix(m.X, middle[h == "B" ? 1 : 0], facing); var hole = new EllipseGeometry(m, w, t);
            dc.DrawGeometry(B(Color.FromRgb(0x9C, 0x3A, 0x3C)), Line(Skin.Line, 1), hole);
            dc.PushClip(hole); dc.DrawEllipse(B(Color.FromRgb(0xF0, 0x90, 0x8C)), null, P(m.X, m.Y + t * 0.75), w * 0.85, t * 0.7);
            if (mo > 1.1) foreach (int i in new[] { -1, 1 }) dc.DrawGeometry(Brushes.White, null, Poly(P(m.X + i * w * 0.62 - 0.7, m.Y - t * 0.95), P(m.X + i * w * 0.62 + 0.7, m.Y - t * 0.95), P(m.X + i * w * 0.55, m.Y - t * 0.45)));
            dc.Pop();
        }

        void Body(DrawingContext dc)
        {
            if (body == null) Choose(); // окно рисуется раньше первого шага
            double tilt = 0, high = 1; int way = Kind(body).StartsWith("front") ? (face > 0 ? 1 : -1) : c >= 0 ? 1 : -1;
            string k = Kind(body); eyeAt = P(0, 0); var now = new DrawingGroup(); using (DrawingContext x = now.Open()) Figure(x);
            if (leaving) Meet(k, nextKind, Ease(leaveT / 0.075), out tilt, out high);
            else if (soft && swapT < 0.26) { Meet(k, from, 1 - Ease(swapT / 0.26), out tilt, out high); high = 1; }
            var m = Matrix.Identity; m.Scale(1 + (1 - high) * 0.5, high); m.RotateAt(tilt * way, 24 * way, 0);
            Point eye = m.Transform(eyeAt);
            if (k != shownKind)
            {
                bool cut = shownKind == "" || swapT > 1 || Turning || act == Act.Box || wasAct == Act.Box || act == Act.Held || wasAct == Act.Held || (k == "climb" || shownKind == "climb") && act != Act.Spin && wasAct != Act.Spin || eye.Y > -12 || shownEye.Y > -12;
                swapEye = shownEye; swapAt = cut ? -9 : time; shownKind = k;
            }
            // Новый рисунок начинает с того места, где были глаза старого, и плавно доходит до своего. Лапы с пола не сходят
            double q = (time - swapAt) / 0.24;
            if (q >= 0 && q < 1 && eye.Y < -12)
            {
                double go = Ease(q); Point to = P(Mix(swapEye.X, eye.X, go), Mix(swapEye.Y, eye.Y, go)); double v = Math.Max(0.8, Math.Min(1.22, to.Y / eye.Y)), lean = Math.Max(-0.2, Math.Min(0.2, (to.X - eye.X) / eye.Y));
                m.Append(new Matrix(1 + (1 - v) * 0.2, 0, lean, v, 0, 0)); eye = m.Transform(eyeAt);
            }
            shownEye = eye; dc.PushTransform(new MatrixTransform(m));
            if (act == Act.Hiss)
            {
                // Подскочил от неожиданности, потом подался вперёд и дрожит от злости
                double hop = 11 * Sin(Math.PI * Math.Min(1, actT / 0.24)), rage = Rage();
                dc.PushTransform(new TranslateTransform(way * (7 * rage + Sin(time * 75) * 0.55 * rage), -hop)); dc.PushTransform(new ScaleTransform(1 + 0.03 * rage, 1 + 0.07 * rage));
                dc.DrawDrawing(now); dc.Pop(); dc.Pop();
            }
            else dc.DrawDrawing(now);
            dc.Pop();
        }

        string shownKind = ""; Point eyeAt, shownEye, swapEye; double swapAt = -9; // где на экране глаза и где они были при смене рисунка

        void Figure(DrawingContext dc)
        {
            Dictionary<string, Cel> art = Doll ? Art.Doll(Skin) : Art.For(Skin);
            if (act == Act.Spin && Kind(body) == "climb") { Ring(dc, art); return; }
            bool front = Kind(body).StartsWith("front"), keys = act == Act.Type || act == Act.Stow; int dir = front ? (face > 0 ? 1 : -1) : c >= 0 ? 1 : -1;
            // Вид сбоку при развороте сжимается к середине, дальше его сменяет вид спереди
            double thin = front || body == "loaf" || body == "air" ? 1 : act == Act.Climb || act == Act.Mount ? 1 : Mix(0.8, 1, Ease((Math.Abs(c) - 0.6) / 0.4));
            if (act == Act.Scratch) DrawMarks(dc);
            if (keys && !boardFront) DrawBoard(dc);
            if (keys && armBack) PutArm(dc, art, P(10, -34), armR, false);
            dc.PushTransform(new ScaleTransform(dir * thin, 1));

            string kindOf = Kind(body); bool low = kindOf == "bow" && (act == Act.Crouch || act == Act.Stalk);
            // Туловище пружинит: поза чуть ниже обычной — присел, выше — вытянулся
            double rest = whole ? 0 : low ? -8 : Rest(kindOf), tall = whole || Low(act) || act == Act.Held || act == Act.Box || body == "front" ? 1 : Math.Max(0.76, Math.Min(1.12, 1 - (cur[BY] - rest) / 85));
            if (low) tall = 0.8;
            if (body == "loaf" || body == "back") tall = 1 + Sin(time * (act == Act.Sleep ? 1.5 : 2.4)) * (act == Act.Sleep ? 0.026 : 0.016);
            else if (!whole && kindOf.StartsWith("sit")) tall *= 1 + Sin(time * 2.4) * 0.011;
            double wig = act == Act.Stalk ? Sin(time * 19) * 1.6 : 0;
            dc.PushTransform(new ScaleTransform(1 + (1 - tall) * 0.35, tall)); dc.PushTransform(new TranslateTransform(wig, 0));
            PutBody(dc, art, body);
            dc.Pop(); dc.Pop();
            const double show = 1;

            string kind = Kind(body);
            if (act == Act.Hang && kind == "loaf") PutArm(dc, art, P(17, -7), P(17 + Sin(time * 1.5) * 3, 19), false);
            if (whole)
            {
                Cel f = art[body];
                if (f.Eyes != null)
                {
                    double[] e = f.Eyes; Point at = Feet[Kind(body)]; string h = Kind(body) == "claw" || Kind(body) == "groom" ? "B" : "A"; double[] he = art["head" + h].Eyes;
                    eyeAt = P(((e[0] + e[2]) / 2 - at.X) * K * dir, ((e[1] + e[3]) / 2 - at.Y) * K);
                    double dx = e[2] - e[0], dy = e[3] - e[1], hx = he[2] - he[0], hy = he[3] - he[1]; bool air = act == Act.Jump || act == Act.Fall;
                    if (air) dc.PushTransform(new RotateTransform(cur[BA] * 0.75, 0, -36));
                    dc.PushTransform(new TranslateTransform(((e[0] + e[2]) / 2 - at.X) * K, ((e[1] + e[3]) / 2 - at.Y) * K)); dc.PushTransform(new RotateTransform((Math.Atan2(dy, dx) - Math.Atan2(hy, hx)) * 180 / Math.PI));
                    dc.PushOpacity(show); Dress(dc, art, h, Math.Sqrt((dx * dx + dy * dy) / (hx * hx + hy * hy)), act != Act.Groom); dc.Pop();
                    dc.Pop(); dc.Pop();
                    if (Collar != null && Kind(body) == "groom") PawAbove(dc, f, at); if (air) dc.Pop();
                }
                dc.Pop(); return;
            }
            if (kind == "sitbare") PutArm(dc, art, P(21, -27), P(cur[N1X] + 14, cur[N1Y] - 6), false);
            if (kind == "situp") { PutArm(dc, art, P(7, -31), P(cur[N2X] + 1, cur[N2Y] + 4), false); }
            bool swing = front && (act == Act.Beg || act == Act.Dance);
            if (keys && !front) keys = false;
            if (!swing) { PutHead(dc, art, HeadName(body), dir, front); if (kind == "situp") PutArm(dc, art, P(2, -30), P(cur[N1X] + 1, cur[N1Y] + 6), false); if (kind == "sititch") Leg(dc, art); dc.Pop(); }
            if (act == Act.Spin && front) { dc.PushTransform(new ScaleTransform(dir, 1)); Held3(dc, art, true); dc.Pop(); }
            if (keys && boardFront) DrawBoard(dc);
            if (keys) { PutArm(dc, art, P(-10, -34), armL, true); if (!armBack) PutArm(dc, art, P(10, -34), armR, false); }
            if (swing)
            {
                PutHead(dc, art, HeadName(body), dir, front); dc.Pop();
                if (act == Act.Dance) { PutArm(dc, art, P(-11, -34), armL, true); PutArm(dc, art, P(11, -34), armR, false); }
                else for (int i = -1; i <= 1; i += 2) PutArm(dc, art, P(i * 10, -33), P(i * (4.5 + 4.5 * Math.Max(0, 1 - Math.Abs(cur[N1Y] + 42) / 13)) + (cur[N1X] - 14) * 0.12 * dir, Math.Max(-43, Math.Min(-8, cur[N1Y] + 18)) + i), i < 0);
            }
        }

        /// <summary>Задняя лапа чешет за ухом.</summary>
        void Leg(DrawingContext dc, Dictionary<string, Cel> art)
        {
            double up = Ease(swapT / 0.18), it = Sin(time * 34) * up, aim = Mix(20, -64, up) + it * 7;
            dc.PushTransform(new TranslateTransform(-9, -17)); dc.PushTransform(new RotateTransform(aim)); dc.PushTransform(new ScaleTransform(0.98 + it * 0.05, -1)); dc.PushTransform(new RotateTransform(-152.8));
            Put(dc, art["leg"], 198, 190);
            dc.Pop(); dc.Pop(); dc.Pop(); dc.Pop();
        }

        static double Rest(string k) { return k == "bow" ? -30 : k.StartsWith("front") ? -27 : k == "stand" ? -39 : -29; }
    }
}
