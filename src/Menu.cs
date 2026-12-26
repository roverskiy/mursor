using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Kotik
{
    /// <summary>Шапка меню: мордочка, кличка и полоски самочувствия.</summary>
    sealed class HeadItem : ToolStripMenuItem
    {
        public Image Face; public string Title; public double[] Bars; public double Scale;
        static readonly string[] names = { "Сытость", "Силы", "Веселье" };
        static readonly Color[] tints = { Color.FromArgb(0xE9, 0x8A, 0x3C), Color.FromArgb(0x5B, 0xAA, 0x6A), Color.FromArgb(0x5F, 0x8B, 0xE0) };

        public HeadItem(Image face, string title, double[] bars, double scale)
        {
            Face = face; Title = title; Bars = bars; Scale = scale; AutoSize = false; Size = new Size((int)(262 * scale), (int)(92 * scale));
            Text = Lang.F("Настройки: {0}", title); ToolTipText = Lang.T("Открыть настройки"); // для чтения с экрана
        }

        public void Draw(Graphics g, int width)
        {
            float k = (float)Scale; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            var r = new RectangleF(5 * k, 4 * k, width - 10 * k, Height - 9 * k);
            using (GraphicsPath p = MenuPaint.Round(r, 11 * k)) using (var b = new SolidBrush(Selected ? Color.FromArgb(0xCF, 0xDC, 0xF8) : Color.FromArgb(0xDF, 0xE8, 0xFB))) g.FillPath(b, p);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(Face, r.X + 7 * k, r.Bottom - 60 * k, 60 * k, 60 * k);
            float x = r.X + 72 * k, y = r.Y + 6 * k, w = r.Right - 12 * k - x;
            using (var f = new Font("Segoe UI Semibold", 12f)) using (var ink = new SolidBrush(MenuPaint.Ink)) using (var cut = new StringFormat(StringFormatFlags.NoWrap) { Trimming = StringTrimming.EllipsisCharacter }) g.DrawString(Title, f, ink, new RectangleF(x - 3 * k, y, w + 6 * k, 24 * k), cut);
            using (var f = new Font("Segoe UI", 8f)) using (var ink = new SolidBrush(MenuPaint.Faint))
                for (int i = 0; i < 3; i++)
                {
                    float t = y + 26 * k + i * 16 * k, left = x + 56 * k, full = w - 56 * k; g.DrawString(Lang.T(names[i]), f, ink, x - 2 * k, t);
                    using (GraphicsPath p = MenuPaint.Round(new RectangleF(left, t + 5 * k, full, 7 * k), 3.5f * k)) g.FillPath(Brushes.White, p);
                    using (GraphicsPath p = MenuPaint.Round(new RectangleF(left, t + 5 * k, Math.Max(7 * k, full * (float)Math.Max(0, Math.Min(1, Bars[i]))), 7 * k), 3.5f * k)) using (var b = new SolidBrush(tints[i])) g.FillPath(b, p);
                }
        }
    }

    /// <summary>Рисует меню в цветах котика.</summary>
    sealed class MenuPaint : ToolStripProfessionalRenderer
    {
        public static readonly Color Paper = Color.FromArgb(0xFF, 0xF8, 0xEE), Ink = Color.FromArgb(0x3B, 0x2E, 0x2A), Faint = Color.FromArgb(0x76, 0x64, 0x5A), Edge = Color.FromArgb(0xEF, 0xDF, 0xCB), Hover = Color.FromArgb(0xFF, 0xDF, 0xBC), Warm = Color.FromArgb(0xDC, 0x74, 0x30);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int n);
        readonly float k;
        public MenuPaint(double scale) { k = (float)scale; RoundedEdges = false; }

        public static GraphicsPath Round(RectangleF r, float q)
        {
            var p = new GraphicsPath(); float d = Math.Min(q * 2, Math.Min(r.Width, r.Height));
            p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure(); return p;
        }

        /// <summary>Одевает меню и все вложенные: шрифт, цвета, круглые углы.</summary>
        public void Dress(ToolStripDropDownMenu m, Font font)
        {
            m.Renderer = this; m.Font = font; m.BackColor = Paper; m.ForeColor = Ink; m.Padding = new Padding((int)(2 * k), (int)(5 * k), (int)(2 * k), (int)(5 * k)); m.DropShadowEnabled = true;
            m.HandleCreated -= Corners; m.HandleCreated += Corners; if (m.IsHandleCreated) Corners(m, EventArgs.Empty);
            foreach (ToolStripItem i in m.Items)
            {
                var sub = i as ToolStripMenuItem; if (sub == null || sub is HeadItem) continue;
                sub.Padding = new Padding(0, (int)(3 * k), 0, (int)(3 * k));
                if (sub.HasDropDownItems) Dress((ToolStripDropDownMenu)sub.DropDown, font);
            }
        }
        static void Corners(object s, EventArgs e) { int round = 2; try { DwmSetWindowAttribute(((Control)s).Handle, 33, ref round, 4); } catch (Exception) { } }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) { using (var b = new SolidBrush(Paper)) e.Graphics.FillRectangle(b, e.AffectedBounds); }
        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) { using (var p = new Pen(Edge)) e.Graphics.DrawRectangle(p, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1); }
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            var head = e.Item as HeadItem; if (head != null) { head.Draw(e.Graphics, Math.Min(e.Item.Width, e.ToolStrip.ClientSize.Width - e.Item.Bounds.X * 2)); return; }
            if (!e.Item.Enabled || !(e.Item.Selected || e.Item.Pressed)) return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath p = Round(new RectangleF(5 * k, 1 * k, e.Item.Width - 10 * k, e.Item.Height - 2 * k), 7 * k)) using (var b = new SolidBrush(Hover)) e.Graphics.FillPath(b, p);
        }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) { if (e.Item is HeadItem) return; e.TextColor = Ink; base.OnRenderItemText(e); }
        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e) { e.ArrowColor = Faint; base.OnRenderArrow(e); }
        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            Rectangle r = e.ImageRectangle; float x = r.X + r.Width / 2f, y = r.Y + r.Height / 2f; e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var p = new Pen(Warm, 2.2f * k) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round }) e.Graphics.DrawLines(p, new[] { new PointF(x - 5 * k, y), new PointF(x - 1.4f * k, y + 3.6f * k), new PointF(x + 5.4f * k, y - 4 * k) });
        }
        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e) { int y = e.Item.Height / 2; using (var p = new Pen(Edge)) e.Graphics.DrawLine(p, 12 * k, y, e.Item.Width - 12 * k, y); }
    }
}
