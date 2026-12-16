using System;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Drawing;
using System.Net.NetworkInformation;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace OnlyPing
{
    internal enum LineKind { Info, Ok, Err, Warn, Head, Muted }

    // Satu tab ping: mesin ping + konsol + statistik.
    internal sealed class Session : IDisposable
    {
        private const int TimeoutMs = 2000;
        private const int MaxLines = 500;

        public readonly string Key;
        public readonly string Host;
        public string Label;
        public readonly TabHeader Header;
        public readonly Panel View;
        public readonly RichTextBox Output;
        public readonly StatsStrip Stats;
        public string ViewMode = "text";   // text | chart

        private readonly Action<string> connChanged;
        private Task<ProbeResult> task;
        private DateTime sentAt = DateTime.MinValue;
        private string phase = "idle";   // idle | run | rest
        private int roundRemaining;
        private DateTime waitUntil = DateTime.MinValue;
        private int packets = 4;
        private bool continuous;
        private int sent, recv;
        private readonly List<int> times = new List<int>();
        private Font fontReg;
        private Font fontBold;
        private Panel chartHost;
        private Panel consoleHost;
        private ChartPanel chart;

        // Isi konsol disimpan sebagai daftar baris (bukan hanya teks di RichTextBox), supaya seluruh
        // tampilan bisa digambar ulang saat ukuran panel berubah: font menyesuaikan lebar, dan di panel
        // yang sangat sempit dipakai format baris ringkas agar satu balasan tetap satu baris.
        private struct Entry { public string Full; public string Compact; public LineKind Kind; }
        private readonly List<Entry> entries = new List<Entry>();
        private bool compact;                 // format ringkas sedang aktif
        private float maxPt = 10.5f;          // batas atas ukuran font (normal 10,5 / mini 12)
        private float curPt = 10.5f;          // ukuran font yang sedang dipakai
        private int fitWidth;                 // lebar teks yang tersedia (px); 0 = belum diketahui
        private int longestFull = 58;         // panjang baris balasan terpanjang (karakter), format penuh
        private int longestCompact = 32;      // idem, format ringkas
        private const float MinPt = 7f;
        private static float calib = 1f;      // rasio lebar teks nyata di RichTextBox / hasil ukur TextRenderer
        private static bool calibrated;

        public Session(string label, string host, Action<string> connChanged, bool mini)
        {
            Label = label;
            Host = host;
            Key = host.ToLowerInvariant();
            this.connChanged = connChanged;

            Header = new TabHeader(label, host);
            Header.ShowHost = !mini;

            Output = new RichTextBox();
            Output.ReadOnly = true;
            Output.BorderStyle = BorderStyle.None;
            Output.BackColor = Theme.ConBg;
            Output.ForeColor = Theme.ConText;
            ApplyFonts(mini);
            Output.HideSelection = false;
            Output.DetectUrls = false;
            Output.WordWrap = true;
            Output.ScrollBars = RichTextBoxScrollBars.Vertical;
            Output.Dock = DockStyle.Fill;
            Output.TabStop = false;

            consoleHost = new Panel();
            consoleHost.Dock = DockStyle.Fill;
            consoleHost.BackColor = Theme.ConBg;
            consoleHost.Padding = new Padding(Ui.S(12), Ui.S(10), Ui.S(8), Ui.S(6));
            consoleHost.Controls.Add(Output);

            Stats = new StatsStrip();
            Stats.Dock = DockStyle.Bottom;
            Stats.Visible = !mini;

            chart = new ChartPanel();
            chart.Dock = DockStyle.Fill;
            chartHost = new Panel();
            chartHost.Dock = DockStyle.Fill;
            chartHost.BackColor = Theme.ConBg;
            chartHost.Controls.Add(chart);
            chartHost.Visible = false;

            View = new Panel();
            View.Dock = DockStyle.Fill;
            View.BackColor = Theme.ConBg;
            View.Visible = false;
            View.Controls.Add(chartHost);
            View.Controls.Add(consoleHost);
            View.Controls.Add(Stats);

            ContextMenuStrip cm = new ContextMenuStrip();
            ToolStripMenuItem miCopy = new ToolStripMenuItem(Loc.T("Salin semua", "Copy all"));
            miCopy.Click += delegate
            {
                try { if (Output.TextLength > 0) Clipboard.SetText(Output.Text); } catch { }
            };
            ToolStripMenuItem miClear = new ToolStripMenuItem(Loc.T("Bersihkan", "Clear"));
            miClear.Click += delegate { ClearOutput(); entries.Clear(); };
            ToolStripMenuItem miRestart = new ToolStripMenuItem(Loc.T("Ulangi ping", "Restart ping"));
            miRestart.Click += delegate { Start(packets, continuous); };
            ToolStripMenuItem miStop = new ToolStripMenuItem(Loc.T("Hentikan", "Stop"));
            miStop.Click += delegate { Stop(DotState.Idle); };
            cm.Items.Add(miCopy);
            cm.Items.Add(miClear);
            cm.Items.Add(new ToolStripSeparator());
            cm.Items.Add(miRestart);
            cm.Items.Add(miStop);
            Output.ContextMenuStrip = cm;

            UpdateStats();
        }

        public bool IsRunning { get { return phase != "idle"; } }
        public int Sent { get { return sent; } }
        public int Received { get { return recv; } }

        // Kotak hasil ping bersifat read-only. Mengubah teks (tulis, pangkas, bersihkan) secara programatis
        // pada RichTextBox read-only bisa memicu bip bawaan Windows. Jadi read-only dilepas hanya selama
        // perubahan programatis (lewat EM_SETREADONLY, tanpa menyentuh properti), lalu dipasang lagi.
        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        private const int EM_SETREADONLY = 0x00CF;
        private const int WM_SETREDRAW = 0x000B;

        private void RawReadOnly(bool on)
        {
            try
            {
                if (Output.IsHandleCreated)
                    SendMessage(Output.Handle, EM_SETREADONLY, on ? (IntPtr)1 : IntPtr.Zero, IntPtr.Zero);
            }
            catch { }
        }

        private void SetRedraw(bool on)
        {
            try
            {
                if (Output.IsHandleCreated)
                    SendMessage(Output.Handle, WM_SETREDRAW, on ? (IntPtr)1 : IntPtr.Zero, IntPtr.Zero);
            }
            catch { }
        }

        private void ClearOutput()
        {
            RawReadOnly(false);
            try { Output.Clear(); }
            finally { RawReadOnly(true); }
        }

        // ------------------------------------------------------------------ font & ukuran
        private void SetFonts(float pt)
        {
            Font r = new Font("Consolas", pt, FontStyle.Regular, GraphicsUnit.Point);
            Font b = new Font(r, FontStyle.Bold);
            Font oldR = fontReg, oldB = fontBold;
            fontReg = r;
            fontBold = b;
            curPt = pt;
            if (oldR != null) oldR.Dispose();
            if (oldB != null) oldB.Dispose();
        }

        // Lebar (px) satu baris contoh pada ukuran font tertentu, dengan koreksi kalibrasi dan margin aman 3%.
        // Diukur per ukuran (bukan dihitung linear) karena GDI membulatkan lebar karakter ke piksel utuh.
        private float WidthOf(string sample, float pt)
        {
            try
            {
                using (Font f = new Font("Consolas", pt, FontStyle.Regular, GraphicsUnit.Point))
                {
                    Size sz = TextRenderer.MeasureText(sample, f, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding);
                    return sz.Width * calib * 1.03f;
                }
            }
            catch { return sample.Length * pt * 0.8f; }
        }

        // Ukuran terbesar (langkah 0,5 pt) antara minP..maxP yang membuat sample muat; null jika tak ada yang muat.
        private float? BestPt(string sample, float maxP, float minP)
        {
            for (float pt = maxP; pt >= minP - 0.001f; pt -= 0.5f)
                if (WidthOf(sample, pt) <= fitWidth) return pt;
            return null;
        }

        // Membandingkan lebar nyata di RichTextBox dengan hasil ukur TextRenderer (sekali, pada baris pertama).
        private void Calibrate(string text, int startIndex)
        {
            if (calibrated || !Output.IsHandleCreated) return;
            try
            {
                int n = Math.Min(text.Length, 16);
                if (n < 8) return;
                Point p0 = Output.GetPositionFromCharIndex(startIndex);
                Point p1 = Output.GetPositionFromCharIndex(startIndex + n);
                if (p0.Y != p1.Y || p1.X <= p0.X) return;
                float actual = (p1.X - p0.X) / (float)n;
                using (Font f = new Font("Consolas", curPt, FontStyle.Regular, GraphicsUnit.Point))
                {
                    string part = text.Substring(0, n);
                    float est = TextRenderer.MeasureText(part, f, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding).Width / (float)n;
                    if (est > 1f)
                    {
                        float r = actual / est;
                        if (r > 0.8f && r < 1.5f) calib = r;
                    }
                }
                calibrated = true;
            }
            catch { }
        }

        private void ApplyFonts(bool mini)
        {
            maxPt = mini ? 12f : 10.5f;
            if (fitWidth > 0) return;   // MainForm memanggil FitToWidth() sesudahnya
            float pt = mini ? 9.5f : 10.5f;
            if (entries.Count == 0) { SetFonts(pt); Output.Font = fontReg; }
            else Rerender(pt);
        }

        // Dipanggil MainForm saat lebar panel berubah atau layout berganti.
        // availWidth = lebar area teks yang benar-benar tersedia (px).
        public void FitToWidth(int availWidth)
        {
            if (availWidth < Ui.S(60)) return;
            fitWidth = availWidth;
            ApplyFit();
        }

        private void ApplyFit()
        {
            if (fitWidth <= 0) return;
            // Histeresis: pindah ke format ringkas bila format penuh tak muat di 8,5 pt;
            // kembali ke format penuh baru bila muat di 9,3 pt (supaya tidak bolak-balik di ambang).
            float fullMin = compact ? 9.3f : 8.5f;
            string sampleFull = new string('0', Math.Max(longestFull, 40));
            float? ptFull = BestPt(sampleFull, maxPt, fullMin);
            bool wantCompact = !ptFull.HasValue;
            float pt;
            if (!wantCompact) pt = ptFull.Value;
            else
            {
                string sampleCompact = new string('0', Math.Max(longestCompact, 24));
                float? ptC = BestPt(sampleCompact, maxPt, MinPt);
                pt = ptC.HasValue ? ptC.Value : MinPt;
            }
            if (wantCompact == compact && Math.Abs(pt - curPt) < 0.01f && Output.Font != null) return;
            compact = wantCompact;
            Rerender(pt);
        }

        // Menggambar ulang seluruh isi konsol dari daftar baris dengan font/format yang sekarang.
        private void Rerender(float pt)
        {
            RawReadOnly(false);
            SetRedraw(false);
            try
            {
                Output.Clear();
                SetFonts(pt);
                Output.Font = fontReg;   // aman: kotak sudah kosong, jadi tidak ada warna yang ikut ter-reset
                foreach (Entry e in entries) AppendEntry(e);
                Output.SelectionStart = Output.TextLength;
                Output.ScrollToCaret();
            }
            finally
            {
                SetRedraw(true);
                RawReadOnly(true);
                Output.Invalidate();
            }
        }

        private int AppendEntry(Entry e)
        {
            Color c = Theme.ConText;
            bool bold = false;
            switch (e.Kind)
            {
                case LineKind.Ok: c = Theme.ConOk; break;
                case LineKind.Err: c = Theme.ConErr; break;
                case LineKind.Warn: c = Theme.ConWarn; break;
                case LineKind.Head: c = Theme.ConAccent; bold = true; break;
                case LineKind.Muted: c = Theme.ConMuted; break;
            }
            int start = Output.TextLength;
            Output.SelectionStart = start;
            Output.SelectionLength = 0;
            Output.SelectionColor = c;
            Output.SelectionFont = bold ? fontBold : fontReg;
            Output.AppendText((compact ? e.Compact : e.Full) + "\n");
            return start;
        }

        public void SetMini(bool mini)
        {
            ApplyFonts(mini);
            Header.ShowHost = !mini;
            Stats.Visible = !mini;
        }

        public void SetStatColumns(int cols) { Stats.Columns = cols; }

        public void Reset(string label)
        {
            if (!string.IsNullOrEmpty(label) && label.Trim().Length > 0)
            {
                Label = label;
                Header.Label = label;
            }
            sent = 0; recv = 0; times.Clear();
            task = null; phase = "idle"; roundRemaining = 0; waitUntil = DateTime.MinValue;
            ClearOutput();
            entries.Clear();
            UpdateStats();
            SetDot(DotState.Idle);
        }

        public void Start(int packetCount, bool repeatForever)
        {
            packets = packetCount < 1 ? 4 : packetCount;
            continuous = repeatForever;
            phase = "run";
            roundRemaining = packets;
            SetDot(DotState.Run);
            Write(Stamp() + "  Ping " + Host + " (" + (continuous ? Loc.T("terus-menerus", "continuous") : packets + Loc.T(" paket", " packets")) + "):",
                Stamp() + "  Ping " + Host + " (" + (continuous ? Loc.T("terus", "cont.") : packets + "x") + "):", LineKind.Head);
            SendPacket();
        }

        public void Stop(DotState dot)
        {
            task = null;
            phase = "idle";
            UpdateStats();
            SetDot(dot);
        }

        // Dipanggil timer UI tiap ~40 ms.
        public void Step(DateTime utcNow)
        {
            if (phase == "rest")
            {
                if (utcNow >= waitUntil)
                {
                    phase = "run";
                    SetDot(DotState.Run);
                    SendPacket();
                }
                return;
            }
            if (phase != "run") return;
            Task<ProbeResult> t = task;
            if (t == null || !t.IsCompleted) return;
            task = null;

            ProbeResult r;
            if (t.IsFaulted || t.IsCanceled)
            {
                r = new ProbeResult();
                r.Error = (Exception)t.Exception ?? new OperationCanceledException();
            }
            else
            {
                r = t.Result;
            }

            if (r.Error != null)
            {
                string gagal = Stamp() + Loc.T("  Gagal: ", "  Failed: ") + PingProbe.Describe(r.Error) + ".";
                Write(gagal, gagal, LineKind.Err);
                connChanged("bad");
                UpdateStats();
                // Mode "Ulang terus" tetap mencoba lagi (jaringan bisa pulih), seperti ping -t.
                if (continuous) { ScheduleNext(); return; }
                Stop(DotState.Err);
                return;
            }

            IPStatus status = r.Status;
            if (status == IPStatus.Success)
            {
                recv++;
                times.Add((int)r.Rtt);
                if (times.Count > 2000) times.RemoveRange(0, 1000);
                string ttl = r.Ttl >= 0 ? r.Ttl.ToString() : "-";
                Write(Stamp() + Loc.T("  Balasan dari ", "  Reply from ") + r.Address + Loc.T(": byte=32 waktu=", ": bytes=32 time=") + r.Rtt + "ms TTL=" + ttl,
                    Stamp() + "  " + r.Address + "  " + r.Rtt + "ms  TTL=" + ttl, LineKind.Ok);
                connChanged("ok");
            }
            else if (status == IPStatus.TimedOut)
            {
                Write(Stamp() + Loc.T("  Permintaan habis waktu (timeout).", "  Request timed out."), Stamp() + "  Timeout", LineKind.Err);
                connChanged("bad");
            }
            else if (status == IPStatus.DestinationHostUnreachable || status == IPStatus.DestinationNetworkUnreachable)
            {
                Write(Stamp() + Loc.T("  Tujuan tidak dapat dijangkau.", "  Destination unreachable."), Stamp() + Loc.T("  Tak terjangkau", "  Unreachable"), LineKind.Err);
                connChanged("bad");
            }
            else
            {
                string st = Stamp() + "  Status: " + status;
                Write(st, st, LineKind.Warn);
                connChanged("bad");
            }

            UpdateStats();

            if (continuous) ScheduleNext();
            else if (roundRemaining > 0) SendPacket();
            else CompleteRound();
        }

        // Mode "Ulang terus": satu paket per detik (jeda dihitung dari waktu kirim), seperti ping -t.
        private void ScheduleNext()
        {
            DateTime due = sentAt.AddSeconds(1);
            DateTime now = DateTime.UtcNow;
            waitUntil = due > now ? due : now;
            phase = "rest";
            SetDot(DotState.Rest);
        }

        private void SendPacket()
        {
            task = PingProbe.Start(Host, TimeoutMs);
            sentAt = DateTime.UtcNow;
            if (roundRemaining > 0) roundRemaining--;
            sent++;
            UpdateStats();
        }

        private void CompleteRound()
        {
            int lost = sent - recv;
            int pct = sent > 0 ? (int)Math.Round(100.0 * lost / sent) : 0;
            string rtt = "-";
            if (times.Count > 0)
                rtt = "min=" + Min() + Loc.T(" ms, rata2=", " ms, avg=") + Avg() + Loc.T(" ms, maks=", " ms, max=") + Max() + " ms";
            string ringkas = Stamp() + Loc.T("  Ringkasan: ", "  Summary: ") + recv + "/" + sent + Loc.T(" ok, hilang ", " ok, loss ") + pct + "%" +
                (times.Count > 0 ? ", " + Min() + "/" + Avg() + "/" + Max() + "ms" : "");
            Write(Stamp() + Loc.T("  Ringkasan ", "  Summary ") + Host + Loc.T(": terkirim=", ": sent=") + sent + Loc.T(", diterima=", ", received=") + recv + Loc.T(", hilang=", ", lost=") + lost + " (" + pct + "%), " + rtt,
                ringkas, LineKind.Muted);
            Stop(lost > 0 ? DotState.Err : DotState.Run);
        }

        private int Min() { int m = int.MaxValue; foreach (int v in times) if (v < m) m = v; return m; }
        private int Max() { int m = int.MinValue; foreach (int v in times) if (v > m) m = v; return m; }
        private int Avg() { long s = 0; foreach (int v in times) s += v; return (int)Math.Round((double)s / times.Count); }

        private void UpdateStats()
        {
            string loss = "0%";
            bool red = false;
            if (sent > 0)
            {
                int pct = (int)Math.Round(100.0 * (sent - recv) / sent);
                loss = pct + "%";
                red = pct > 0;
            }
            string rtt = times.Count > 0 ? (Min() + " / " + Avg() + " / " + Max() + " ms") : "-";
            Stats.SetValues(sent.ToString(), recv.ToString(), loss, red, rtt);
            if (ViewMode == "chart") chart.SetData(times, sent, recv);
        }

        private void SetDot(DotState s) { Header.Dot = s; }

        private static string Stamp() { return DateTime.Now.ToString("HH:mm:ss"); }

        // full = format lengkap, compact = format ringkas untuk panel sempit.
        public void Write(string full, string compactText, LineKind kind)
        {
            Entry e = new Entry();
            e.Full = full;
            e.Compact = compactText;
            e.Kind = kind;
            entries.Add(e);

            bool refit = false;
            if (kind == LineKind.Ok)
            {
                if (full.Length > longestFull) { longestFull = full.Length; refit = true; }
                if (compactText.Length > longestCompact) { longestCompact = compactText.Length; refit = true; }
            }

            RawReadOnly(false);
            try
            {
                int start = AppendEntry(e);
                if (!calibrated && kind == LineKind.Ok)
                {
                    Calibrate(compact ? e.Compact : e.Full, start);
                    if (calibrated) refit = true;
                }
                if (entries.Count > MaxLines + 50)
                {
                    // hitung persis dari daftar baris (tidak bergantung pada pembungkusan visual)
                    int cut = 0;
                    for (int i = 0; i < 50; i++)
                        cut += (compact ? entries[i].Compact.Length : entries[i].Full.Length) + 1;
                    entries.RemoveRange(0, 50);
                    if (cut > 0 && cut <= Output.TextLength)
                    {
                        Output.Select(0, cut);
                        Output.SelectedText = "";
                    }
                }
                Output.SelectionStart = Output.TextLength;
                Output.ScrollToCaret();
            }
            finally { RawReadOnly(true); }

            if (refit) ApplyFit();   // baris yang lebih panjang dari biasanya: sesuaikan lagi
        }

        public void ToggleViewMode()
        {
            ViewMode = (ViewMode == "text") ? "chart" : "text";
            consoleHost.Visible = (ViewMode == "text");
            chartHost.Visible = (ViewMode == "chart");
            if (ViewMode == "chart") chart.SetData(times, sent, recv);
        }

        public void Dispose()
        {
            task = null;
            phase = "idle";
            fontReg.Dispose();
            fontBold.Dispose();
            Header.Dispose();
            View.Dispose();
        }
    }
}
