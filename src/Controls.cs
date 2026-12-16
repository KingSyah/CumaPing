using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace OnlyPing
{
    internal enum DotState { Idle, Run, Rest, Err }

    // Palet warna (sama dengan versi PowerShell sebelumnya).
    internal static class Theme
    {
        public static readonly Color Bg = ColorTranslator.FromHtml("#F1F3F7");
        public static readonly Color White = Color.White;
        public static readonly Color Line = ColorTranslator.FromHtml("#E5E7EB");
        public static readonly Color Text = ColorTranslator.FromHtml("#111827");
        public static readonly Color Muted = ColorTranslator.FromHtml("#6B7280");
        public static readonly Color Faint = ColorTranslator.FromHtml("#9CA3AF");
        public static readonly Color Accent = ColorTranslator.FromHtml("#2563EB");
        public static readonly Color AccentDark = ColorTranslator.FromHtml("#1D4ED8");
        public static readonly Color DotRun = ColorTranslator.FromHtml("#22C55E");
        public static readonly Color DotRest = ColorTranslator.FromHtml("#F59E0B");
        public static readonly Color DotIdle = ColorTranslator.FromHtml("#94A3B8");
        public static readonly Color DotErr = ColorTranslator.FromHtml("#EF4444");

        public static readonly Color ConBg = ColorTranslator.FromHtml("#0C0C0C");
        public static readonly Color ConText = ColorTranslator.FromHtml("#E5E7EB");
        public static readonly Color ConMuted = ColorTranslator.FromHtml("#9CA3AF");
        public static readonly Color ConOk = ColorTranslator.FromHtml("#4ADE80");
        public static readonly Color ConErr = ColorTranslator.FromHtml("#F87171");
        public static readonly Color ConWarn = ColorTranslator.FromHtml("#FBBF24");
        public static readonly Color ConAccent = ColorTranslator.FromHtml("#60A5FA");

        public static readonly Color StatBg = ColorTranslator.FromHtml("#111827");
        public static readonly Color StatLine = ColorTranslator.FromHtml("#1F2937");
        public static readonly Color StatCaption = ColorTranslator.FromHtml("#94A3B8");

        public static readonly Color TabBg = ColorTranslator.FromHtml("#E3E8F0");
        public static readonly Color PillOk = ColorTranslator.FromHtml("#DCFCE7");
        public static readonly Color PillBad = ColorTranslator.FromHtml("#FEE2E2");
        public static readonly Color PillIdle = ColorTranslator.FromHtml("#F1F5F9");
        public static readonly Color TextOk = ColorTranslator.FromHtml("#15803D");
        public static readonly Color TextBad = ColorTranslator.FromHtml("#B91C1C");

        public static Color DotColor(DotState s)
        {
            switch (s)
            {
                case DotState.Run: return DotRun;
                case DotState.Rest: return DotRest;
                case DotState.Err: return DotErr;
                default: return DotIdle;
            }
        }
    }

    internal static class Ui
    {
        private static float scale;

        // Dihitung saat pertama dipakai (setelah proses ditandai DPI-aware di Program.Main).
        public static float Scale
        {
            get { if (scale <= 0f) scale = ComputeScale(); return scale; }
        }

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool DestroyIcon(IntPtr hIcon);

        private static float ComputeScale()
        {
            try
            {
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) return g.DpiX / 96f;
            }
            catch { return 1f; }
        }

        public static int S(int v) { return (int)Math.Round(v * Scale); }

        public static Font Font(float size, FontStyle style)
        {
            return new Font("Segoe UI", size, style, GraphicsUnit.Point);
        }

        public static void SetCue(TextBox box, string text)
        {
            try { SendMessage(box.Handle, 0x1501, (IntPtr)1, text); } catch { }
        }

        public static Button MakeButton(string text, bool primary)
        {
            Button b = new Button();
            b.Text = text;
            b.FlatStyle = FlatStyle.Flat;
            b.UseVisualStyleBackColor = false;
            b.Cursor = Cursors.Hand;
            b.Font = Font(9f, FontStyle.Regular);
            b.TabStop = false;
            if (primary)
            {
                b.BackColor = Theme.Accent;
                b.ForeColor = Color.White;
                b.FlatAppearance.BorderColor = Theme.Accent;
                b.FlatAppearance.MouseOverBackColor = Theme.AccentDark;
                b.FlatAppearance.MouseDownBackColor = Theme.AccentDark;
            }
            else
            {
                b.BackColor = Color.White;
                b.ForeColor = Theme.Text;
                b.FlatAppearance.BorderColor = ColorTranslator.FromHtml("#D1D5DB");
                b.FlatAppearance.MouseOverBackColor = ColorTranslator.FromHtml("#F3F4F6");
                b.FlatAppearance.MouseDownBackColor = ColorTranslator.FromHtml("#E5E7EB");
            }
            return b;
        }

        public static GraphicsPath RoundRect(Rectangle r, int radius)
        {
            int d = radius * 2;
            GraphicsPath p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static GraphicsPath TopRoundRect(Rectangle r, int radius)
        {
            int d = radius * 2;
            GraphicsPath p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddLine(r.Right, r.Bottom, r.X, r.Bottom);
            p.CloseFigure();
            return p;
        }
    }

    // Lencana status koneksi di bar atas (SIAP / TERHUBUNG / TERPUTUS).
    internal sealed class ConnPill : Control
    {
        private string state = "idle";
        private bool showText = true;

        public ConnPill()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Font = Ui.Font(7.5f, FontStyle.Bold);
            UpdateSize();
        }

        public string State
        {
            get { return state; }
            set { if (state != value) { state = value; Invalidate(); } }
        }

        public bool ShowText
        {
            get { return showText; }
            set { if (showText != value) { showText = value; UpdateSize(); Invalidate(); } }
        }

        private string Caption
        {
            get { return state == "ok" ? Loc.T("TERHUBUNG", "CONNECTED") : (state == "bad" ? Loc.T("TERPUTUS", "OFFLINE") : Loc.T("SIAP", "READY")); }
        }

        private void UpdateSize()
        {
            int w = Ui.S(24);
            if (showText) w = Ui.S(30) + TextRenderer.MeasureText(Loc.T("TERHUBUNG", "CONNECTED"), Font).Width;
            Size = new Size(w, Ui.S(22));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color bg = state == "ok" ? Theme.PillOk : (state == "bad" ? Theme.PillBad : Theme.PillIdle);
            Color fg = state == "ok" ? Theme.TextOk : (state == "bad" ? Theme.TextBad : ColorTranslator.FromHtml("#64748B"));
            Color dot = state == "ok" ? Theme.DotRun : (state == "bad" ? Theme.DotErr : Theme.DotIdle);
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath p = Ui.RoundRect(r, Ui.S(6)))
            using (SolidBrush b = new SolidBrush(bg))
                g.FillPath(b, p);
            int ds = Ui.S(7);
            int dx = showText ? Ui.S(9) : (Width - ds) / 2;
            using (SolidBrush b = new SolidBrush(dot))
                g.FillEllipse(b, dx, (Height - ds) / 2, ds, ds);
            if (showText)
            {
                Rectangle tr = new Rectangle(dx + ds + Ui.S(5), 0, Width - dx - ds - Ui.S(8), Height);
                TextRenderer.DrawText(g, Caption, Font, tr, fg, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }
    }

    // Strip statistik di bawah konsol: dikirim, diterima, hilang, min/rata2/maks.
    internal sealed class StatsStrip : Control
    {
        private readonly string[] captions = new string[] { Loc.T("DIKIRIM", "SENT"), Loc.T("DITERIMA", "RECEIVED"), Loc.T("HILANG", "LOSS"), Loc.T("MIN / RATA2 / MAKS", "MIN / AVG / MAX") };
        private readonly string[] values = new string[] { "-", "-", "-", "-" };
        private bool lossRed;
        private int columns = 4;
        private readonly Font capFont = Ui.Font(7f, FontStyle.Bold);
        private readonly Font valFont = Ui.Font(10f, FontStyle.Bold);

        public StatsStrip()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.StatBg;
            ApplyHeight();
        }

        public int Columns
        {
            get { return columns; }
            set { if (columns != value) { columns = value; ApplyHeight(); Invalidate(); } }
        }

        private void ApplyHeight()
        {
            Height = columns == 4 ? Ui.S(48) : Ui.S(84);
        }

        public void SetValues(string sent, string recv, string loss, bool lossIsRed, string rtt)
        {
            values[0] = sent; values[1] = recv; values[2] = loss; values[3] = rtt;
            lossRed = lossIsRed;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.StatBg);
            using (Pen p = new Pen(Theme.StatLine))
                g.DrawLine(p, 0, 0, Width, 0);
            int rows = columns == 4 ? 1 : 2;
            int padX = Ui.S(12), padY = Ui.S(7);
            int cellW = (Width - padX * 2) / columns;
            int cellH = (Height - padY * 2) / rows;
            for (int i = 0; i < 4; i++)
            {
                int cx = padX + (i % columns) * cellW;
                int cy = padY + (i / columns) * cellH;
                TextRenderer.DrawText(g, captions[i], capFont, new Rectangle(cx, cy, cellW, Ui.S(14)), Theme.StatCaption,
                    TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                Color vc = (i == 2 && lossRed) ? Theme.DotErr : Theme.ConText;
                TextRenderer.DrawText(g, values[i], valFont, new Rectangle(cx, cy + Ui.S(14), cellW, Ui.S(20)), vc,
                    TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { capFont.Dispose(); valFont.Dispose(); }
            base.Dispose(disposing);
        }
    }

    // Tab sesi ping: titik status, nama, host, tombol tutup.
    internal sealed class TabHeader : Control
    {
        private DotState dot = DotState.Idle;
        private string label = "";
        private string host = "";
        private bool selected;
        private bool showHost = true;
        private bool hoverClose;
        private bool hoverViewMode;
        private int nameMax;
        private readonly Font nameFont = Ui.Font(9f, FontStyle.Bold);
        private readonly Font hostFont = Ui.Font(8f, FontStyle.Regular);
        private Rectangle closeRect = Rectangle.Empty;
        private Rectangle viewModeRect = Rectangle.Empty;

        public event EventHandler TabSelected;
        public event EventHandler CloseClicked;
        public event EventHandler ViewModeToggled;

        public TabHeader(string label, string host)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            this.label = label;
            this.host = host;
            nameMax = Ui.S(120);
            Cursor = Cursors.Hand;
            Margin = new Padding(0, 0, Ui.S(3), 0);
            Recalc();
        }

        public DotState Dot
        {
            get { return dot; }
            set { if (dot != value) { dot = value; Invalidate(); } }
        }

        public string Label
        {
            get { return label; }
            set { label = value; Recalc(); Invalidate(); }
        }

        public bool Selected
        {
            get { return selected; }
            set { if (selected != value) { selected = value; Invalidate(); } }
        }

        public bool ShowHost
        {
            get { return showHost; }
            set { if (showHost != value) { showHost = value; nameMax = value ? Ui.S(120) : Ui.S(110); Recalc(); Invalidate(); } }
        }

        private void Recalc()
        {
            int nameW = Math.Min(nameMax, TextRenderer.MeasureText(label, nameFont, new Size(1000, 100), TextFormatFlags.NoPrefix).Width);
            int w = Ui.S(12) + Ui.S(8) + Ui.S(7) + nameW;
            if (showHost) w += Ui.S(6) + TextRenderer.MeasureText(host, hostFont, new Size(1000, 100), TextFormatFlags.NoPrefix).Width + Ui.S(4);
            w += Ui.S(4) + Ui.S(22) + Ui.S(4) + Ui.S(18) + Ui.S(8);
            Size = new Size(w, Ui.S(30));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Bg);
            Rectangle r = new Rectangle(0, Ui.S(2), Width - 1, Height - Ui.S(2));
            Color bg = selected ? Theme.ConBg : Theme.TabBg;
            Color fg = selected ? Color.White : ColorTranslator.FromHtml("#1F2937");
            using (GraphicsPath p = Ui.TopRoundRect(r, Ui.S(8)))
            using (SolidBrush b = new SolidBrush(bg))
                g.FillPath(b, p);

            int ds = Ui.S(8);
            int x = Ui.S(12);
            using (SolidBrush b = new SolidBrush(Theme.DotColor(dot)))
                g.FillEllipse(b, x, (Height - ds) / 2 + Ui.S(1), ds, ds);
            x += ds + Ui.S(7);

            int nameW = Math.Min(nameMax, TextRenderer.MeasureText(label, nameFont, new Size(1000, 100), TextFormatFlags.NoPrefix).Width);
            TextRenderer.DrawText(g, label, nameFont, new Rectangle(x, Ui.S(2), nameW, Height - Ui.S(2)), fg,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            x += nameW;

            if (showHost)
            {
                x += Ui.S(6);
                int hw = TextRenderer.MeasureText(host, hostFont, new Size(1000, 100), TextFormatFlags.NoPrefix).Width;
                Color hc = selected ? Theme.ConMuted : Theme.Muted;
                TextRenderer.DrawText(g, host, hostFont, new Rectangle(x, Ui.S(2), hw + Ui.S(4), Height - Ui.S(2)), hc,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }

            int cs = Ui.S(18);
            int vs = Ui.S(18);
            viewModeRect = new Rectangle(Width - cs - Ui.S(8) - vs - Ui.S(6), (Height - vs) / 2 + Ui.S(1), vs, vs);
            if (hoverViewMode)
            {
                using (SolidBrush b = new SolidBrush(selected ? ColorTranslator.FromHtml("#374151") : ColorTranslator.FromHtml("#CBD5E1")))
                    g.FillEllipse(b, viewModeRect);
            }
            TextRenderer.DrawText(g, "\u2316", Ui.Font(8f, FontStyle.Regular), viewModeRect, Theme.StatCaption,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            closeRect = new Rectangle(Width - cs - Ui.S(8), (Height - cs) / 2 + Ui.S(1), cs, cs);
            if (hoverClose)
            {
                using (SolidBrush b = new SolidBrush(selected ? ColorTranslator.FromHtml("#374151") : ColorTranslator.FromHtml("#CBD5E1")))
                    g.FillEllipse(b, closeRect);
            }
            TextRenderer.DrawText(g, "\u2715", Ui.Font(7.5f, FontStyle.Regular), closeRect, Theme.StatCaption,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool h = closeRect.Contains(e.Location);
            bool hv = viewModeRect.Contains(e.Location);
            if (h != hoverClose || hv != hoverViewMode) { hoverClose = h; hoverViewMode = hv; Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (hoverClose || hoverViewMode) { hoverClose = false; hoverViewMode = false; Invalidate(); }
            base.OnMouseLeave(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                if (viewModeRect.Contains(e.Location))
                {
                    if (ViewModeToggled != null) ViewModeToggled(this, EventArgs.Empty);
                }
                else if (closeRect.Contains(e.Location))
                {
                    if (CloseClicked != null) CloseClicked(this, EventArgs.Empty);
                }
                else if (TabSelected != null) TabSelected(this, EventArgs.Empty);
            }
            else if (e.Button == MouseButtons.Right)
            {
                if (ViewModeToggled != null) ViewModeToggled(this, EventArgs.Empty);
            }
            base.OnMouseUp(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { nameFont.Dispose(); hostFont.Dispose(); }
            base.Dispose(disposing);
        }
    }

    // Simple chart: timeline of ping response times (ms).
    internal sealed class ChartPanel : Control
    {
        private List<int> data = new List<int>();
        private int sent, recv;
        private const int MaxDataPoints = 60;

        public ChartPanel()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
            BackColor = Theme.ConBg;
        }

        public void SetData(List<int> times, int sentCount, int recvCount)
        {
            data = new List<int>(times);
            if (data.Count > MaxDataPoints) data.RemoveRange(0, data.Count - MaxDataPoints);
            sent = sentCount;
            recv = recvCount;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            int w = ClientSize.Width, h = ClientSize.Height;
            
            if (data.Count < 2)
            {
                using (SolidBrush textBrush = new SolidBrush(Theme.ConMuted))
                using (Font smallFont = new Font("Consolas", 9, FontStyle.Regular, GraphicsUnit.Point))
                {
                    string msg = Loc.T("Menunggu data ping...", "Waiting for ping data...");
                    SizeF sz = g.MeasureString(msg, smallFont);
                    g.DrawString(msg, smallFont, textBrush, w / 2 - sz.Width / 2, h / 2 - sz.Height / 2);
                }
                return;
            }

            g.SmoothingMode = SmoothingMode.AntiAlias;
            int margin = Ui.S(40);
            int graphW = w - 2 * margin, graphH = h - 2 * margin;

            if (graphW < 10 || graphH < 10) return;

            // Find min/max
            int minVal = int.MaxValue, maxVal = 0;
            foreach (int v in data) { if (v >= 0) { minVal = Math.Min(minVal, v); maxVal = Math.Max(maxVal, v); } }
            if (minVal == int.MaxValue) minVal = 0;
            
            int range = Math.Max(maxVal - minVal + 10, 50);

            // Draw grid + axes
            using (Pen gridPen = new Pen(Theme.StatLine))
            {
                // Y axis
                g.DrawLine(gridPen, margin, margin, margin, h - margin);
                // X axis
                g.DrawLine(gridPen, margin, h - margin, w - margin, h - margin);
            }

            // Draw data points + line
            if (data.Count > 1)
            {
                Point[] points = new Point[data.Count];
                for (int i = 0; i < data.Count; i++)
                {
                    int v = data[i];
                    float x = margin + (i / (float)(data.Count - 1)) * graphW;
                    float y = h - margin - ((v - minVal) / (float)range) * graphH;
                    points[i] = new Point((int)x, (int)y);
                }
                using (Pen linePen = new Pen(Theme.ConOk, 2))
                    g.DrawLines(linePen, points);

                // Draw points
                using (SolidBrush pointBrush = new SolidBrush(Theme.ConOk))
                {
                    foreach (Point pt in points)
                        g.FillEllipse(pointBrush, pt.X - 2, pt.Y - 2, 4, 4);
                }
            }

            // Labels
            using (SolidBrush textBrush = new SolidBrush(Theme.ConMuted))
            using (Font smallFont = new Font("Consolas", 8, FontStyle.Regular, GraphicsUnit.Point))
            {
                string info = string.Format("{0}/{1} OK · min {2}ms max {3}ms", recv, sent, minVal, maxVal);
                SizeF sz = g.MeasureString(info, smallFont);
                g.DrawString(info, smallFont, textBrush, w / 2 - sz.Width / 2, h - margin + Ui.S(8));
            }
        }
    }

    // Language support: ID / EN
    internal static class Loc
    {
        public static string Lang = "ID";   // ID | EN

        // Teks ditulis berpasangan di tempat pemakaiannya: Loc.T("Indonesia", "English").
        public static string T(string id, string en)
        {
            return Lang == "EN" ? en : id;
        }

        public static void SetLanguage(string lang)
        {
            if (lang == "ID" || lang == "EN")
            { 
                Lang = lang;
                SaveLanguage();
            }
        }

        private static void SaveLanguage()
        {
            try
            {
                string settingsFile = System.IO.Path.Combine(AppPaths.Dir, "settings.json");
                object cfg = Json.TryReadFile(settingsFile);
                
                // Baca all existing settings
                int packets = Json.GetInt(cfg, "packets", 4);
                bool continuous = Json.GetBool(cfg, "continuous", false);
                string layout = Json.GetString(cfg, "layout") ?? "normal";
                bool miniHideBar = Json.GetBool(cfg, "miniHideBar", false);
                
                // Rebuild dengan language baru
                string json = "{\r\n    \"language\":  " + Json.Quote(Lang) +
                    ",\r\n    \"packets\":  " + packets +
                    ",\r\n    \"continuous\":  " + (continuous ? "true" : "false") +
                    ",\r\n    \"layout\":  " + Json.Quote(layout) +
                    ",\r\n    \"miniHideBar\":  " + (miniHideBar ? "true" : "false") +
                    "\r\n}";
                Json.TryWriteFile(settingsFile, json);
            }
            catch { }
        }

        public static void LoadLanguage()
        {
            try
            {
                string settingsFile = System.IO.Path.Combine(AppPaths.Dir, "settings.json");
                object cfg = Json.TryReadFile(settingsFile);
                string lang = Json.GetString(cfg, "language");
                if (lang == "EN" || lang == "ID") Lang = lang;
            }
            catch { }
        }
    }
}
