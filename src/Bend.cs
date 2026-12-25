using System;
using System.Collections.Generic;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Kotik
{
    /// <summary>Гнёт рисунок: хвост, уши и лапы поворачиваются в суставе, а линия остаётся сплошной.</summary>
    static class Bend
    {
        sealed class Kept { public Cel From; public long Key; public int Size; }
        static readonly Queue<Kept> kept = new Queue<Kept>(); static int total;
        const double Step = 0.8; // точность угла в градусах

        /// <summary>Сустав: точка, направление от него к кончику, длина плавного сгиба, полуширина (0 — без ограничения), угол.</summary>
        public static double[] Joint(double x, double y, double dx, double dy, double len, double half, double angle)
        {
            double n = Math.Sqrt(dx * dx + dy * dy); return new[] { x, y, dx / n, dy / n, len, half, Math.Round(Math.Max(-90, Math.Min(90, angle)) / Step) * Step };
        }

        /// <summary>Суставы идут от основания к кончику.</summary>
        public static Cel Do(Cel s, int pad, params double[][] js)
        {
            long key = 0; bool any = false;
            foreach (double[] j in js) { long q = (long)Math.Round(j[6] / Step); any |= q != 0; key = key * 256 + (q + 128); }
            if (!any) return s;
            Cel done;
            if (s.Bent == null) s.Bent = new Dictionary<long, Cel>();
            if (s.Bent.TryGetValue(key, out done)) return done;
            int w = (int)s.W, h = (int)s.H, W = w + 2 * pad, H = h + 2 * pad;
            if (s.Pix == null) { s.Pix = new byte[w * h * 4]; s.Img.CopyPixels(s.Pix, w * 4, 0); }
            byte[] src = s.Pix, dst = new byte[W * H * 4];
            // Сгиб плавный, поэтому точно считается по сетке, а между узлами достраивается
            const int G = 6; int gw = (W + G - 1) / G + 1, gh = (H + G - 1) / G + 1; var gx = new double[gw * gh]; var gy = new double[gw * gh]; var how = new int[gw * gh];
            for (int b = 0; b < gh; b++) for (int a = 0; a < gw; a++) { double nx = a * G - pad + s.X, ny = b * G - pad + s.Y, ox = nx, oy = ny; how[b * gw + a] = Back(js, ref nx, ref ny); gx[b * gw + a] = nx - ox; gy[b * gw + a] = ny - oy; }
            for (int b = 0; b < gh - 1; b++)
                for (int a = 0; a < gw - 1; a++)
                {
                    int n0 = b * gw + a, n1 = n0 + 1, n2 = n0 + gw, n3 = n2 + 1, any1 = how[n0] | how[n1] | how[n2] | how[n3]; bool exact = (any1 & 2) != 0; int yTo = Math.Min(H, b * G + G), xTo = Math.Min(W, a * G + G);
                    for (int y = b * G; y < yTo; y++)
                        for (int x = a * G; x < xTo; x++)
                        {
                            int o = (y * W + x) * 4; double fx = x - pad, fy = y - pad;
                            if (any1 == 0)
                            {
                                int ix = x - pad, iy = y - pad; if (ix < 0 || iy < 0 || ix >= w || iy >= h) continue;
                                int p = (iy * w + ix) * 4; dst[o] = src[p]; dst[o + 1] = src[p + 1]; dst[o + 2] = src[p + 2]; dst[o + 3] = src[p + 3]; continue;
                            }
                            if (exact) { double px = fx + s.X, py = fy + s.Y; if ((Back(js, ref px, ref py) & 2) != 0) continue; fx = px - s.X; fy = py - s.Y; }
                            else
                            {
                                double tx = (double)(x - a * G) / G, ty = (double)(y - b * G) / G, k0 = (1 - tx) * (1 - ty), k1 = tx * (1 - ty), k2 = (1 - tx) * ty, k3 = tx * ty;
                                fx += gx[n0] * k0 + gx[n1] * k1 + gx[n2] * k2 + gx[n3] * k3; fy += gy[n0] * k0 + gy[n1] * k1 + gy[n2] * k2 + gy[n3] * k3;
                            }
                            if (fx <= -1 || fy <= -1 || fx >= w || fy >= h) continue;
                            int x0 = (int)(fx + 1) - 1, y0 = (int)(fy + 1) - 1; double u = fx - x0, r = fy - y0, sa = 0, sb = 0, sg = 0, sr = 0;
                            for (int k = 0; k < 4; k++)
                            {
                                int ix = x0 + (k & 1), iy = y0 + (k >> 1); if (ix < 0 || iy < 0 || ix >= w || iy >= h) continue;
                                int p = (iy * w + ix) * 4; if (src[p + 3] == 0) continue;
                                double al = src[p + 3] * ((k & 1) == 1 ? u : 1 - u) * (k > 1 ? r : 1 - r);
                                sa += al; sb += src[p] * al; sg += src[p + 1] * al; sr += src[p + 2] * al;
                            }
                            if (sa < 1) continue;
                            dst[o] = (byte)(sb / sa); dst[o + 1] = (byte)(sg / sa); dst[o + 2] = (byte)(sr / sa); dst[o + 3] = (byte)Math.Min(255, sa);
                        }
                }
            done = new Cel { X = s.X - pad, Y = s.Y - pad, W = W, H = H, Eyes = s.Eyes, Img = BitmapSource.Create(W, H, 96, 96, PixelFormats.Bgra32, null, dst, W * 4) }; done.Img.Freeze();
            s.Bent[key] = done; kept.Enqueue(new Kept { From = s, Key = key, Size = dst.Length }); total += dst.Length;
            while (total > 16000000) { Kept old = kept.Dequeue(); old.From.Bent.Remove(old.Key); total -= old.Size; }
            return done;
        }

        /// <summary>Поворот морды к зрителю: 0 — смотрит вбок, 1 — прямо. Глаза и нос едут к середине головы, уши встают ровно.</summary>
        public static Cel Face(Cel s, bool level, double turn)
        {
            int step = (int)Math.Round(turn * 24); if (step <= 0) return s;
            long key = long.MaxValue - step; Cel done;
            if (s.Bent == null) s.Bent = new Dictionary<long, Cel>();
            if (s.Bent.TryGetValue(key, out done)) return done;
            const int pad = 10; double v = step / 24.0, cx = level ? 301 : 291, ey = level ? 142 : 117, far = level ? 17 : 20, ears = level ? -2 : 8, R = 56;
            int w = (int)s.W, h = (int)s.H, W = w + 2 * pad, H = h + 2 * pad;
            if (s.Pix == null) { s.Pix = new byte[w * h * 4]; s.Img.CopyPixels(s.Pix, w * 4, 0); }
            byte[] src = s.Pix, dst = new byte[W * H * 4];
            for (int y = 0; y < h; y++)
            {
                double low = Math.Max(0, Math.Min(1, (y + s.Y - ey + 48) / 30)); low = low * low * (3 - 2 * low);
                for (int x = 0; x < W; x++)
                {
                    double at = x - pad + s.X, q = at, wide = 0;
                    for (int k = 0; k < 14; k++)
                    {
                        double u = Math.Abs(q - cx) / R; wide = u >= 1 ? 0 : 1 - u * u * Math.Sqrt(u);
                        double n = at + v * (far * wide * low - ears * (1 - low)); if (Math.Abs(n - q) < 0.03) { q = n; break; } q = (q + n) / 2;
                    }
                    double fx = q - s.X; int x0 = (int)Math.Floor(fx); double f = fx - x0, sa = 0, sb = 0, sg = 0, sr = 0;
                    for (int k = 0; k < 2; k++)
                    {
                        int ix = x0 + k; if (ix < 0 || ix >= w) continue; int p = (y * w + ix) * 4; double al = src[p + 3] * (k == 1 ? f : 1 - f);
                        sa += al; sb += src[p] * al; sg += src[p + 1] * al; sr += src[p + 2] * al;
                    }
                    if (sa < 1) continue;
                    int o = ((y + pad) * W + x) * 4; dst[o] = (byte)(sb / sa); dst[o + 1] = (byte)(sg / sa); dst[o + 2] = (byte)(sr / sa);
                    // Усы за краем щеки видны только сбоку
                    dst[o + 3] = (byte)Math.Min(255, sa * (low > 0.9 && q > cx + R - 1 ? 1 - v : 1));
                }
            }
            done = new Cel { X = s.X - pad, Y = s.Y - pad, W = W, H = H, Eyes = s.Eyes, Img = BitmapSource.Create(W, H, 96, 96, PixelFormats.Bgra32, null, dst, W * 4) }; done.Img.Freeze();
            s.Bent[key] = done; kept.Enqueue(new Kept { From = s, Key = key, Size = dst.Length }); total += dst.Length; return done;
        }

        /// <summary>Откуда на рисунке берётся точка: 0 — не сдвинулась, 1 — сдвинулась, 2 — лапа отсюда ушла.</summary>
        static int Back(double[][] js, ref double px, ref double py)
        {
            int moved = 0;
            foreach (double[] j in js)
            {
                if (j[6] == 0 || Weight(j, px, py) == 0 && Far(j, px, py)) continue;
                double qx = px, qy = py;
                // Ищем точку, которая после поворота попала сюда: сгиб зависит от неё самой
                for (int k = 0; k < 9; k++)
                {
                    double nx, ny; Turn(j, px, py, -Weight(j, qx, qy), out nx, out ny);
                    if (Math.Abs(nx - qx) + Math.Abs(ny - qy) < 0.05) { qx = nx; qy = ny; break; }
                    qx = (qx + nx) / 2; qy = (qy + ny) / 2;
                }
                double bx, by; Turn(j, qx, qy, Weight(j, qx, qy), out bx, out by);
                if (Math.Abs(bx - px) + Math.Abs(by - py) > 1.5) return 2;
                if (qx != px || qy != py) { px = qx; py = qy; moved = 1; }
            }
            return moved;
        }

        static void Turn(double[] j, double x, double y, double part, out double rx, out double ry)
        {
            double a = j[6] * part * Math.PI / 180, c = Math.Cos(a), t = Math.Sin(a), ox = x - j[0], oy = y - j[1]; rx = j[0] + ox * c - oy * t; ry = j[1] + ox * t + oy * c;
        }

        static double Weight(double[] j, double x, double y)
        {
            double ox = x - j[0], oy = y - j[1], along = ox * j[2] + oy * j[3]; if (along <= 0) return 0;
            double v = Math.Min(1, along / j[4]); v = v * v * (3 - 2 * v);
            if (j[5] > 0) { double off = Math.Abs(ox * j[3] - oy * j[2]) - j[5]; if (off > 0) v *= Math.Max(0, 1 - off / 10); }
            return v;
        }
        /// <summary>Сюда ничего повёрнутого попасть не может: по другую сторону сустава.</summary>
        static bool Far(double[] j, double x, double y)
        {
            double a = j[6] * Math.PI / 180, ox = x - j[0], oy = y - j[1], c = Math.Cos(-a), t = Math.Sin(-a);
            return Weight(j, j[0] + ox * c - oy * t, j[1] + ox * t + oy * c) == 0;
        }
    }
}
