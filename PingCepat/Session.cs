using System;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Drawing;
using System.Net.NetworkInformation;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PingCepat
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

        private readonly Action<string> connChanged;
        private Task<ProbeResult> task;
        private DateTime sentAt = DateTime.MinValue;
        private int lineCount;
        private string phase = "idle";   // idle | run | rest
        private int roundRemaining;
        private DateTime waitUntil = DateTime.MinValue;
        private int packets = 4;
        private bool continuous;
        private int sent, recv;
        private readonly List<int> times = new List<int>();
        private Font fontReg;
        private Font fontBold;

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

            Panel consoleHost = new Panel();
            consoleHost.Dock = DockStyle.Fill;
            consoleHost.BackColor = Theme.ConBg;
            consoleHost.Padding = new Padding(Ui.S(12), Ui.S(10), Ui.S(8), Ui.S(6));
            consoleHost.Controls.Add(Output);

            Stats = new StatsStrip();
            Stats.Dock = DockStyle.Bottom;
            Stats.Visible = !mini;

            View = new Panel();
            View.Dock = DockStyle.Fill;
            View.BackColor = Theme.ConBg;
            View.Visible = false;
            View.Controls.Add(consoleHost);
            View.Controls.Add(Stats);

            ContextMenuStrip cm = new ContextMenuStrip();
            ToolStripMenuItem miCopy = new ToolStripMenuItem("Salin semua");
            miCopy.Click += delegate
            {
                try { if (Output.TextLength > 0) Clipboard.SetText(Output.Text); } catch { }
            };
            ToolStripMenuItem miClear = new ToolStripMenuItem("Bersihkan");
            miClear.Click += delegate { Output.Clear(); lineCount = 0; };
            ToolStripMenuItem miRestart = new ToolStripMenuItem("Ulangi ping");
            miRestart.Click += delegate { Start(packets, continuous); };
            ToolStripMenuItem miStop = new ToolStripMenuItem("Hentikan");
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

        // Font konsol sedikit lebih kecil di layout mini supaya satu baris balasan muat di jendela kecil.
        // PENTING: jangan set RichTextBox.Font saat sudah ada teks. Itu mereset format SELURUH isi
        // (termasuk warna per baris) ke ForeColor bawaan, sehingga hijau/merah berubah jadi putih.
        // Jadi untuk teks yang sudah ada, ubah ukuran saja lewat EM_SETCHARFORMAT (CFM_SIZE) -> warna tetap.
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct CHARFORMAT
        {
            public int cbSize;
            public uint dwMask;
            public uint dwEffects;
            public int yHeight;
            public int yOffset;
            public int crTextColor;
            public byte bCharSet;
            public byte bPitchAndFamily;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string szFaceName;
        }

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, ref CHARFORMAT lParam);

        private const int EM_SETCHARFORMAT = 0x0444;
        private const int SCF_DEFAULT = 0x0000;
        private const int SCF_ALL = 0x0004;
        private const uint CFM_SIZE = 0x80000000;

        private bool ResizeExistingText(float points)
        {
            try
            {
                if (!Output.IsHandleCreated) return false;
                CHARFORMAT cf = new CHARFORMAT();
                cf.cbSize = Marshal.SizeOf(typeof(CHARFORMAT));
                cf.dwMask = CFM_SIZE;
                cf.yHeight = (int)Math.Round(points * 20f);   // twips
                cf.szFaceName = "";
                SendMessage(Output.Handle, EM_SETCHARFORMAT, (IntPtr)SCF_ALL, ref cf);
                SendMessage(Output.Handle, EM_SETCHARFORMAT, (IntPtr)SCF_DEFAULT, ref cf);
                return true;
            }
            catch { return false; }
        }

        private void ApplyFonts(bool mini)
        {
            float pt = mini ? 9.5f : 10.5f;
            Font r = new Font("Consolas", pt, FontStyle.Regular, GraphicsUnit.Point);
            Font b = new Font(r, FontStyle.Bold);
            Font oldR = fontReg, oldB = fontBold;
            fontReg = r;
            fontBold = b;
            if (Output.TextLength == 0)
                Output.Font = r;                       // masih kosong: aman
            else if (ResizeExistingText(pt))
            {
                Output.SelectionStart = Output.TextLength;
                Output.ScrollToCaret();
            }
            if (oldR != null) oldR.Dispose();
            if (oldB != null) oldB.Dispose();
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
            Output.Clear();
            lineCount = 0;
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
            Write(Stamp() + "  Ping " + Host + " (" + (continuous ? "terus-menerus" : packets + " paket") + "):", LineKind.Head);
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
                Write(Stamp() + "  Gagal: " + PingProbe.Describe(r.Error) + ".", LineKind.Err);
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
                Write(Stamp() + "  Balasan dari " + r.Address + ": byte=32 waktu=" + r.Rtt + "ms TTL=" + ttl, LineKind.Ok);
                connChanged("ok");
            }
            else if (status == IPStatus.TimedOut)
            {
                Write(Stamp() + "  Permintaan habis waktu (timeout).", LineKind.Err);
                connChanged("bad");
            }
            else if (status == IPStatus.DestinationHostUnreachable || status == IPStatus.DestinationNetworkUnreachable)
            {
                Write(Stamp() + "  Tujuan tidak dapat dijangkau.", LineKind.Err);
                connChanged("bad");
            }
            else
            {
                Write(Stamp() + "  Status: " + status, LineKind.Warn);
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
                rtt = "min=" + Min() + " ms, rata2=" + Avg() + " ms, maks=" + Max() + " ms";
            Write(Stamp() + "  Ringkasan " + Host + ": terkirim=" + sent + ", diterima=" + recv + ", hilang=" + lost + " (" + pct + "%), " + rtt, LineKind.Muted);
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
        }

        private void SetDot(DotState s) { Header.Dot = s; }

        private static string Stamp() { return DateTime.Now.ToString("HH:mm:ss"); }

        public void Write(string text, LineKind kind)
        {
            Color c = Theme.ConText;
            FontStyle style = FontStyle.Regular;
            switch (kind)
            {
                case LineKind.Ok: c = Theme.ConOk; break;
                case LineKind.Err: c = Theme.ConErr; break;
                case LineKind.Warn: c = Theme.ConWarn; break;
                case LineKind.Head: c = Theme.ConAccent; style = FontStyle.Bold; break;
                case LineKind.Muted: c = Theme.ConMuted; break;
            }
            Output.SelectionStart = Output.TextLength;
            Output.SelectionLength = 0;
            Output.SelectionColor = c;
            Output.SelectionFont = (style == FontStyle.Bold) ? fontBold : fontReg;
            Output.AppendText(text + "\n");
            lineCount++;
            if (lineCount > MaxLines + 50)
            {
                int cut = Output.GetFirstCharIndexFromLine(50);
                if (cut > 0)
                {
                    Output.Select(0, cut);
                    Output.SelectedText = "";
                    lineCount -= 50;
                }
            }
            Output.SelectionStart = Output.TextLength;
            Output.ScrollToCaret();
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
