using System;
using System.Collections.Generic;

namespace Kotik
{
    public struct Box
    {
        public int L, T, R, B;
        public int W { get { return R - L; } }
        public int H { get { return B - T; } }
        public Box(int l, int t, int r, int b) { L = l; T = t; R = r; B = b; }
        public bool Holds(Box o, int slack) { return o.L >= L - slack && o.T >= T - slack && o.R <= R + slack && o.B <= B + slack; }
        public Box With(Box o) { return new Box(Math.Min(L, o.L), Math.Min(T, o.T), Math.Max(R, o.R), Math.Max(B, o.B)); }
    }

    /// <summary>
    /// Ищет видео среди редких точек экрана. Страница между кадрами не меняется совсем, а видео меняется снова и снова:
    /// даже неподвижный фон дрожит от сжатия. Хранит только время последних изменений, сами кадры — нет.
    /// </summary>
    public sealed class Motion
    {
        public const int Block = 4; // точек в стороне клетки
        const double Window = 15, Fresh = 5.5;
        /// <summary>Насколько должна измениться точка. Мягкое свечение вокруг ролика на YouTube меняется слабее.</summary>
        public int Sense = 9;

        readonly int w, h;
        readonly double[] a, b, c; // времена трёх последних изменений точки
        int[] prev;
        Box found; double foundFrom = -1, foundAt, wideAt;

        /// <summary>Идёт видео, и вот где, в точках.</summary>
        public bool On; public Box Where;

        public Motion(int width, int height)
        {
            w = width; h = height;
            a = new double[w * h]; b = new double[w * h]; c = new double[w * h];
            Reset();
        }

        public void Reset()
        {
            for (int i = 0; i < a.Length; i++) a[i] = b[i] = c[i] = -1e9;
            prev = null; On = false; foundFrom = -1;
        }

        /// <summary>pixels — точки кадра RGB, own — где стоит сам кот: его движение не считается.</summary>
        public void Feed(int[] pixels, double now, IList<Box> own)
        {
            if (prev != null)
                for (int i = 0; i < pixels.Length; i++)
                {
                    int p = pixels[i], q = prev[i];
                    if (p == q || Math.Abs((p >> 16 & 255) - (q >> 16 & 255)) + Math.Abs((p >> 8 & 255) - (q >> 8 & 255)) + Math.Abs((p & 255) - (q & 255)) < Sense) continue;
                    c[i] = b[i]; b[i] = a[i]; a[i] = now;
                }
            else prev = new int[pixels.Length];
            Array.Copy(pixels, prev, pixels.Length);
            foreach (Box o in own)
                for (int y = Math.Max(0, o.T); y < Math.Min(h, o.B); y++)
                    for (int x = Math.Max(0, o.L); x < Math.Min(w, o.R); x++) a[y * w + x] = b[y * w + x] = c[y * w + x] = -1e9;
            Judge(now);
        }

        void Judge(double now)
        {
            Box r;
            if (Largest(now, out r))
            {
                if (foundFrom >= 0 && found.Holds(r, 6))
                {
                    // Шевелится только говорящий человек, но само видео больше: помним его полный размер.
                    if (r.W * r.H > found.W * found.H * 0.75) wideAt = now;
                    if (now - wideAt > 30) { found = r; wideAt = now; }
                }
                else if (foundFrom >= 0 && r.Holds(found, 6)) { found = r; wideAt = now; }
                else if (foundFrom >= 0 && Same(found, r)) { found = r; wideAt = now; } // то же видео, границы уточнились
                else { found = r; foundFrom = wideAt = now; }
                foundAt = now;
            }
            else if (now - foundAt > 2.5) foundFrom = -1;
            bool ready = foundFrom >= 0 && now - foundFrom >= 7; // прокрутка страницы столько не длится
            if (ready) { Where = found; On = true; }
            else if (now - foundAt > 2.5) On = false;
        }

        static bool Same(Box p, Box q)
        {
            double w = Math.Min(p.R, q.R) - Math.Max(p.L, q.L), h = Math.Min(p.B, q.B) - Math.Max(p.T, q.T);
            return w > 0 && h > 0 && w * h > 0.5 * Math.Min(p.W * p.H, q.W * q.H);
        }

        bool Largest(double now, out Box best)
        {
            int gw = w / Block, gh = h / Block, top = 0;
            var cell = new bool[gw * gh]; best = new Box();
            for (int y = 0; y < gh; y++)
                for (int x = 0; x < gw; x++)
                {
                    int n = 0;
                    for (int j = 0; j < Block; j++) for (int i = 0; i < Block; i++) { int k = (y * Block + j) * w + x * Block + i; if (now - c[k] < Window && now - a[k] < Fresh) n++; }
                    cell[y * gw + x] = n >= 4;
                }
            var done = new bool[cell.Length]; var line = new Queue<int>();
            for (int s = 0; s < cell.Length; s++)
            {
                if (!cell[s] || done[s]) continue;
                var part = new List<int>(); done[s] = true; line.Enqueue(s);
                while (line.Count > 0)
                {
                    int at = line.Dequeue(), x = at % gw, y = at / gw; part.Add(at);
                    for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++)
                    {
                        int nx = x + i, ny = y + j, k = ny * gw + nx;
                        if (nx < 0 || ny < 0 || nx >= gw || ny >= gh || !cell[k] || done[k]) continue;
                        done[k] = true; line.Enqueue(k);
                    }
                }
                if (part.Count <= top) continue;
                Box r;
                if (Trim(part, gw, gh, out r)) { top = part.Count; best = r; }
            }
            return top > 0;
        }

        /// <summary>Отрезает от пятна тонкие хвосты: рядом могла моргать реклама или прокручиваться текст.</summary>
        static bool Trim(List<int> part, int gw, int gh, out Box r)
        {
            var cols = new int[gw]; var rows = new int[gh]; int mc = 0, mr = 0;
            foreach (int k in part) { mc = Math.Max(mc, ++cols[k % gw]); mr = Math.Max(mr, ++rows[k / gw]); }
            int l = 0, t = 0, rr = gw, b = gh;
            while (l < gw && cols[l] < mc * 0.25) l++; while (rr > l && cols[rr - 1] < mc * 0.25) rr--;
            while (t < gh && rows[t] < mr * 0.25) t++; while (b > t && rows[b - 1] < mr * 0.25) b--;
            r = new Box(l * Block, t * Block, rr * Block, b * Block);
            int cw = rr - l, ch = b - t;
            return cw >= 9 && ch >= 5 && cw < ch * 4 && part.Count > cw * ch * 0.35; // не меньше примерно 290 на 160 пикселей
        }
    }
}
