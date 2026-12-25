using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;

namespace Kotik
{
    /// <summary>
    /// Замечает, что хозяин смотрит видео. Пока в колонках тихо, на экран не смотрит вообще.
    /// Когда есть звук, дважды в секунду берёт редкие точки экрана; они остаются в памяти и никуда не пишутся.
    /// </summary>
    public sealed class VideoSpy
    {
        const int Step = 8; // одна точка на 8 пикселей

        [DllImport("user32.dll")] static extern int GetSystemMetrics(int i);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool StretchBlt(IntPtr d, int x, int y, int w, int h, IntPtr s, int sx, int sy, int sw, int sh, int op);
        [DllImport("gdi32.dll")] static extern int SetStretchBltMode(IntPtr d, int m);

        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Devices { }
        [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IDevices { [PreserveSig] int List(); [PreserveSig] int Default(int flow, int role, out IDevice d); }
        [Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IDevice { [PreserveSig] int Activate(ref Guid id, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
        [Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IMeter { [PreserveSig] int Peak(out float v); }

        readonly object gate = new object();
        List<Box> own = new List<Box>();
        bool on; Box where;
        volatile bool enabled = true, music;
        /// <summary>Звук идёт уже больше десяти секунд.</summary>
        public bool Music { get { return music; } }
        public bool Enabled { get { return enabled; } set { enabled = value; } }

        public VideoSpy() { new Thread(Run) { IsBackground = true, Name = "Video", Priority = ThreadPriority.BelowNormal }.Start(); }

        /// <summary>Прямоугольник видео в пикселях экрана. mine — окна кота, их движение не в счёт.</summary>
        public bool Look(List<Box> mine, out Box r) { lock (gate) { own = mine; r = where; return on; } }

        static IMeter Meter()
        {
            IDevice d; object o; Guid id = typeof(IMeter).GUID;
            if (((IDevices)new Devices()).Default(0, 1, out d) != 0 || d.Activate(ref id, 23, IntPtr.Zero, out o) != 0) return null;
            return (IMeter)o;
        }

        void Run()
        {
            var clock = Stopwatch.StartNew(); IMeter meter = null; Motion motion = null;
            int vw = 0, vh = 0; double meterAt = -99, heard = -99, since = 0;
            while (true)
            {
                Thread.Sleep(500);
                try
                {
                    double now = clock.Elapsed.TotalSeconds;
                    if (!enabled) { motion = null; Tell(false, new Box()); heard = -99; music = false; continue; }
                    if (now - meterAt > 5) { meterAt = now; meter = Meter(); } // наушники могли подключить на ходу
                    float peak;
                    if (meter != null && meter.Peak(out peak) == 0 && peak > 0.001) { if (now - heard > 2.5) since = now; heard = now; }
                    music = now - heard < 2.5 && now - since > 10;
                    // В разговоре бывают паузы, а тихий фильм с картинкой всё ещё фильм.
                    if (now - heard > (motion != null && motion.On ? 20 : 4)) { motion = null; Tell(false, new Box()); continue; }

                    int x = GetSystemMetrics(76), y = GetSystemMetrics(77), w = GetSystemMetrics(78), h = GetSystemMetrics(79);
                    if (motion == null || w != vw || h != vh) { vw = w; vh = h; motion = new Motion(w / Step, h / Step); }
                    int[] dots = Grab(x, y, w, h);
                    var mine = new List<Box>();
                    lock (gate) foreach (Box o in own) mine.Add(new Box((o.L - x) / Step - 1, (o.T - y) / Step - 1, (o.R - x) / Step + 2, (o.B - y) / Step + 2));
                    motion.Feed(dots, now, mine);
                    Box b = motion.Where;
                    Tell(motion.On, new Box(b.L * Step + x, b.T * Step + y, b.R * Step + x, b.B * Step + y));
                }
                catch (Exception) { motion = null; meter = null; Tell(false, new Box()); } // экран заблокирован, устройство пропало
            }
        }

        void Tell(bool v, Box b) { lock (gate) { on = v; where = b; } }

        static int[] Grab(int x, int y, int w, int h)
        {
            int cw = w / Step, ch = h / Step; var dots = new int[cw * ch];
            using (var bmp = new Bitmap(cw, ch, PixelFormat.Format32bppRgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    IntPtr to = g.GetHdc(), from = GetDC(IntPtr.Zero);
                    try { SetStretchBltMode(to, 3); if (!StretchBlt(to, 0, 0, cw, ch, from, x, y, cw * Step, ch * Step, 0x00CC0020)) throw new InvalidOperationException(); }
                    finally { ReleaseDC(IntPtr.Zero, from); g.ReleaseHdc(to); }
                }
                BitmapData d = bmp.LockBits(new Rectangle(0, 0, cw, ch), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
                Marshal.Copy(d.Scan0, dots, 0, dots.Length);
                bmp.UnlockBits(d);
            }
            for (int i = 0; i < dots.Length; i++) dots[i] &= 0xFFFFFF;
            return dots;
        }
    }
}
