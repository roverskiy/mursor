using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Kotik
{
    /// <summary>Узнаёт, где на панели задач стоят значки. Ничего не нажимает, названий программ не хранит на диске.</summary>
    public sealed class TaskIcons
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string c, string t);
        readonly object gate = new object();
        List<Rect> spots = new List<Rect>(); double left = 1e9, fresh = -1;
        /// <summary>Кот рядом с панелью: смотреть чаще.</summary>
        public volatile bool Near;

        public TaskIcons() { new Thread(Run) { IsBackground = true, Name = "Icons", Priority = ThreadPriority.BelowNormal }.Start(); }

        /// <summary>Значки в точках экрана и левый край самой левой кнопки.</summary>
        public List<Rect> Look(out double first) { lock (gate) { first = left; return spots; } }
        /// <summary>Середина значка, который только что появился, или -1. Отдаётся один раз.</summary>
        public double News() { lock (gate) { double x = fresh; fresh = -1; return x; } }

        void Run()
        {
            HashSet<string> known = null;
            var button = new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button);
            while (true)
            {
                try
                {
                    IntPtr h = FindWindow("Shell_TrayWnd", null);
                    var list = new List<Rect>(); double first = 1e9, came = -1; var ids = new HashSet<string>();
                    if (h != IntPtr.Zero)
                        foreach (AutomationElement e in AutomationElement.FromHandle(h).FindAll(TreeScope.Descendants, button))
                        {
                            AutomationElement.AutomationElementInformation i = e.Current; Rect r = i.BoundingRectangle;
                            if (r.IsEmpty || r.Width < 10) continue;
                            first = Math.Min(first, r.Left);
                            bool task = i.ClassName == "Taskbar.TaskListButtonAutomationPeer";
                            if (!task && i.AutomationId != "StartButton") continue;
                            list.Add(r);
                            if (task && ids.Add(i.AutomationId) && known != null && !known.Contains(i.AutomationId)) came = r.Left + r.Width / 2;
                        }
                    if (ids.Count > 0) known = ids;
                    lock (gate) { spots = list; left = first; if (came >= 0) fresh = came; }
                }
                catch (Exception) { lock (gate) spots = new List<Rect>(); }
                for (int n = 0; n < (Near ? 6 : 24); n++) Thread.Sleep(500);
            }
        }
    }

    /// <summary>Значок, который качается от удара лапой. Это картинка поверх панели: сам значок на месте и нажимается.</summary>
    public sealed class IconView : FrameworkElement
    {
        const double Half = 15, Tall = 14, Room = 16;
        public const double W = 2 * (Half + Room), H = 2 * (Tall + Room);
        BitmapSource patch, sprite; double x, vx, y, vy, turn, spin;
        /// <summary>Какой значок снят: его середина в единицах кота, или -1.</summary>
        public double Taken = -1;
        public bool Moving { get; private set; }

        /// <summary>Снимает значок и дорисовывает под ним фон панели. cx, cy — середина в точках экрана.</summary>
        public void Take(int cx, int cy, double scale)
        {
            int w = (int)Math.Round(2 * Half * scale), h = (int)Math.Round(2 * Tall * scale); var raw = new byte[w * h * 4];
            using (var b = new System.Drawing.Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppRgb))
            {
                using (System.Drawing.Graphics g = System.Drawing.Graphics.FromImage(b)) g.CopyFromScreen(cx - w / 2, cy - h / 2, 0, 0, b.Size);
                System.Drawing.Imaging.BitmapData d = b.LockBits(new System.Drawing.Rectangle(0, 0, w, h), System.Drawing.Imaging.ImageLockMode.ReadOnly, b.PixelFormat);
                Marshal.Copy(d.Scan0, raw, 0, raw.Length); b.UnlockBits(d);
            }
            byte[] back, front; Cut(raw, w, h, out back, out front);
            patch = BitmapSource.Create(w, h, 96 * scale, 96 * scale, PixelFormats.Bgra32, null, back, w * 4); patch.Freeze();
            sprite = BitmapSource.Create(w, h, 96 * scale, 96 * scale, PixelFormats.Bgra32, null, front, w * 4); sprite.Freeze();
        }

        /// <summary>Фон — плавный переход между краями каждой строки; значок — всё, что от фона отличается.</summary>
        public static void Cut(byte[] raw, int w, int h, out byte[] back, out byte[] front)
        {
            back = new byte[raw.Length]; front = new byte[raw.Length];
            for (int j = 0; j < h; j++)
                for (int i = 0; i < w; i++)
                {
                    int o = (j * w + i) * 4, a = j * w * 4, z = a + (w - 1) * 4, far = 0; double k = i / (double)(w - 1);
                    for (int n = 0; n < 3; n++) { back[o + n] = (byte)(raw[a + n] + (raw[z + n] - raw[a + n]) * k); front[o + n] = raw[o + n]; far = Math.Max(far, Math.Abs(raw[o + n] - back[o + n])); }
                    back[o + 3] = 255; front[o + 3] = (byte)Math.Max(0, Math.Min(255, (far - 6) * 9));
                }
        }

        public void Tap(int dir, bool big)
        {
            vx += dir * (big ? 230 : 110); vy = big ? -185 : -75; spin += dir * (big ? 460 : 240); Moving = true;
        }
        public void Still() { x = vx = y = vy = turn = spin = 0; Moving = false; }

        public void Tick(double dt)
        {
            if (!Moving) return;
            for (double left = Math.Min(dt, 0.1); left > 0; left -= 0.004)
            {
                double s = Math.Min(0.004, left);
                vx += (-480 * x - 7 * vx) * s; x += vx * s; spin += (-400 * turn - 6 * spin) * s; turn += spin * s;
                vy += 1400 * s; y += vy * s; if (y > 0) { y = 0; vy = vy > 40 ? -vy * 0.4 : 0; }
            }
            x = Math.Max(-Room, Math.Min(Room, x));
            if (Math.Abs(x) < 0.25 && Math.Abs(vx) < 5 && Math.Abs(turn) < 0.6 && Math.Abs(spin) < 12 && y > -0.2) Still();
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            if (patch == null) return;
            var r = new Rect(Room, Room, patch.Width, patch.Height);
            dc.DrawImage(patch, r);
            dc.PushTransform(new TranslateTransform(x, y)); dc.PushTransform(new RotateTransform(turn, W / 2, H - Room - 2));
            dc.DrawImage(sprite, r); dc.Pop(); dc.Pop();
        }
    }
}
