using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Kotik
{
    /// <summary>Ловля хвоста: тело изгибается по кругу, нос тянется к кончику хвоста, а потом кружится голова.</summary>
    public sealed partial class CatView
    {
        // Середина нарисованного хвоста от основания к кончику, в точках рисунка tail2
        static readonly double[] Spine = { 101, 52, 88, 45, 77, 38.5, 67, 30.7, 57, 24, 46, 20.5, 36, 20, 27, 22.5, 18, 28, 11, 32, 3, 38 };
        const int Long = 120, Thick = 46;
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Cel, Pelt> pelts = new System.Runtime.CompilerServices.ConditionalWeakTable<Cel, Pelt>();

        /// <summary>Шкурка, снятая с рисунка: цвет вдоль и поперёк, середина и половина толщины в каждом столбце.</summary>
        sealed class Pelt { public const int Rows = 48; public int N, R = Rows; public byte[] C; public double[] Mid, Half; }

        static Pelt Skinned(byte[] pix, int w, int h, int from, int to, Func<int, double> roof, Func<int, double> floor, double inset, int even)
        {
            int n = to - from; var p = new Pelt { N = n, C = new byte[n * Pelt.Rows * 3], Mid = new double[n], Half = new double[n] }; var top = new double[n]; var low = new double[n];
            for (int x = 0; x < n; x++)
            {
                top[x] = -1; int a = (int)Math.Max(0, roof(x + from)), b = (int)Math.Min(h - 1, floor(x + from));
                for (int y = a; y <= b; y++) if (pix[(y * w + x + from) * 4 + 3] > 128) { if (top[x] < 0) top[x] = y; low[x] = y; }
            }
            for (int x = 1; x < n; x++) if (top[x] < 0) { top[x] = top[x - 1]; low[x] = low[x - 1]; }
            for (int x = n - 2; x >= 0; x--) if (top[x] < 0) { top[x] = top[x + 1]; low[x] = low[x + 1]; }
            for (int x = 0; x < n; x++)
            {
                double t = 0, l = 0; int c1 = 0, c2 = 0;
                for (int k = -even; k <= even; k++) { int q = x + k; if (q < 0 || q >= n) continue; l += low[q]; c2++; if (Math.Abs(k) < 3) { t += top[q]; c1++; } }
                t /= c1; l /= c2; p.Mid[x] = (t + l) / 2; p.Half[x] = Math.Max(2, (l - t) / 2);
            }
            for (int x = 0; x < n; x++)
            {
                int from2 = (int)(n * 0.07 + x * 0.84); // по краям рисунка обводка, цвет берётся чуть глубже
                for (int y = 0; y < Pelt.Rows; y++)
                {
                    double at = top[from2] + inset + (low[from2] - top[from2] - 2 * inset) * y / (Pelt.Rows - 1); int py = (int)Math.Round(at), mid = (int)((top[from2] + low[from2]) / 2), i = (py * w + from2 + from) * 4;
                    for (int k = 0; k < 30 && (py < 0 || py >= h || pix[i + 3] < 230) && py != mid; k++) { py += Math.Sign(mid - py); i = (py * w + from2 + from) * 4; }
                    int o = (y * n + x) * 3; p.C[o] = pix[i]; p.C[o + 1] = pix[i + 1]; p.C[o + 2] = pix[i + 2];
                }
            }
            return p;
        }

        static Pelt Hide(Cel s, bool tail)
        {
            Pelt p; if (pelts.TryGetValue(s, out p)) return p;
            if (tail) p = Skinned(Straight(s), Long, Thick, 3, Long - 1, x => 0, x => Thick, 4, 2);
            else
            {
                // Туловище без лап и головы: сверху срезано по шее, снизу — по животу
                int w = (int)s.W, h = (int)s.H; var pix = new byte[w * h * 4]; s.Img.CopyPixels(pix, w * 4, 0);
                p = Skinned(pix, w, h, (int)(160 - s.X), (int)(314 - s.X), x => Math.Min(164, 136 + (x + s.X - 240) * 0.55) - s.Y, x => Math.Min(207, 207 - (x + s.X - 285) * 0.75) - s.Y, 5, 9);
                for (int i = 0; i < p.N; i++) p.Mid[i] += s.Y;
            }
            pelts.Add(s, p); return p;
        }

        static Point On(double[] xy, double u)
        {
            int n = xy.Length / 2 - 1; double f = Math.Max(0, Math.Min(n - 1e-6, u * n)); int i = (int)f; f -= i;
            Func<int, int, double> g = delegate(int k, int o) { return xy[Math.Max(0, Math.Min(n, k)) * 2 + o]; };
            double[] r = new double[2];
            for (int o = 0; o < 2; o++) { double a = g(i - 1, o), b = g(i, o), c2 = g(i + 1, o), d = g(i + 2, o); r[o] = b + f * ((c2 - a) + f * ((2 * a - 5 * b + 4 * c2 - d) + f * (3 * (b - c2) + d - a))) / 2; }
            return P(r[0], r[1]);
        }

        /// <summary>Выпрямляет нарисованный хвост в полоску.</summary>
        static byte[] Straight(Cel s)
        {
            int w = (int)s.W, h = (int)s.H; var src = new byte[w * h * 4]; s.Img.CopyPixels(src, w * 4, 0); var dst = new byte[Long * Thick * 4];
            for (int x = 0; x < Long; x++)
            {
                double u = (x + 0.5) / Long; Point m = On(Spine, u), a = On(Spine, u - 0.03), b = On(Spine, u + 0.03); double dx = b.X - a.X, dy = b.Y - a.Y, l = Math.Sqrt(dx * dx + dy * dy); dx /= l; dy /= l;
                for (int y = 0; y < Thick; y++)
                {
                    double t = y - Thick / 2 + 0.5, fx = m.X - dy * t - 0.5, fy = m.Y + dx * t - 0.5; int x0 = (int)Math.Floor(fx), y0 = (int)Math.Floor(fy); double p = fx - x0, q = fy - y0, sa = 0, sb = 0, sg = 0, sr = 0;
                    for (int k = 0; k < 4; k++)
                    {
                        int ix = x0 + (k & 1), iy = y0 + (k >> 1); if (ix < 0 || iy < 0 || ix >= w || iy >= h) continue;
                        int i = (iy * w + ix) * 4; double al = src[i + 3] * ((k & 1) == 1 ? p : 1 - p) * (k > 1 ? q : 1 - q); sa += al; sb += src[i] * al; sg += src[i + 1] * al; sr += src[i + 2] * al;
                    }
                    if (sa < 1) continue;
                    int o = (y * Long + x) * 4; dst[o] = (byte)(sb / sa); dst[o + 1] = (byte)(sg / sa); dst[o + 2] = (byte)(sr / sa); dst[o + 3] = (byte)Math.Min(255, sa);
                }
            }
            return dst;
        }

        // Хвост дразнит, кот его замечает, прицеливается, гонится по кругу и наконец ловит
        const double Spot = 0.5, Notice = 1.45, Caught = Cat.TailCaught, Laps = 3.755; // последний круг неполный: кот останавливается мордой к нам
        const double Radius = 25, Lift = 15; // круг, по которому он бежит, и насколько дальний край выше ближнего
        double curl, turnAt, rush, lunge, slip; // насколько свёрнут в кольцо, угол на круге, сила погони, бросок к хвосту, хвост увернулся
        bool Ringed { get { return actT >= Notice && actT < Caught; } }

        static double Hump(double v, double at, double half) { double d = Math.Abs(v - at) / half; return d >= 1 ? 0 : Ease(1 - d); }

        void Chase()
        {
            curl = Ease((actT - Notice) / 0.4);
            // Разгоняется, несётся и резко тормозит. Трижды бросается на хвост, а тот каждый раз ускользает; четвёртый бросок удачный
            const double a = 0.2, b = 0.1; double u = Clamp01((actT - Notice - 0.1) / (Caught - Notice - 0.1));
            turnAt = Laps * 2 * Math.PI * (u < a ? u * u / 2 / a : u > 1 - b ? 1 - a / 2 - b / 2 - (1 - u) * (1 - u) / 2 / b : u - a / 2) / (1 - a / 2 - b / 2);
            rush = Ease(u / 0.2) * (1 - Ease((u - 0.92) / 0.08));
            lunge = Hump(u, 0.32, 0.09) + Hump(u, 0.53, 0.09) + Hump(u, 0.74, 0.09) + Ease((u - 0.88) / 0.1); slip = Hump(u, 0.37, 0.09) + Hump(u, 0.58, 0.09) + Hump(u, 0.79, 0.09);
        }

        /// <summary>Хвост дразнится, пока кот сидит: два взмаха кончиком.</summary>
        double Tease() { return act != Act.Spin || actT >= Notice ? 0 : Hump(actT, 0.3, 0.24) + Hump(actT, 0.98, 0.26); }

        Skin readyFor;
        /// <summary>Поза, пока сидит: оглядывается на хвост и прицеливается, а поймав, держит его в лапах и покусывает.</summary>
        double[] ChasePose()
        {
            // Шкурки готовятся в фоне, пока кот ещё сидит, чтобы погоня началась без заминки
            if (actT < Notice && readyFor != Skin) { readyFor = Skin; Cel head = Art.For(Skin)["headA"]; System.Threading.ThreadPool.QueueUserWorkItem(delegate { Face(head); }); }
            Chase(); double[] p = SitPose(); p[PUP] = 1;
            if (actT < Notice)
            {
                double seen = Ease((actT - Spot) / 0.15), aim = Ease((actT - 1.0) / 0.15);
                p[HA] += 16 * seen; p[HX] -= 5 * seen; p[HY] += 5 * seen + 3 * aim; p[BY] += 9 * aim; p[ROT] = Sin(actT * 34) * 1.7 * aim;
            }
            else if (!Ringed)
            {
                // Поймал: сперва кружится голова, потом довольно жмурится и покусывает кончик
                double t = actT - Caught, over = Ease(t / 0.2) * (1 - Ease((t - 0.9) / 0.4)), glad = Ease((t - 0.95) / 0.2) * (1 - Ease((actT - actLen + 0.35) / 0.2)), reel = t * 7.5;
                p[HX] = Sin(reel) * 3 * over; p[HY] = -62 + 3 * glad + Math.Abs(Sin(t * 9)) * 2.2 * glad; p[HA] = Sin(reel) * 8 * over + Sin(t * 4.5) * 4 * glad; p[EYE] = 1 - 0.9 * glad; p[MOUTH] = 0.4 * (1 - glad);
            }
            p[EAR] = Ringed ? 0.3 * rush : 0;
            return p;
        }

        // Маленькая объёмная рисовалка: тело и хвост — изогнутые трубки в своей шкурке, ближнее закрывает дальнее
        const int RW = 420, RH = 286; const double MidX = 210, MidY = 264, Fine = K;
        readonly WriteableBitmap[] ring = new WriteableBitmap[2]; byte[] rgb, ringPix; float[] deep; bool[] topAt; bool topNow; int left, right, up0, down0; // где вообще что-то нарисовано

        struct Dot { public double X, Y, Z, U, V, Lit; }

        void Fill(Dot a, Dot b, Dot c2, Pelt p)
        {
            double area = (b.X - a.X) * (c2.Y - a.Y) - (c2.X - a.X) * (b.Y - a.Y); if (Math.Abs(area) < 1e-6) return;
            int x0 = Math.Max(0, (int)Math.Ceiling(Math.Min(a.X, Math.Min(b.X, c2.X)))), x1 = Math.Min(RW - 1, (int)Math.Floor(Math.Max(a.X, Math.Max(b.X, c2.X))));
            int y0 = Math.Max(0, (int)Math.Ceiling(Math.Min(a.Y, Math.Min(b.Y, c2.Y)))), y1 = Math.Min(RH - 1, (int)Math.Floor(Math.Max(a.Y, Math.Max(b.Y, c2.Y))));
            left = Math.Min(left, x0); right = Math.Max(right, x1); up0 = Math.Min(up0, y0); down0 = Math.Max(down0, y1);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    double q = ((x - a.X) * (c2.Y - a.Y) - (c2.X - a.X) * (y - a.Y)) / area, r = ((b.X - a.X) * (y - a.Y) - (x - a.X) * (b.Y - a.Y)) / area, o = 1 - q - r; if (q < -1e-6 || r < -1e-6 || o < -1e-6) continue;
                    float z = (float)(a.Z * o + b.Z * q + c2.Z * r); int i = y * RW + x; if (z <= deep[i]) continue; deep[i] = z; topAt[i] = topNow;
                    double u = Math.Max(0, Math.Min(p.N - 1.001, a.U * o + b.U * q + c2.U * r)), v = Math.Max(0, Math.Min(p.R - 1.001, a.V * o + b.V * q + c2.V * r)), lit = a.Lit * o + b.Lit * q + c2.Lit * r; int iu = (int)u, iv = (int)v; u -= iu; v -= iv;
                    int t = (iv * p.N + iu) * 3, d = p.N * 3; double w0 = (1 - u) * (1 - v), w1 = u * (1 - v), w2 = (1 - u) * v, w3 = u * v;
                    for (int k = 0; k < 3; k++) rgb[i * 3 + k] = (byte)((p.C[t + k] * w0 + p.C[t + 3 + k] * w1 + p.C[t + d + k] * w2 + p.C[t + d + 3 + k] * w3) * lit);
                }
        }

        /// <summary>Трубка вдоль линии: c — середины (x вправо, y вниз, z к зрителю), wide и high — половины толщины.</summary>
        void Tube(double[][] c, double[] wide, double[] high, Pelt p, double rad)
        {
            int n = c.Length, m = 18; Dot[] old = null;
            for (int i = 0; i < n; i++)
            {
                double[] a = c[Math.Max(0, i - 1)], b = c[Math.Min(n - 1, i + 1)], o = c[i]; double tx = b[0] - a[0], ty = b[1] - a[1], tz = b[2] - a[2], l = Math.Sqrt(tx * tx + ty * ty + tz * tz); tx /= l; ty /= l; tz /= l;
                // Поперёк линии: вбок по полу и вверх
                double sx = tz, sz = -tx, sl = Math.Max(1e-6, Math.Sqrt(sx * sx + sz * sz)); sx /= sl; sz /= sl; double ux = -sz * ty, uy = sz * tx - sx * tz, uz = sx * ty; if (uy > 0) { ux = -ux; uy = -uy; uz = -uz; }
                var row = new Dot[m + 1];
                for (int k = 0; k <= m; k++)
                {
                    double f = 2 * Math.PI * k / m, e = Math.Cos(f) * wide[i], g = Math.Sin(f) * high[i], x = o[0] + sx * e + ux * g, y = o[1] + uy * g, z = o[2] + sz * e + uz * g;
                    double far = Math.Max(0, Math.Min(1, -z / 2 / rad)) * curl;
                    row[k] = new Dot { X = x / Fine + MidX, Y = (y + z * Lift * curl / 2 / rad) / Fine + MidY, Z = z, U = i * (p.N - 1.0) / (n - 1), V = (1 - Math.Sin(f)) / 2 * (Pelt.Rows - 1), Lit = 1 - 0.09 * far - 0.1 * Math.Max(0, -Math.Sin(f)) };
                }
                if (old != null) for (int k = 0; k < m; k++) { Fill(old[k], row[k], old[k + 1], p); Fill(row[k], row[k + 1], old[k + 1], p); }
                old = row;
            }
        }

        /// <summary>Обводит всё, что вылеплено, и раскладывает на два слоя: всё вместе и отдельно голова с хвостом.</summary>
        void Ink()
        {
            const double R = 3.1; Color ink = Skin.Line; Array.Clear(ringPix, 0, ringPix.Length); Array.Clear(front2, 0, front2.Length);
            for (int y = Math.Max(3, up0 - 3); y < Math.Min(RH - 3, down0 + 4); y++)
                for (int x = Math.Max(3, left - 3); x < Math.Min(RW - 3, right + 4); x++)
                {
                    int i = y * RW + x; float z = deep[i], top = z; bool tail = z > -1e8f && topAt[i]; double line = 0; bool full = z > -1e8f; float lim = z + 5.5f;
                    bool calm = full && deep[i - 3] <= lim && deep[i + 3] <= lim && deep[i - 3 * RW] <= lim && deep[i + 3 * RW] <= lim && deep[i - 2 * RW - 2] <= lim && deep[i - 2 * RW + 2] <= lim && deep[i + 2 * RW - 2] <= lim && deep[i + 2 * RW + 2] <= lim; // вокруг ровно, обводки нет
                    if (!calm) for (int dy = -3; dy <= 3; dy++)
                        for (int dx = -3; dx <= 3; dx++)
                        {
                            float q = deep[i + dy * RW + dx]; if (q <= lim) continue; double far = R - Math.Sqrt(dx * dx + dy * dy); if (far <= 0) continue;
                            if (far > 1) far = 1; if (far > line) line = far; if (q > top) { top = q; tail = topAt[i + dy * RW + dx]; }
                        }
                    if (!full && line <= 0) continue; double body = full ? 1 - line : 0, alpha = full ? 1 : line; int o = i * 4, s = i * 3;
                    ringPix[o] = (byte)(rgb[s] * body + ink.B * line); ringPix[o + 1] = (byte)(rgb[s + 1] * body + ink.G * line); ringPix[o + 2] = (byte)(rgb[s + 2] * body + ink.R * line); ringPix[o + 3] = (byte)(255 * alpha);
                    if (tail) for (int k = 0; k < 4; k++) front2[o + k] = ringPix[o + k]; // голова и хвост кладутся ещё раз поверх ближних лап
                }
            for (int k = 0; k < 2; k++)
            {
                if (ring[k] == null) ring[k] = new WriteableBitmap(RW, RH, 96, 96, PixelFormats.Pbgra32, null);
                ring[k].WritePixels(new Int32Rect(0, 0, RW, RH), k == 0 ? ringPix : front2, RW * 4, 0);
            }
        }
        byte[] front2;

        void Clean()
        {
            if (rgb == null) { rgb = new byte[RW * RH * 3]; deep = new float[RW * RH]; topAt = new bool[RW * RH]; ringPix = new byte[RW * RH * 4]; front2 = new byte[RW * RH * 4]; }
            for (int i = 0; i < deep.Length; i++) deep[i] = -1e9f; left = RW; up0 = RH; right = down0 = 0;
        }

        // Хвост у сидящего лицом к нам: от бедра вокруг лап; пойман — кончик в лапах у самого рта, отпущен — лежит на полу
        static readonly double[] TailHeld = { -17, -14, -27, -14, -34, -10, -33, -4, -23, -2, -12, -4, -4, -12, 0, -24, 2, -37, 3, -50 }, TailFree = { -17, -14, -27, -14, -34, -10, -34, -4, -27, -2, -19, -2, -11, -2, -4, -2, 3, -2, 10, -3 };
        static readonly Geometry TailFront = FrontOfTail();
        static Geometry FrontOfTail() { Geometry g = Poly(P(-60, -7), P(-17, -8), P(-13, -70), P(60, -70), P(60, 20), P(-60, 20)); g.Freeze(); return g; }

        /// <summary>Пойманный хвост. Сначала рисуется весь за котом, потом передняя часть ещё раз поверх.</summary>
        void Held3(DrawingContext dc, Dictionary<string, Cel> art, bool front)
        {
            var all = new Rect(-MidX * Fine, -MidY * Fine, RW * Fine, RH * Fine);
            if (!front)
            {
                Clean(); Pelt plume = Hide(art["tail2"], true); const int M = 60; var c = new double[M + 1][]; var wide = new double[M + 1]; var high = new double[M + 1]; double t = actT - Caught, hold = Ease(t / 0.22) * (1 - Ease((actT - actLen + 0.35) / 0.3));
                for (int i = 0; i <= M; i++)
                {
                    double u = i / (double)M; int k = (int)(u * (plume.N - 1)); Point a = On(TailFree, u), b = On(TailHeld, u); double end = u > 0.92 ? (u - 0.92) / 0.08 : 0, cap = Math.Sqrt(Math.Max(0, 1 - end * end)), wig = Sin(t * 10 - u * 3) * 3 * u * u;
                    c[i] = new[] { Mix(a.X, b.X, hold) + wig, Mix(a.Y, b.Y, hold), u * 20 }; wide[i] = high[i] = plume.Half[k] * K * 0.78 * cap;
                }
                topNow = false; Tube(c, wide, high, plume, 400); Ink(); dc.DrawImage(ring[0], all); return;
            }
            dc.PushClip(TailFront); dc.DrawImage(ring[0], all); dc.Pop();
            double grip = Ease((actT - Caught) / 0.2) * (1 - Ease((actT - actLen + 0.35) / 0.3)), nip = Sin((actT - Caught) * 9) * 1.2;
            PutArm(dc, art, P(-11, -34), P(Mix(-8, -5, grip), Mix(-7, -21 + nip, grip)), true); PutArm(dc, art, P(11, -34), P(Mix(8, 6.5, grip), Mix(-7, -25 + nip, grip)), false);
        }

        /// <summary>Восклицательный знак: кот заметил собственный хвост.</summary>
        void Aha(DrawingContext dc)
        {
            double t = actT - Spot - 0.08, big = Ease(t / 0.12) * (1 + 0.25 * Hump(t, 0.14, 0.1)) * (1 - Ease((t - 0.6) / 0.15)); if (big <= 0.02) return;
            dc.PushTransform(new TranslateTransform(4 * face, -100)); dc.PushTransform(new RotateTransform(-10 * face)); dc.PushTransform(new ScaleTransform(big, big));
            Geometry bar = Poly(P(-2.6, -15), P(2.6, -15), P(1.5, -4.5), P(-1.5, -4.5)); Brush fill = B(Color.FromRgb(0xFF, 0x8A, 0x3C));
            dc.DrawGeometry(null, Line(Colors.White, 4.5), bar); dc.DrawEllipse(null, Line(Colors.White, 4.5), P(0, 0), 1, 1); dc.DrawGeometry(fill, Line(Color.FromRgb(0xFF, 0x8A, 0x3C), 1.4), bar); dc.DrawEllipse(fill, null, P(0, 0), 2.1, 2.1);
            dc.Pop(); dc.Pop(); dc.Pop();
        }

        /// <summary>Кот, бегущий по кругу за своим хвостом: тело и хвост — одна объёмная фигура, лапы и голова — рисунки.</summary>
        void Ring(DrawingContext dc, Dictionary<string, Cel> art)
        {
            Clean();
            double rad = 1 / (1 / 400.0 + (1 / Radius - 1 / 400.0) * curl), lift = Lift * curl, gait = actT * 21, bob = -Math.Abs(Sin(gait / 2)) * 2.2 * rush;
            dc.PushTransform(new ScaleTransform(face, 1)); if (rush > 0.02) Whirl(dc);
            dc.PushTransform(new TranslateTransform(0, bob));
            Pelt hide = Hide(art["climb0"], false), plume = Hide(art["tail2"], true); const int N = 44, M = 52; double low = slip * curl, grab = lunge * curl;
            var c = new double[N + 1][]; var wide = new double[N + 1]; var high = new double[N + 1];
            for (int i = 0; i <= N; i++)
            {
                double u = i / (double)N; int k = (int)(u * (hide.N - 1)); double along = (160 + k - 232) * K, a = turnAt + along / rad, end = Math.Pow(Math.Abs(2 * u - 1), 5), cap = Math.Sqrt(Math.Max(0, 1 - end * end));
                c[i] = new[] { Sin(a) * rad, (hide.Mid[k] - 258) * K + Sin(gait + u * 2.5) * 1.1 * rush, Math.Cos(a) * rad - rad }; high[i] = hide.Half[k] * K * cap; wide[i] = (10.5 + 1.2 * Sin(u * Math.PI)) * cap;
            }
            topNow = false; Tube(c, wide, high, hide, rad);
            // Хвост продолжает круг за спиной: гибкий, с запаздыванием, кончик машет перед носом
            c = new double[M + 1][]; wide = new double[M + 1]; high = new double[M + 1];
            for (int i = 0; i <= M; i++)
            {
                double u = i / (double)M; int k = (int)(u * (plume.N - 1)); double back = 22 + (47 + 25 * curl - 13 * low) * u, a = turnAt - back / rad, sway = Sin(actT * 11 - u * 3.4), out2 = rad + (5 * u + sway * 3 * u) * curl + 9 * low * u * u;
                double end = u > 0.9 ? (u - 0.9) / 0.1 : 0, cap = Math.Sqrt(Math.Max(0, 1 - end * end)), up = -46 + 3.5 * Math.Pow(1 - u, 6) + (5 * curl - 30 * (1 - curl)) * u * u + Sin(actT * 13 - u * 4) * 3 * u - 20 * low * u * u * u; // уворачиваясь, кончик взлетает вверх
                c[i] = new[] { Sin(a) * out2, up, Math.Cos(a) * out2 - rad }; wide[i] = high[i] = plume.Half[k] * K * 0.92 * cap * (0.6 + 0.4 * Ease(u / 0.22));
            }
            topNow = true; Tube(c, wide, high, plume, rad);
            // Голова на переднем конце тела поворачивается вместе с ним, чуть внутрь круга, к хвосту. В начале и в конце она стоит как на обычном рисунке
            double ha = turnAt + (21 + 5 * curl + 6 * grab) / rad; headX3 = Sin(ha) * (rad + 2 * curl) + 1.9 * (1 - curl); headZ3 = Math.Cos(ha) * rad - rad; headY3 = -57 + 3 * rush - lift * (rad - Math.Cos(ha) * rad) / 2 / rad;
            const double Drawn = 13 * Math.PI / 180; headTurn = turnAt + Mix(Drawn - Math.PI / 2, 0.2, curl) + Math.PI / 2 - Drawn; headRoll = (-7.2 + 5 * rush) * Math.PI / 180 * Math.Cos(headTurn);
            Head3(art["headA"]); Ink();
            var all = new Rect(-MidX * Fine, -MidY * Fine, RW * Fine, RH * Fine);
            Legs(dc, art, rad, lift, gait, false); dc.DrawImage(ring[0], all); Legs(dc, art, rad, lift, gait, true); dc.DrawImage(ring[1], all); Whiskers(dc, 0);
            if (Hat)
            {
                double at = Sin(headTurn + Drawn), see = at >= 0 ? 1 : -1; facing = 1 - Math.Min(1, Math.Abs(at) * 1.6);
                dc.PushTransform(new TranslateTransform(headX3, headY3)); dc.PushTransform(new ScaleTransform(see, 1)); dc.PushTransform(new TranslateTransform(1 - facing, 0.4)); DrawHat(dc, Skin); dc.Pop(); dc.Pop(); dc.Pop();
            }
            eyeAt = P((headX3 + 5) * face, headY3 + bob); facing = 0; dc.Pop(); dc.Pop();
        }

        /// <summary>Четыре лапы стоят на том же круге, что и тело. Сначала дальние, потом ближние.</summary>
        void Legs(DrawingContext dc, Dictionary<string, Cel> art, double rad, double lift, double gait, bool near)
        {
            var order = new List<int> { 0, 1, 2, 3 }; Func<int, double> turn = i => turnAt + new[] { 14.0, 18, -24, -19 }[i] / rad, off = i => rad + (i % 2 == 0 ? 5 : -5);
            order.Sort((x, y) => (Math.Cos(turn(x)) * off(x)).CompareTo(Math.Cos(turn(y)) * off(y)));
            foreach (int i in order)
            {
                double a = turn(i), r = off(i); if (Math.Cos(a) * (r - rad) > 0.4 != near) continue; // лапы с видимого бока лежат поверх него, остальные под ним
                double run = gait + (i == 0 || i == 3 ? 0 : Math.PI) + i * 0.4, foot = a + Sin(run) * 8 / rad * rush, up = Math.Max(0, Math.Cos(run)) * 6 * rush, h1 = lift * (rad - Math.Cos(a) * r) / 2 / rad, h2 = lift * (rad - Math.Cos(foot) * r) / 2 / rad;
                if (i == 0) { foot = Mix(foot, a + 17 / rad, lunge); up = Mix(up, 23, lunge); } // лапой тянется к хвосту
                PutArm(dc, art, P(Sin(a) * r, (near ? -31 : -28) - h1), P(Sin(foot) * r, -4.5 - h2 - up), Math.Cos(a) < 0);
            }
        }

        // ---------- Объёмная голова ----------

        // Половина ширины головы по высоте, в точках рисунка от линии глаз; уши отдельно
        static readonly double[] Skull = { -45, 6, -42, 20, -38, 32, -32, 43, -24, 49, -12, 51.5, 0, 54, 7, 55, 14, 52.5, 20, 48, 26, 42, 32, 35, 37, 26, 41, 14, 43, 4 };
        const double Mids = -12; // середина головы от точки между глаз
        static double Wide(double y) { for (int i = 2; i < Skull.Length; i += 2) if (y <= Skull[i]) { double t = (y - Skull[i - 2]) / (Skull[i] - Skull[i - 2]); return Skull[i - 1] + (Skull[i + 1] - Skull[i - 1]) * Math.Max(0, t); } return 4; }

        sealed class Mask { public Pelt Skull; public Pelt[] Ears; }
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Cel, Mask> masks = new System.Runtime.CompilerServices.ConditionalWeakTable<Cel, Mask>();
        /// <summary>Снимает мордочку с рисунка на объёмную голову. Затылок покрывается мехом со лба, вместе с полосками и пятнами.</summary>
        static Mask Face(Cel s) { lock (masks) return Shape(s); }
        static Mask Shape(Cel s)
        {
            Mask m; if (masks.TryGetValue(s, out m)) return m;
            int w = (int)s.W, h = (int)s.H; var pix = new byte[w * h * 4]; s.Img.CopyPixels(pix, w * 4, 0); double[] e = s.Eyes; double mx = (e[0] + e[2]) / 2, my = (e[1] + e[3]) / 2, slope = Math.Atan2(e[3] - e[1], e[2] - e[0]), cs = Math.Cos(slope), sn = Math.Sin(slope);
            // Цвет точки рисунка; прозрачные места и обводка заменяются соседними ближе к середине
            Func<double, double, double, double, double[]> pick = delegate(double x, double y, double tx, double ty)
            {
                for (int k = 0; k < 40; k++)
                {
                    int x0 = (int)Math.Floor(x - s.X), y0 = (int)Math.Floor(y - s.Y); double p = x - s.X - x0, q = y - s.Y - y0; bool ok = x0 >= 0 && y0 >= 0 && x0 < w - 1 && y0 < h - 1; double[] c = new double[3];
                    for (int j = 0; j < 4 && ok; j++) { int i = ((y0 + (j >> 1)) * w + x0 + (j & 1)) * 4; if (pix[i + 3] < 230) ok = false; double z = ((j & 1) == 1 ? p : 1 - p) * (j > 1 ? q : 1 - q); for (int o = 0; o < 3; o++) c[o] += pix[i + o] * z; }
                    if (ok) return c; double dx = tx - x, dy = ty - y, l = Math.Max(1, Math.Sqrt(dx * dx + dy * dy)); x += dx / l * 1.5; y += dy / l * 1.5;
                }
                return new double[3];
            };
            Func<double, double, double[]> even = (x, y) => pick(mx + x * cs - y * sn, my + x * sn + y * cs, mx + Mids, my); // в выпрямленных координатах
            m = new Mask { Skull = new Pelt { N = 193, R = 100, C = new byte[193 * 100 * 3] }, Ears = new Pelt[2] };
            for (int y = 0; y < 100; y++)
                for (int x = 0; x < 193; x++)
                {
                    double a = 2 * Math.PI * x / 192, v = -45 + 88 * y / 99.0, sin = Math.Sin(a), front = Math.Cos(a), wide = Wide(v), f = Ease((front - 0.22) / 0.3), inset = v < -14 ? Mix(0.62, 0.93, Clamp01((v + 40) / 26)) : 0.93;
                    double[] face = f > 0 ? even(Mids + wide * (sin > 0 ? inset * 0.92 : inset) * sin, Math.Max(-39, Math.Min(39, v))) : null, fur = f < 1 ? even(Mids + 4 + 26 * sin, -37 + 14 * Clamp01((v + 45) / 88)) : null;
                    for (int k = 0; k < 3; k++) m.Skull.C[(y * 193 + x) * 3 + k] = (byte)((f > 0 ? face[k] * f : 0) + (f < 1 ? fur[k] * (1 - f) : 0));
                }
            // Приоткрытый рот
            for (int y = 0; y < 100; y++)
                for (int x = 0; x < 193; x++)
                {
                    double a = 2 * Math.PI * x / 192, v = -45 + 88 * y / 99.0; if (Math.Cos(a) < 0.3) continue; double u = Mids + Wide(v) * 0.93 * Math.Sin(a), dx = (u - 2.4) / 5.4, dy = (v - 24.5) / 5.6, d = Math.Sqrt(dx * dx + dy * dy); if (d > 1.25 || v < 20.5) continue;
                    Color c = d > 0.92 ? Color.FromRgb(0x4A, 0x26, 0x1C) : (u - 2.4) * (u - 2.4) / 16 + (v - 28.5) * (v - 28.5) / 9 < 1 ? Color.FromRgb(0xF0, 0x90, 0x8C) : Color.FromRgb(0x9C, 0x3A, 0x3C); double t = Math.Min(1, (1.25 - d) / 0.2); int o = (y * 193 + x) * 3;
                    m.Skull.C[o] = (byte)Mix(m.Skull.C[o], c.B, t); m.Skull.C[o + 1] = (byte)Mix(m.Skull.C[o + 1], c.G, t); m.Skull.C[o + 2] = (byte)Mix(m.Skull.C[o + 2], c.R, t);
                }
            double[][] tri = { new[] { 239.0, 113, 276, 84, 238, 71 }, new[] { 304.0, 76, 345, 98, 330, 52 } }, back = { new[] { 249.0, 75, 272, 90 }, new[] { 314.0, 68, 318, 84 } }; // наружный и внутренний край основания, кончик; мех с тыльной стороны
            for (int n = 0; n < 2; n++)
            {
                Pelt p = m.Ears[n] = new Pelt { N = 65, R = 40, C = new byte[65 * 40 * 3] }; double[] t = tri[n], fur = pick(back[n][0], back[n][1], back[n][0], back[n][1]), root = pick(back[n][2], back[n][3], back[n][2], back[n][3]); double midX = (t[0] + t[2] + t[4]) / 3, midY = (t[1] + t[3] + t[5]) / 3;
                for (int y = 0; y < 40; y++)
                    for (int x = 0; x < 65; x++)
                    {
                        double a = 2 * Math.PI * x / 64, up = 1 - y / 39.0, side = (Math.Sin(a) * 0.9 + 1) / 2, f = Ease((Math.Cos(a) - 0.05) / 0.25), qx = (t[0] + (t[2] - t[0]) * side) * (1 - up * 0.94) + t[4] * up * 0.94, qy = (t[1] + (t[3] - t[1]) * side) * (1 - up * 0.94) + t[5] * up * 0.94;
                        double[] c = f > 0 ? pick(qx, qy, midX, midY) : fur; for (int k = 0; k < 3; k++) p.C[(y * 65 + x) * 3 + k] = (byte)(c[k] * f + Mix(root[k], fur[k], Ease((up - 0.12) / 0.4)) * (1 - f));
                    }
            }
            masks.Add(s, m); return m;
        }
        static double Clamp01(double v) { return Math.Max(0, Math.Min(1, v)); }

        static Pelt Plain(Color main, Color edge, Color shine, int from, int to)
        {
            var p = new Pelt { N = 9, R = 16, C = new byte[9 * 16 * 3] };
            for (int y = 0; y < 16; y++) for (int x = 0; x < 9; x++) { Color c = y >= from && y <= to ? edge : y > 2 && y < 6 ? shine : main; int o = (y * 9 + x) * 3; p.C[o] = c.B; p.C[o + 1] = c.G; p.C[o + 2] = c.R; }
            return p;
        }

        // Куда повёрнута голова: точка (x вправо, y вниз, z к зрителю) от середины головы становится точкой фигуры
        double headX3, headY3, headZ3, headTurn, headRoll;
        double[] Turned(double x, double y, double z)
        {
            double c1 = Math.Cos(headTurn), s1 = Math.Sin(headTurn), c2 = Math.Cos(headRoll), s2 = Math.Sin(headRoll), px = x * c1 + z * s1, pz = -x * s1 + z * c1;
            return new[] { headX3 + px * c2 - y * s2, headY3 + px * s2 + y * c2, headZ3 + pz };
        }

        /// <summary>Стопка овалов сверху вниз: x, y, z середины, половина ширины и глубины. snout выпячивает мордочку, sag опускает ближний край.</summary>
        void Stack(double[][] rows, Pelt p, double nearer, double snout, double sag)
        {
            const int m = 28; Dot[] old = null; int n = rows.Length;
            for (int i = 0; i < n; i++)
            {
                var row = new Dot[m + 1]; double[] o = rows[i];
                for (int k = 0; k <= m; k++)
                {
                    double a = 2 * Math.PI * k / m; double off = a > Math.PI ? a - 2 * Math.PI : a, nose = 1 + snout * Math.Exp(-(off - 0.23) * (off - 0.23) / 0.22 - (o[1] - 8.5) * (o[1] - 8.5) / 26); double[] q = Turned(o[0] + Math.Sin(a) * o[3] * nose, o[1], o[2] + Math.Cos(a) * o[4] * nose); q[1] += (q[2] - headZ3) * sag;
                    row[k] = new Dot { X = q[0] / Fine + MidX, Y = q[1] / Fine + MidY, Z = q[2] + nearer, U = k * (p.N - 1.0) / m, V = i * (p.R - 1.0) / (n - 1), Lit = 1 };
                }
                if (old != null) for (int k = 0; k < m; k++) { Fill(old[k], row[k], old[k + 1], p); Fill(row[k], row[k + 1], old[k + 1], p); }
                old = row;
            }
        }

        static readonly Pelt BellSkin = Plain(Color.FromRgb(0xFF, 0xD2, 0x4D), Color.FromRgb(0x8A, 0x5E, 0x14), Color.FromRgb(0xFF, 0xE9, 0xA0), 8, 8);
        Pelt cloth; Color clothFor;

        /// <summary>Голова, уши, ошейник и бубенчик. Всё это одна фигура с телом, поэтому поворачивается и заслоняется само.</summary>
        void Head3(Cel head)
        {
            Mask m = Face(head); const int N = 34; var rows = new double[N + 1][];
            for (int i = 0; i <= N; i++) { double y = -45 + 88.0 * i / N, w = Wide(y) * K; rows[i] = new[] { 0, y * K, 0, w, w * 0.86 }; }
            Stack(rows, m.Skull, 0, 0.2, 0);
            for (int n = 0; n < 2; n++)
            {
                int side = n == 0 ? -1 : 1; const int H = 14; rows = new double[H + 1][]; double lay = cur[EAR] * 6;
                for (int i = 0; i <= H; i++) { double u = i / (double)H, w = (1.5 + 22 * Math.Pow(u, 0.75)) * K; rows[i] = new[] { side * (50 + lay - 20 * u) * K, (-62 + lay + 44 * u) * K, -6 * K * (1 - u), w, w * 0.6 }; }
                Stack(rows, m.Ears[n], 0, 0, 0);
            }
            if (Collar == null) return;
            if (cloth == null || clothFor != Collar.Value) { Color c = clothFor = Collar.Value; Color dark = Color.FromRgb((byte)(c.R * 0.72), (byte)(c.G * 0.72), (byte)(c.B * 0.72)), light = Color.FromRgb((byte)(c.R + (255 - c.R) * 0.2), (byte)(c.G + (255 - c.G) * 0.2), (byte)(c.B + (255 - c.B) * 0.2)); cloth = Plain(c, dark, light, 13, 15); }
            rows = new double[5][]; for (int i = 0; i < 5; i++) rows[i] = new[] { 0, 14.8 + i * 1.1, 0, 12.2, 11.5 }; Stack(rows, cloth, 8, 0, 0.2);
            rows = new double[9][]; double face3 = 13 * Math.PI / 180; for (int i = 0; i < 9; i++) { double b = Math.PI * i / 8; rows[i] = new[] { Sin(face3) * 13.5, 23.2 - Math.Cos(b) * 3.3, Math.Cos(face3) * 13.5, 0.1 + 3.3 * Sin(b), 0.1 + 3.3 * Sin(b) }; } Stack(rows, BellSkin, 9, 0, 0.1);
        }

        /// <summary>Усы: видны, пока щека повёрнута к нам или торчит сбоку.</summary>
        void Whiskers(DrawingContext dc, double shade)
        {
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < 3; i++)
                {
                    double a = 0.23 + side * 1.3; double[] p = Turned(Sin(a) * 21, 1 + i * 3.4, Math.Cos(a) * 19), q = Turned(Sin(a + side * 0.25) * 33, -1 + i * 5, Math.Cos(a + side * 0.25) * 27);
                    double see = Clamp01((p[2] - headZ3 + 3) / 6) * 0.6 * Clamp01((Math.Abs(q[0] - p[0]) - 3) / 5); // усы, глядящие прямо на нас, не рисуются
                    if (see <= 0) continue; dc.DrawLine(Line(Color.FromArgb((byte)(see * 255), Skin.Line.R, Skin.Line.G, Skin.Line.B), 0.75), P(p[0], p[1] + shade), P(q[0], q[1] + shade));
                }
        }

        /// <summary>Следы погони на полу: дуги тянутся за котом.</summary>
        void Whirl(DrawingContext dc)
        {
            for (int k = 0; k < 2; k++)
                for (int i = 0; i < 10; i++)
                {
                    double a = turnAt + k * Math.PI - 0.6 - i * 0.16, b = a - 0.18, w = 46 - k * 4; byte see = (byte)(150 * rush * (1 - i / 10.0));
                    dc.DrawLine(Line(Color.FromArgb(see, 0xB4, 0x9C, 0x8C), 2.2 * (1 - i / 13.0)), P(Sin(a) * w, -5 + Math.Cos(a) * 9), P(Sin(b) * w, -5 + Math.Cos(b) * 9));
                }
        }

        /// <summary>Звёздочки вокруг головы, когда она кружится.</summary>
        void Stars(DrawingContext dc)
        {
            double t = actT - Caught, show = Ease(t / 0.2) * (1 - Ease((t - 0.9) / 0.3)); if (show <= 0) return;
            dc.PushOpacity(show);
            for (int i = 0; i < 3; i++)
            {
                double a = t * 5 + i * 2 * Math.PI / 3, big = 0.8 + 0.2 * Sin(a), r = 5.6 * big; var pts = new Point[10];
                for (int k = 0; k < 10; k++) { double g = Math.PI * (k / 5.0 - 0.5) + Sin(a) * 0.3, l = k % 2 == 0 ? r : r * 0.48; pts[k] = P(Math.Cos(a) * 25 + Math.Cos(g) * l, -96 + Sin(a) * 6 + Sin(g) * l); }
                Geometry star = Poly(pts); dc.DrawGeometry(null, Line(Colors.White, 3.6), star); dc.DrawGeometry(B(Color.FromRgb(0xFF, 0xC9, 0x3C)), Line(Color.FromRgb(0xC9, 0x86, 0x1E), 1), star);
            }
            dc.Pop();
        }
    }
}
