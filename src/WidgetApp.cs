using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Net.NetworkInformation;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace OnlyPing
{
    // Widget monitor system tray: ikon berubah warna sesuai kualitas ping,
    // klik kiri menampilkan/menyembunyikan panel kecil. Dijalankan lewat: PingCepat.exe --widget
    internal sealed class WidgetApp : ApplicationContext
    {
        private const int TimeoutMs = 1500;
        private const int IntervalMs = 2000;

        private readonly string widgetFile = System.IO.Path.Combine(AppPaths.Dir, "widget-settings.json");
        private readonly string targetsFile = System.IO.Path.Combine(AppPaths.Dir, "targets.json");

        private readonly NotifyIcon tray = new NotifyIcon();
        private readonly Form panel = new Form();
        private readonly Panel bar = new Panel();
        private readonly Label lblHost = new Label();
        private readonly Label lblClose = new Label();
        private readonly Label lblMs = new Label();
        private readonly Label lblStatus = new Label();
        private readonly Label lblLoss = new Label();
        private readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        private readonly EventWaitHandle showEvent;

        private string host = "8.8.8.8";
        private string label = "Google DNS";
        private bool running = true;
        private bool placed;
        private string widgetSize = "medium";   // small | medium | large

        private Task<ProbeResult> task;
        private DateTime lastSent = DateTime.MinValue;
        private readonly List<bool> history = new List<bool>();
        private int? rtt;
        private string state = "idle";       // idle | good | slow | bad | down
        private string statusText = Loc.T("MENUNGGU", "WAITING");
        private int lossPct;
        private int failStreak;

        private Icon currentIcon;
        private string iconState = "";

        private bool dragging;
        private Point dragStart;

        public WidgetApp(string hostArg, EventWaitHandle showEvent)
        {
            this.showEvent = showEvent;

            object saved = Json.TryReadFile(widgetFile);
            string sh = Json.GetString(saved, "host");
            if (!string.IsNullOrEmpty(sh))
            {
                host = sh;
                label = Json.GetString(saved, "label") ?? sh;
            }
            string sz = Json.GetString(saved, "size");
            if (sz == "small" || sz == "large") widgetSize = sz;
            if (!string.IsNullOrEmpty(hostArg)) { host = hostArg; label = hostArg; }

            BuildPanel();

            tray.ContextMenuStrip = new ContextMenuStrip();
            tray.ContextMenuStrip.Opening += delegate { BuildMenu(); };
            tray.MouseClick += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) TogglePanel();
            };

            UpdateUi();
            tray.Visible = true;
            ShowPanel();

            timer.Interval = 250;
            timer.Tick += delegate { OnTick(); };
            timer.Start();

            // Sengaja tanpa balon notifikasi (ShowBalloonTip): Windows memutar suara notifikasi untuk balon.
        }

        // ------------------------------------------------------------------ panel kecil
        private void BuildPanel()
        {
            panel.FormBorderStyle = FormBorderStyle.None;
            panel.StartPosition = FormStartPosition.Manual;
            panel.ShowInTaskbar = false;
            panel.TopMost = true;
            ApplySizeToPanelSize();
            panel.BackColor = ColorTranslator.FromHtml("#181B21");
            panel.Font = Ui.Font(9f, FontStyle.Regular);
            panel.Icon = AppIcon.Get();

            bar.Dock = DockStyle.Left;
            bar.Width = Ui.S(6);
            bar.BackColor = Theme.DotIdle;

            lblHost.Location = new Point(Ui.S(16), Ui.S(8));
            lblHost.Size = new Size(Ui.S(190), Ui.S(20));
            lblHost.ForeColor = Theme.ConText;
            lblHost.Font = Ui.Font(9.5f, FontStyle.Bold);
            lblHost.Cursor = Cursors.Hand;
            lblHost.Click += delegate
            {
                string h = AskHost();
                if (h != null) SetTarget(h, null);
            };

            lblClose.Text = "\u00D7";
            lblClose.Location = new Point(Ui.S(222), Ui.S(4));
            lblClose.Size = new Size(Ui.S(20), Ui.S(22));
            lblClose.ForeColor = Theme.ConMuted;
            lblClose.Font = Ui.Font(12f, FontStyle.Regular);
            lblClose.Cursor = Cursors.Hand;
            lblClose.Click += delegate { panel.Hide(); };

            lblMs.Location = new Point(Ui.S(16), Ui.S(30));
            lblMs.Size = new Size(Ui.S(120), Ui.S(36));
            lblMs.ForeColor = Color.White;
            lblMs.Font = Ui.Font(16f, FontStyle.Bold);

            lblStatus.Location = new Point(Ui.S(130), Ui.S(36));
            lblStatus.Size = new Size(Ui.S(110), Ui.S(20));
            lblStatus.TextAlign = ContentAlignment.MiddleRight;
            lblStatus.Font = Ui.Font(9.5f, FontStyle.Bold);

            lblLoss.Location = new Point(Ui.S(130), Ui.S(56));
            lblLoss.Size = new Size(Ui.S(110), Ui.S(18));
            lblLoss.TextAlign = ContentAlignment.MiddleRight;
            lblLoss.ForeColor = Theme.ConMuted;
            lblLoss.Font = Ui.Font(8f, FontStyle.Regular);

            panel.Controls.Add(lblHost);
            panel.Controls.Add(lblClose);
            panel.Controls.Add(lblMs);
            panel.Controls.Add(lblStatus);
            panel.Controls.Add(lblLoss);
            panel.Controls.Add(bar);

            // Seret panel dengan menahan klik kiri di area kosong.
            MouseEventHandler down = delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) { dragging = true; dragStart = Cursor.Position; }
            };
            MouseEventHandler move = delegate
            {
                if (!dragging) return;
                Point p = Cursor.Position;
                panel.Left += p.X - dragStart.X;
                panel.Top += p.Y - dragStart.Y;
                dragStart = p;
            };
            MouseEventHandler up = delegate { dragging = false; };
            foreach (Control c in new Control[] { panel, lblMs, lblStatus, lblLoss, bar })
            {
                c.MouseDown += down; c.MouseMove += move; c.MouseUp += up;
            }
        }

        private void ShowPanel()
        {
            if (!placed)
            {
                Rectangle wa = Screen.PrimaryScreen.WorkingArea;
                panel.Location = new Point(wa.Right - panel.Width - Ui.S(12), wa.Bottom - panel.Height - Ui.S(12));
                placed = true;
            }
            panel.Show();
            panel.TopMost = true;
        }

        private void TogglePanel()
        {
            if (panel.Visible) panel.Hide(); else ShowPanel();
        }

        // ------------------------------------------------------------------ target
        private string AskHost()
        {
            using (Form dlg = new Form())
            {
                dlg.Text = Loc.T("Target widget", "Widget target");
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.StartPosition = FormStartPosition.CenterScreen;
                dlg.MaximizeBox = false; dlg.MinimizeBox = false; dlg.ShowInTaskbar = false;
                dlg.TopMost = true;
                dlg.Icon = AppIcon.Get();
                dlg.ClientSize = new Size(Ui.S(300), Ui.S(100));
                Label l = new Label();
                l.Text = Loc.T("Domain atau IP yang dipantau:", "Domain or IP to monitor:");
                l.SetBounds(Ui.S(12), Ui.S(10), Ui.S(276), Ui.S(18));
                TextBox t = new TextBox();
                t.Text = host;
                t.SetBounds(Ui.S(12), Ui.S(32), Ui.S(276), Ui.S(24));
                Button ok = new Button();
                ok.Text = "OK"; ok.DialogResult = DialogResult.OK;
                ok.SetBounds(Ui.S(132), Ui.S(66), Ui.S(75), Ui.S(26));
                Button cancel = new Button();
                cancel.Text = Loc.T("Batal", "Cancel"); cancel.DialogResult = DialogResult.Cancel;
                cancel.SetBounds(Ui.S(213), Ui.S(66), Ui.S(75), Ui.S(26));
                dlg.Controls.AddRange(new Control[] { l, t, ok, cancel });
                dlg.AcceptButton = ok; dlg.CancelButton = cancel;
                if (dlg.ShowDialog() == DialogResult.OK)
                {
                    string h = CleanHost(t.Text);
                    if (h.Length > 0) return h;
                }
            }
            return null;
        }

        private static string CleanHost(string raw)
        {
            string h = (raw ?? "").Trim();
            if (System.Text.RegularExpressions.Regex.IsMatch(h, "^[a-zA-Z][a-zA-Z0-9+.-]*://"))
            {
                try { h = new Uri(h).Host; } catch { }
            }
            return h.TrimEnd(new char[] { '/' }).Trim();
        }

        private void SetTarget(string newHost, string newLabel)
        {
            string h = CleanHost(newHost);
            if (h.Length == 0) return;
            host = h;
            label = string.IsNullOrEmpty(newLabel) ? h : newLabel;
            ResetStats();
            SaveWidgetSettings();
            UpdateUi();
        }

        private void SaveWidgetSettings()
        {
            Json.TryWriteFile(widgetFile, "{\r\n    \"host\":  " + Json.Quote(host) + ",\r\n    \"label\":  " + Json.Quote(label) + ",\r\n    \"size\":  " + Json.Quote(widgetSize) + "\r\n}");
        }

        private void SetWidgetSize(string size)
        {
            widgetSize = size;
            ApplySizeToPanelSize();
            SaveWidgetSettings();
        }

        private void ApplySizeToPanelSize()
        {
            int w = 246, h = 82;
            switch (widgetSize)
            {
                case "small": w = 180; h = 70; break;
                case "large": w = 320; h = 100; break;
            }
            panel.ClientSize = new Size(Ui.S(w), Ui.S(h));
        }

        private List<Target> LoadTargets()
        {
            List<Target> list = new List<Target>();
            List<object> data = Json.TryReadFile(targetsFile) as List<object>;
            if (data != null)
            {
                foreach (object o in data)
                {
                    string h = Json.GetString(o, "host");
                    if (string.IsNullOrEmpty(h)) continue;
                    string n = Json.GetString(o, "name");
                    list.Add(new Target(string.IsNullOrEmpty(n) ? h : n, h));
                }
            }
            if (list.Count == 0)
            {
                list.Add(new Target("Google DNS", "8.8.8.8"));
                list.Add(new Target("Cloudflare DNS", "1.1.1.1"));
                list.Add(new Target("Google", "www.google.com"));
            }
            return list;
        }

        // ------------------------------------------------------------------ menu tray
        private void BuildMenu()
        {
            ContextMenuStrip m = tray.ContextMenuStrip;
            m.Items.Clear();
            foreach (Target t in LoadTargets())
            {
                Target tt = t;
                ToolStripMenuItem item = new ToolStripMenuItem(t.Name + "  (" + t.Host + ")");
                item.Checked = string.Equals(t.Host, host, StringComparison.OrdinalIgnoreCase);
                item.Click += delegate { SetTarget(tt.Host, tt.Name); };
                m.Items.Add(item);
            }
            m.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem custom = new ToolStripMenuItem(Loc.T("Target sendiri...", "Custom target..."));
            custom.Click += delegate { string h = AskHost(); if (h != null) SetTarget(h, null); };
            m.Items.Add(custom);

            ToolStripMenuItem toggle = new ToolStripMenuItem(running ? Loc.T("Hentikan monitor", "Stop monitor") : Loc.T("Mulai monitor", "Start monitor"));
            toggle.Click += delegate
            {
                running = !running;
                if (running) ResetStats();
                UpdateUi();
            };
            m.Items.Add(toggle);

            ToolStripMenuItem pnl = new ToolStripMenuItem(panel.Visible ? Loc.T("Sembunyikan panel", "Hide panel") : Loc.T("Tampilkan panel", "Show panel"));
            pnl.Click += delegate { TogglePanel(); };
            m.Items.Add(pnl);

            ToolStripMenuItem sizeMenu = new ToolStripMenuItem(Loc.T("Ukuran widget", "Widget size"));
            foreach (string sz in new[] { "small", "medium", "large" })
            {
                string s = sz;
                ToolStripMenuItem item = new ToolStripMenuItem(char.ToUpper(s[0]) + s.Substring(1));
                item.Checked = (widgetSize == s);
                item.Click += delegate { SetWidgetSize(s); };
                sizeMenu.DropDownItems.Add(item);
            }
            m.Items.Add(sizeMenu);

            m.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem open = new ToolStripMenuItem(Loc.T("Buka aplikasi OnlyPing", "Open OnlyPing"));
            open.Click += delegate
            {
                try
                {
                    ProcessStartInfo psi = new ProcessStartInfo(Application.ExecutablePath);
                    psi.WorkingDirectory = AppPaths.Dir;
                    psi.UseShellExecute = false;
                    Process.Start(psi);
                }
                catch { }
            };
            m.Items.Add(open);

            ToolStripMenuItem exit = new ToolStripMenuItem(Loc.T("Keluar OnlyPing", "Exit OnlyPing"));
            exit.Click += delegate { ExitThread(); };
            m.Items.Add(exit);
        }

        // ------------------------------------------------------------------ status ping
        private void ResetStats()
        {
            history.Clear();
            rtt = null;
            failStreak = 0;
            lossPct = 0;
            state = "idle";
            statusText = Loc.T("MENUNGGU", "WAITING");
            task = null;
            lastSent = DateTime.MinValue;   // ping pertama segera, bukan menunggu interval
        }

        private void AddSample(bool ok, long ms)
        {
            history.Add(ok);
            while (history.Count > 20) history.RemoveAt(0);
            int lost = 0;
            foreach (bool v in history) if (!v) lost++;
            lossPct = (int)Math.Round(100.0 * lost / history.Count);

            if (ok)
            {
                failStreak = 0;
                rtt = (int)ms;
                if (rtt <= 100) { state = "good"; statusText = Loc.T("BAGUS", "GOOD"); }
                else if (rtt <= 250) { state = "slow"; statusText = Loc.T("LAMBAT", "SLOW"); }
                else { state = "bad"; statusText = Loc.T("BURUK", "BAD"); }
                // Ping bagus tetapi sering hilang = tidak stabil.
                if (lossPct >= 10 && state == "good") { state = "slow"; statusText = Loc.T("LAMBAT", "SLOW"); }
                if (lossPct >= 30) { state = "bad"; statusText = Loc.T("BURUK", "BAD"); }
            }
            else
            {
                failStreak++;
                rtt = null;
                if (failStreak >= 3) { state = "down"; statusText = Loc.T("TERPUTUS", "OFFLINE"); }
                else { state = "bad"; statusText = Loc.T("BURUK", "BAD"); }
            }
        }

        private void OnTick()
        {
            try
            {
                if (showEvent != null && showEvent.WaitOne(0)) ShowPanel();
                if (!running) return;

                if (task != null)
                {
                    if (task.IsCompleted)
                    {
                        Task<ProbeResult> t = task;
                        task = null;
                        bool ok = false; long ms = 0;
                        if (!t.IsFaulted && !t.IsCanceled)
                        {
                            ProbeResult r = t.Result;
                            if (r.Ok) { ok = true; ms = r.Rtt; }
                        }
                        AddSample(ok, ms);
                        UpdateUi();
                    }
                }
                else if ((DateTime.Now - lastSent).TotalMilliseconds >= IntervalMs)
                {
                    lastSent = DateTime.Now;
                    try { task = PingProbe.Start(host, TimeoutMs); }
                    catch { task = null; AddSample(false, 0); UpdateUi(); }
                }
            }
            catch { }
        }

        // ------------------------------------------------------------------ tampilan
        private static Color StateColor(string s)
        {
            switch (s)
            {
                case "good": return Theme.DotRun;
                case "slow": return ColorTranslator.FromHtml("#EAB308");
                case "bad":
                case "down": return Theme.DotErr;
                default: return ColorTranslator.FromHtml("#9CA3AF");
            }
        }

        private void UpdateUi()
        {
            string st = running ? state : "idle";
            Color color = StateColor(st);

            bar.BackColor = color;
            lblHost.Text = string.Equals(label, host, StringComparison.OrdinalIgnoreCase) ? host : label + "  \u00B7  " + host;
            if (!running)
            {
                lblMs.Text = "--";
                lblStatus.Text = Loc.T("BERHENTI", "STOPPED");
                lblLoss.Text = Loc.T("monitor dihentikan", "monitor stopped");
            }
            else
            {
                lblMs.Text = rtt.HasValue ? (rtt.Value + " ms") : "-- ms";
                lblStatus.Text = statusText;
                lblLoss.Text = Loc.T("hilang ", "loss ") + lossPct + "%";
            }
            lblStatus.ForeColor = color;

            SetTrayIcon(st);

            // Tooltip tray maksimal 63 karakter.
            string tip = "Ping " + host + " - " + lblStatus.Text;
            if (running && rtt.HasValue) tip += " " + rtt.Value + " ms";
            if (running) tip += ", loss " + lossPct + "%";
            if (tip.Length > 63) tip = tip.Substring(0, 63);
            tray.Text = tip;
        }

        private void SetTrayIcon(string st)
        {
            if (iconState == st) return;
            int size = Math.Max(16, Ui.S(16));
            using (Bitmap bmp = new Bitmap(size, size))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    int m = Math.Max(1, size / 16);
                    using (SolidBrush b = new SolidBrush(StateColor(st)))
                        g.FillEllipse(b, m, m, size - 2 * m - 1, size - 2 * m - 1);
                    using (Pen p = new Pen(Color.FromArgb(70, 0, 0, 0), 1))
                        g.DrawEllipse(p, m, m, size - 2 * m - 1, size - 2 * m - 1);
                }
                IntPtr h = bmp.GetHicon();
                Icon fresh = Icon.FromHandle(h);
                tray.Icon = fresh;
                Icon old = currentIcon;
                currentIcon = fresh;
                if (old != null)
                {
                    try { Ui.DestroyIcon(old.Handle); } catch { }
                }
            }
            iconState = st;
        }

        protected override void ExitThreadCore()
        {
            try
            {
                timer.Stop();
                tray.Visible = false;
                tray.Dispose();
                panel.Dispose();
            }
            catch { }
            base.ExitThreadCore();
        }
    }
}
