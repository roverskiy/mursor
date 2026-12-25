using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace Kotik
{
    /// <summary>Настоящий мир: окна, экраны и курсор. Содержимое окон не читает, нажатия только считает.</summary>
    public sealed class WinWorld : WorldState
    {
        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
        delegate bool EnumProc(IntPtr h, IntPtr l);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc p, IntPtr l);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int k);
        [StructLayout(LayoutKind.Sequential)] struct INPUT { public int Size; public uint Time; }
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref INPUT i);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out RECT r, int n);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int n);

        readonly double scale;
        readonly uint me = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
        readonly EnumProc proc;
        POINT last; double scan;
        readonly TypeSense typing = new TypeSense();
        readonly bool[] down = new bool[256];
        /// <summary>Сколько раз нажимали клавиши с буквами, цифрами и знаками. Какие именно — нигде не сохраняется.</summary>
        public int Hits;
        /// <summary>На переднем плане игра или видео на весь экран.</summary>
        public bool FullScreen;

        sealed class Win { public IntPtr H; public RECT R; public bool Max; }
        readonly List<Win> wins = new List<Win>();

        public WinWorld(double dpiScale) { scale = dpiScale; proc = Each; }

        public void Update(double dt)
        {
            Mouse(dt);
            scan -= dt;
            if (scan <= 0) { scan = 0.1; Scan(); }
        }

        void Mouse(double dt)
        {
            POINT p;
            if (GetCursorPos(out p))
            {
                bool moved = Math.Abs(p.X - last.X) + Math.Abs(p.Y - last.Y) > 1;
                CursorStill = moved ? 0 : CursorStill + dt;
                last = p; CursorX = p.X / scale; CursorY = p.Y / scale;
            }
            ButtonDown = GetAsyncKeyState(1) < 0 || GetAsyncKeyState(2) < 0 || GetAsyncKeyState(4) < 0;
            Keys(dt);
            Hour = DateTime.Now.Hour;
            var seen = new INPUT { Size = 8 };
            Away = GetLastInputInfo(ref seen) ? unchecked((uint)Environment.TickCount - seen.Time) / 1000.0 : 0;
        }

        /// <summary>Считает нажатия, чтобы лапы стучали в такт. Нужен только сам факт нажатия.</summary>
        void Keys(double dt)
        {
            int before = Hits;
            for (int k = 8; k <= 0xDE; k++)
            {
                if (!(k == 8 || k == 13 || k == 32 || k >= 0x30 && k <= 0x5A || k >= 0x60 && k <= 0x6F || k >= 0xBA)) continue;
                bool now = GetAsyncKeyState(k) < 0;
                if (now && !down[k]) Hits++;
                down[k] = now;
            }
            int n = Hits - before;
            Typing = typing.Feed(n, dt);
        }

        public override void Nudge(double dx, double dy)
        {
            POINT p;
            if (!GetCursorPos(out p)) return;
            SetCursorPos(p.X + (int)(dx * scale), p.Y + (int)(dy * scale));
            GetCursorPos(out last); // своё движение не считается движением хозяина
        }

        static bool Frame(IntPtr h, out RECT r) { return DwmGetWindowAttribute(h, 9, out r, 16) == 0 || GetWindowRect(h, out r); }

        bool Each(IntPtr h, IntPtr l)
        {
            if (!IsWindowVisible(h) || IsIconic(h)) return true;
            int ex = GetWindowLong(h, -20);
            if ((ex & (0x80 | 0x20 | 0x08000000)) != 0) return true; // служебные, прозрачные для мыши, неактивируемые
            int cloak;
            if (DwmGetWindowAttribute(h, 14, out cloak, 4) == 0 && cloak != 0) return true;
            uint pid; GetWindowThreadProcessId(h, out pid);
            if (pid == me) return true;
            string c = Class(h);
            if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd") return true;
            RECT r;
            if (!Frame(h, out r) || r.R - r.L < 200 * scale || r.B - r.T < 90 * scale) return true;
            wins.Add(new Win { H = h, R = r, Max = IsZoomed(h) });
            return true;
        }

        static string Class(IntPtr h) { var s = new StringBuilder(64); GetClassName(h, s, 64); return s.ToString(); }

        void Scan()
        {
            wins.Clear();
            EnumWindows(proc, IntPtr.Zero); // идёт сверху вниз
            var list = new List<Plat>();
            foreach (Screen s in Screen.AllScreens)
                list.Add(new Plat { L = s.WorkingArea.Left / scale, R = s.WorkingArea.Right / scale, Y = s.WorkingArea.Bottom / scale, WL = 0 });

            for (int i = 0; i < wins.Count; i++)
            {
                if (wins[i].Max) continue;
                RECT r = wins[i].R;
                System.Drawing.Rectangle area = Screen.FromRectangle(System.Drawing.Rectangle.FromLTRB(r.L, r.T, r.R, r.B)).WorkingArea;
                if (r.T < area.Top + 95 * scale || r.T > area.Bottom - 40 * scale) continue; // над окном коту не поместиться
                var parts = new List<int[]> { new[] { Math.Max(r.L, area.Left), Math.Min(r.R, area.Right) } };
                for (int j = 0; j < i; j++)
                {
                    RECT o = wins[j].R;
                    if (o.T > r.T || o.B <= r.T) continue;
                    var rest = new List<int[]>();
                    foreach (int[] p in parts)
                    {
                        if (o.R <= p[0] || o.L >= p[1]) { rest.Add(p); continue; }
                        if (o.L > p[0]) rest.Add(new[] { p[0], o.L });
                        if (o.R < p[1]) rest.Add(new[] { o.R, p[1] });
                    }
                    parts = rest;
                }
                foreach (int[] p in parts)
                    if (p[1] - p[0] > 80 * scale)
                        list.Add(new Plat { Id = wins[i].H, L = p[0] / scale, R = p[1] / scale, Y = r.T / scale, WL = r.L / scale, WR = r.R / scale, WB = r.B / scale });
            }
            Plats = list;
            // Под панелью задач есть ещё полоска до самого края экрана
            var lows = new List<Plat>(); int number = 0;
            foreach (Screen s in Screen.AllScreens)
            {
                number++; double tall = (s.Bounds.Bottom - s.WorkingArea.Bottom) / scale;
                if (tall > 20 && tall < 190) lows.Add(new Plat { Id = (IntPtr)(-100 - number), Low = true, L = s.WorkingArea.Left / scale, R = s.WorkingArea.Right / scale, Y = s.Bounds.Bottom / scale - 1 });
            }
            Lows = lows;
            FullScreen = Full();
        }

        static bool Full()
        {
            IntPtr h = GetForegroundWindow();
            RECT r;
            if (h == IntPtr.Zero || !IsWindowVisible(h) || !GetWindowRect(h, out r)) return false;
            string c = Class(h);
            if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd" || c == "XamlExplorerHostIslandWindow" || c == "Windows.UI.Core.CoreWindow") return false;
            if (IsZoomed(h) && (GetWindowLong(h, -16) & 0x00C00000) == 0x00C00000) return false;
            System.Drawing.Rectangle b = Screen.FromHandle(h).Bounds;
            return r.L <= b.Left && r.T <= b.Top && r.R >= b.Right && r.B >= b.Bottom;
        }

        /// <summary>Между обходами окон подтягивает одно — то, на котором сидит кот, чтобы он не отставал при перетаскивании.</summary>
        public void Follow(IntPtr h)
        {
            RECT r;
            if (h == IntPtr.Zero || !Frame(h, out r)) return;
            foreach (Plat p in Plats)
            {
                if (p.Id != h) continue;
                double dx = r.L / scale - p.WL;
                p.L += dx; p.R += dx; p.WL += dx; p.WR += dx; p.WB += r.T / scale - p.Y; p.Y = r.T / scale;
            }
        }
    }
}
