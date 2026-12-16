using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace OnlyPing
{
    internal sealed class Target
    {
        public string Name;
        public string Host;
        public Target(string name, string host) { Name = name; Host = host; }
    }

    internal sealed class MainForm : Form
    {
        private readonly string dataFile;
        private readonly string settingsFile;

        // bar atas
        private Panel topBar;
        private PictureBox logo;
        private Label lblTitle, lblBadge, lblCredit;
        private ConnPill conn;
        private Button btnFav, btnMode, btnWidget, btnSettings, btnFull;
        private FlowLayoutPanel leftFlow, rightFlow;

        // sidebar
        private Panel sidebar;
        private Label lblFavCount, lblSideEmpty;
        private TextBox txtName, txtHost;
        private Button btnAdd, btnPingNew, btnDel, btnPingSel, btnPingAll, btnStopAll;
        private ComboBox cmbCount;
        private CheckBox chkCont;
        private ListBox lstFav;

        // area tab
        private Panel content, tabArea, viewHost;
        private FlowLayoutPanel tabStrip;
        private Label emptyHint;

        // layar penuh
        private Panel fullBar;
        private Label fullBarHint;

        private readonly List<Target> targets = new List<Target>();
        private readonly Dictionary<string, Session> sessions = new Dictionary<string, Session>();
        private readonly List<Session> order = new List<Session>();
        private Session selected;
        private readonly Timer timer = new Timer();
        private string layout = "normal";
        private bool fullscreen;
        private bool miniBarHidden;          // mode mini: bar atas disembunyikan (F10)
        private Panel miniStrip;
        private Label miniStripHint;
        private Button btnHideBar;
        private FormWindowState prevState = FormWindowState.Normal;
        private bool loading = true;
        private Timer fitTimer;   // jeda singkat sebelum konsol disesuaikan ulang saat jendela diubah ukurannya

        public MainForm(StartupOptions options)
        {
            string appDir = AppPaths.Dir;
            dataFile = Path.Combine(appDir, "targets.json");
            settingsFile = Path.Combine(appDir, "settings.json");

            AutoScaleMode = AutoScaleMode.None;   // skala DPI dihitung manual lewat Ui.S()
            Text = "OnlyPing";
            Icon = AppIcon.Get();
            Font = Ui.Font(9f, FontStyle.Regular);
            BackColor = Theme.Bg;
            StartPosition = FormStartPosition.CenterScreen;
            KeyPreview = true;
            Size = new Size(Ui.S(1040), Ui.S(660));
            MinimumSize = new Size(Ui.S(380), Ui.S(300));

            BuildUi();
            LoadTargets();
            LoadSettings();
            loading = false;

            string startLayout = layout;
            if (!string.IsNullOrEmpty(options.Layout)) startLayout = options.Layout;
            SetLayout(startLayout, true, string.IsNullOrEmpty(options.Layout));

            timer.Interval = 40;
            timer.Tick += delegate { TickSessions(); };
            timer.Start();

            Shown += delegate
            {
                credit_Update();
                UpdateResponsive();
                RefitConsoles();
                if (options.StartPings)
                    foreach (Target t in new List<Target>(targets)) StartPing(t.Host, t.Name);
                if (!string.IsNullOrEmpty(options.Host)) StartPing(options.Host, null);
                if (options.Fullscreen) EnterFullscreen();
                if (options.SelfTest) BeginSelfTest();
            };
            fitTimer = new Timer();
            fitTimer.Interval = 120;
            fitTimer.Tick += delegate { fitTimer.Stop(); RefitConsoles(); };
            Resize += delegate { UpdateResponsive(); fitTimer.Stop(); fitTimer.Start(); };
            FormClosing += delegate { OnClosingApp(); };
        }

        private void credit_Update()
        {
            lblCredit.Text = "\u00A9 " + DateTime.Now.Year + " KingSyah";
        }

        // ------------------------------------------------------------------ bangun UI
        private void BuildUi()
        {
            SuspendLayout();

            // --- isi utama (Fill ditambahkan lebih dulu, lalu yang di tepi)
            content = new Panel();
            content.Dock = DockStyle.Fill;
            content.BackColor = Theme.Bg;
            content.Padding = new Padding(Ui.S(10));

            emptyHint = new Label();
            emptyHint.Dock = DockStyle.Fill;
            emptyHint.TextAlign = ContentAlignment.MiddleCenter;
            emptyHint.ForeColor = Theme.Faint;
            emptyHint.Font = Ui.Font(9.5f, FontStyle.Regular);
            emptyHint.Text = Loc.T("Belum ada ping berjalan.\nPilih favorit di kiri, lalu klik Ping. Bisa pilih beberapa favorit sekaligus.", "No pings running.\nSelect favorites on the left, then click Ping. You can select several at once.");

            tabArea = new Panel();
            tabArea.Dock = DockStyle.Fill;
            tabArea.Visible = false;

            viewHost = new Panel();
            viewHost.Dock = DockStyle.Fill;
            viewHost.BackColor = Theme.ConBg;

            tabStrip = new FlowLayoutPanel();
            tabStrip.Dock = DockStyle.Top;
            tabStrip.AutoSize = true;
            tabStrip.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            tabStrip.WrapContents = true;
            tabStrip.FlowDirection = FlowDirection.LeftToRight;
            tabStrip.BackColor = Theme.Bg;
            tabStrip.Margin = new Padding(0);

            tabArea.Controls.Add(viewHost);
            tabArea.Controls.Add(tabStrip);
            content.Controls.Add(tabArea);
            content.Controls.Add(emptyHint);

            BuildSidebar();
            BuildTopBar();

            Panel body = new Panel();
            body.Dock = DockStyle.Fill;
            body.Controls.Add(content);
            body.Controls.Add(sidebar);

            fullBar = new Panel();
            fullBar.Dock = DockStyle.Top;
            fullBar.Height = Ui.S(6);
            fullBar.BackColor = Theme.Bg;
            fullBar.Cursor = Cursors.Hand;
            fullBar.Visible = false;
            fullBarHint = new Label();
            fullBarHint.Text = Loc.T("Tampilkan bar  (F11 / Esc)", "Show bar  (F11 / Esc)");
            fullBarHint.ForeColor = ColorTranslator.FromHtml("#CBD5E1");
            fullBarHint.Font = Ui.Font(8.5f, FontStyle.Regular);
            fullBarHint.Dock = DockStyle.Fill;
            fullBarHint.TextAlign = ContentAlignment.MiddleCenter;
            fullBarHint.Visible = false;
            fullBar.Controls.Add(fullBarHint);
            EventHandler fbEnter = delegate
            {
                fullBar.Height = Ui.S(30);
                fullBar.BackColor = ColorTranslator.FromHtml("#111827");
                fullBarHint.Visible = true;
            };
            EventHandler fbLeave = delegate
            {
                if (fullBar.ClientRectangle.Contains(fullBar.PointToClient(Cursor.Position))) return;
                fullBar.Height = Ui.S(6);
                fullBar.BackColor = Theme.Bg;
                fullBarHint.Visible = false;
            };
            fullBar.MouseEnter += fbEnter; fullBar.MouseLeave += fbLeave;
            fullBarHint.MouseEnter += fbEnter; fullBarHint.MouseLeave += fbLeave;
            fullBar.Click += delegate { ExitFullscreen(); };
            fullBarHint.Click += delegate { ExitFullscreen(); };

            // strip tipis pengganti bar atas saat mode mini + bar disembunyikan
            miniStrip = new Panel();
            miniStrip.Dock = DockStyle.Top;
            miniStrip.Height = Ui.S(4);
            miniStrip.BackColor = ColorTranslator.FromHtml("#CBD5E1");
            miniStrip.Cursor = Cursors.Hand;
            miniStrip.Visible = false;
            miniStripHint = new Label();
            miniStripHint.Text = Loc.T("\u25BE  Tampilkan bar  (F10)", "\u25BE  Show bar  (F10)");
            miniStripHint.ForeColor = Color.White;
            miniStripHint.Font = Ui.Font(8f, FontStyle.Regular);
            miniStripHint.Dock = DockStyle.Fill;
            miniStripHint.TextAlign = ContentAlignment.MiddleCenter;
            miniStripHint.Visible = false;
            miniStrip.Controls.Add(miniStripHint);
            EventHandler msEnter = delegate
            {
                miniStrip.Height = Ui.S(20);
                miniStrip.BackColor = ColorTranslator.FromHtml("#111827");
                miniStripHint.Visible = true;
            };
            EventHandler msLeave = delegate
            {
                if (miniStrip.ClientRectangle.Contains(miniStrip.PointToClient(Cursor.Position))) return;
                miniStrip.Height = Ui.S(4);
                miniStrip.BackColor = ColorTranslator.FromHtml("#CBD5E1");
                miniStripHint.Visible = false;
            };
            miniStrip.MouseEnter += msEnter; miniStrip.MouseLeave += msLeave;
            miniStripHint.MouseEnter += msEnter; miniStripHint.MouseLeave += msLeave;
            miniStrip.Click += delegate { SetMiniBarHidden(false); };
            miniStripHint.Click += delegate { SetMiniBarHidden(false); };

            Controls.Add(body);
            Controls.Add(topBar);
            Controls.Add(miniStrip);
            Controls.Add(fullBar);

            ResumeLayout(true);
        }

        private void BuildTopBar()
        {
            topBar = new Panel();
            topBar.Dock = DockStyle.Top;
            topBar.Height = Ui.S(44);
            topBar.BackColor = Color.White;
            topBar.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(Theme.Line))
                    e.Graphics.DrawLine(p, 0, topBar.Height - 1, topBar.Width, topBar.Height - 1);
            };

            lblCredit = new Label();
            lblCredit.Dock = DockStyle.Fill;
            lblCredit.TextAlign = ContentAlignment.MiddleCenter;
            lblCredit.ForeColor = ColorTranslator.FromHtml("#B6BEC9");
            lblCredit.Font = Ui.Font(8.5f, FontStyle.Bold);

            leftFlow = new FlowLayoutPanel();
            leftFlow.Dock = DockStyle.Left;
            leftFlow.AutoSize = true;
            leftFlow.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            leftFlow.WrapContents = false;
            leftFlow.FlowDirection = FlowDirection.LeftToRight;
            leftFlow.Padding = new Padding(Ui.S(12), 0, 0, 0);

            logo = new PictureBox();
            logo.Size = new Size(Ui.S(22), Ui.S(22));
            logo.SizeMode = PictureBoxSizeMode.Zoom;
            logo.Image = AppIcon.Bitmap(Ui.S(22));
            logo.Margin = new Padding(0, Ui.S(11), Ui.S(8), 0);

            lblTitle = new Label();
            lblTitle.Text = "OnlyPing";
            lblTitle.AutoSize = true;
            lblTitle.Font = Ui.Font(9.5f, FontStyle.Bold);
            lblTitle.ForeColor = Theme.Text;
            lblTitle.Margin = new Padding(0, Ui.S(13), Ui.S(8), 0);

            lblBadge = new Label();
            lblBadge.Text = " NORMAL ";
            lblBadge.AutoSize = true;
            lblBadge.Font = Ui.Font(7.5f, FontStyle.Bold);
            lblBadge.ForeColor = ColorTranslator.FromHtml("#3730A3");
            lblBadge.BackColor = ColorTranslator.FromHtml("#EEF2FF");
            lblBadge.Margin = new Padding(0, Ui.S(13), Ui.S(8), 0);

            conn = new ConnPill();
            conn.Margin = new Padding(0, Ui.S(11), 0, 0);

            // ikon + judul sudah ada di bingkai jendela, jadi tidak diulang di bar atas
            leftFlow.Controls.Add(lblBadge);
            leftFlow.Controls.Add(conn);

            rightFlow = new FlowLayoutPanel();
            rightFlow.Dock = DockStyle.Right;
            rightFlow.AutoSize = true;
            rightFlow.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            rightFlow.WrapContents = false;
            rightFlow.FlowDirection = FlowDirection.LeftToRight;
            rightFlow.Padding = new Padding(0, 0, Ui.S(8), 0);

            btnFav = TopButton(Loc.T("Favorit", "Favorites"), Ui.S(70));
            btnMode = TopButton("Mini", Ui.S(62));
            btnWidget = TopButton("Widget", Ui.S(70));
            btnSettings = TopButton("", Ui.S(38));
            btnSettings.FlatAppearance.BorderSize = 0;
            btnSettings.Image = Flag(Loc.Lang);
            btnFull = TopButton("\u25A2", Ui.S(34));
            btnFull.FlatAppearance.BorderSize = 0;
            btnFull.Font = Ui.Font(11f, FontStyle.Regular);
            btnHideBar = TopButton("\u25B4", Ui.S(30));
            btnHideBar.FlatAppearance.BorderSize = 0;
            btnHideBar.Visible = false;
            btnHideBar.Click += delegate { SetMiniBarHidden(true); };
            btnFav.Click += delegate { ShowFavMenu(); };
            btnMode.Click += delegate { SetLayout(layout == "mini" ? "normal" : "mini", true, true); };
            btnWidget.Click += delegate { LaunchWidget(); };
            btnSettings.Click += delegate { ShowLanguageMenu(); };
            btnFull.Click += delegate { if (fullscreen) ExitFullscreen(); else EnterFullscreen(); };
            ToolTip tip = new ToolTip();
            tip.SetToolTip(btnFav, Loc.T("Daftar favorit", "Favorites list"));
            tip.SetToolTip(btnMode, Loc.T("Layout mini", "Mini layout"));
            tip.SetToolTip(btnWidget, Loc.T("Tampilkan widget monitor di system tray", "Show monitor widget in system tray"));
            tip.SetToolTip(btnSettings, Loc.T("Pilih bahasa", "Choose language"));
            tip.SetToolTip(btnFull, Loc.T("Layar penuh tanpa bar (F11)", "Full screen without bar (F11)"));
            tip.SetToolTip(btnHideBar, Loc.T("Sembunyikan bar atas (F10)", "Hide top bar (F10)"));

            rightFlow.Controls.Add(btnHideBar);
            rightFlow.Controls.Add(btnFav);
            rightFlow.Controls.Add(btnMode);
            rightFlow.Controls.Add(btnWidget);
            rightFlow.Controls.Add(btnSettings);
            rightFlow.Controls.Add(btnFull);

            topBar.Controls.Add(lblCredit);
            topBar.Controls.Add(rightFlow);
            topBar.Controls.Add(leftFlow);
        }

        // Bendera digambar sendiri: Windows tidak menampilkan emoji bendera.
        private static Bitmap Flag(string lang)
        {
            int w = Ui.S(22), h = Ui.S(15);
            Bitmap bmp = new Bitmap(w, h);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                if (lang == "ID")
                {
                    g.Clear(Color.White);
                    using (SolidBrush red = new SolidBrush(Color.FromArgb(206, 17, 38)))
                        g.FillRectangle(red, 0, 0, w, h / 2);
                }
                else
                {
                    g.Clear(Color.FromArgb(1, 33, 105));
                    using (Pen wide = new Pen(Color.White, h / 4f))
                    using (Pen thin = new Pen(Color.FromArgb(200, 16, 46), h / 10f))
                    {
                        g.DrawLine(wide, 0, 0, w, h); g.DrawLine(wide, 0, h, w, 0);
                        g.DrawLine(thin, 0, 0, w, h); g.DrawLine(thin, 0, h, w, 0);
                    }
                    using (Pen wide = new Pen(Color.White, h / 3f))
                    using (Pen thin = new Pen(Color.FromArgb(200, 16, 46), h / 5f))
                    {
                        g.DrawLine(wide, w / 2f, 0, w / 2f, h); g.DrawLine(wide, 0, h / 2f, w, h / 2f);
                        g.DrawLine(thin, w / 2f, 0, w / 2f, h); g.DrawLine(thin, 0, h / 2f, w, h / 2f);
                    }
                }
                using (Pen edge = new Pen(Color.FromArgb(148, 163, 184)))
                    g.DrawRectangle(edge, 0, 0, w - 1, h - 1);
            }
            return bmp;
        }

        private Button TopButton(string text, int width)
        {
            Button b = Ui.MakeButton(text, false);
            b.Size = new Size(width, Ui.S(28));
            b.Margin = new Padding(Ui.S(6), Ui.S(8), 0, 0);
            return b;
        }

        private void BuildSidebar()
        {
            sidebar = new Panel();
            sidebar.Dock = DockStyle.Left;
            sidebar.Width = Ui.S(286);
            sidebar.BackColor = Color.White;
            sidebar.Padding = new Padding(Ui.S(12), Ui.S(10), Ui.S(12), Ui.S(12));
            sidebar.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(Theme.Line))
                    e.Graphics.DrawLine(p, sidebar.Width - 1, 0, sidebar.Width - 1, sidebar.Height);
            };

            // daftar favorit (Fill)
            Panel listWrap = new Panel();
            listWrap.Dock = DockStyle.Fill;
            listWrap.BackColor = ColorTranslator.FromHtml("#F8FAFC");
            listWrap.Padding = new Padding(Ui.S(4));
            listWrap.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(Theme.Line))
                    e.Graphics.DrawRectangle(p, 0, 0, listWrap.Width - 1, listWrap.Height - 1);
            };

            lstFav = new ListBox();
            lstFav.Dock = DockStyle.Fill;
            lstFav.BorderStyle = BorderStyle.None;
            lstFav.BackColor = ColorTranslator.FromHtml("#F8FAFC");
            lstFav.DrawMode = DrawMode.OwnerDrawFixed;
            lstFav.ItemHeight = Ui.S(44);
            lstFav.SelectionMode = SelectionMode.MultiExtended;
            lstFav.IntegralHeight = false;
            lstFav.DrawItem += DrawFavItem;
            lstFav.DoubleClick += delegate
            {
                Target t = lstFav.SelectedItem as Target;
                if (t != null) StartPing(t.Host, t.Name);
            };
            lstFav.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Delete) { e.Handled = true; RemoveSelectedFavorites(); }
            };

            lblSideEmpty = new Label();
            lblSideEmpty.Text = Loc.T("Belum ada favorit.\nTambahkan host di atas.", "No favorites yet.\nAdd a host above.");
            lblSideEmpty.TextAlign = ContentAlignment.MiddleCenter;
            lblSideEmpty.ForeColor = Theme.Faint;
            lblSideEmpty.Font = Ui.Font(8.5f, FontStyle.Regular);
            lblSideEmpty.Dock = DockStyle.Fill;
            lblSideEmpty.Visible = false;

            listWrap.Controls.Add(lstFav);
            listWrap.Controls.Add(lblSideEmpty);
            lblSideEmpty.BringToFront();

            // baris-baris (ditambahkan dari bawah ke atas)
            Panel rowActions = Row(Ui.S(48));
            TableLayoutPanel tAct = Table(3);
            btnPingSel = Ui.MakeButton("Ping", true);
            btnPingAll = Ui.MakeButton(Loc.T("Semua", "All"), false);
            btnStopAll = Ui.MakeButton("Stop", false);
            FillCell(tAct, 0, btnPingSel); FillCell(tAct, 1, btnPingAll); FillCell(tAct, 2, btnStopAll);
            rowActions.Controls.Add(tAct);

            Panel rowOpts = Row(Ui.S(34));
            Label lblPaket = new Label();
            lblPaket.Text = Loc.T("Paket", "Packets");
            lblPaket.ForeColor = Theme.Muted;
            lblPaket.Font = Ui.Font(8.5f, FontStyle.Regular);
            lblPaket.AutoSize = true;
            lblPaket.Location = new Point(0, Ui.S(7));
            cmbCount = new ComboBox();
            cmbCount.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbCount.Items.AddRange(new object[] { 2, 4, 8, 16 });
            cmbCount.SelectedItem = 4;
            cmbCount.Width = Ui.S(56);
            cmbCount.Location = new Point(Ui.S(42), Ui.S(3));
            chkCont = new CheckBox();
            chkCont.Text = Loc.T("Ulang terus", "Repeat");
            chkCont.AutoSize = true;
            chkCont.ForeColor = Theme.Muted;
            chkCont.Font = Ui.Font(8.5f, FontStyle.Regular);
            chkCont.Location = new Point(Ui.S(112), Ui.S(5));
            rowOpts.Controls.Add(lblPaket);
            rowOpts.Controls.Add(cmbCount);
            rowOpts.Controls.Add(chkCont);

            Panel rowDel = Row(Ui.S(38));
            btnDel = Ui.MakeButton(Loc.T("Hapus favorit", "Remove favorite"), false);
            btnDel.Size = new Size(Ui.S(104), Ui.S(26));
            btnDel.Font = Ui.Font(8.5f, FontStyle.Regular);
            btnDel.Location = new Point(0, Ui.S(2));
            Label lblHint = new Label();
            lblHint.Text = Loc.T("Dobel-klik = ping", "Double-click = ping");
            lblHint.ForeColor = Theme.Faint;
            lblHint.Font = Ui.Font(8f, FontStyle.Regular);
            lblHint.AutoSize = true;
            lblHint.Dock = DockStyle.Right;
            lblHint.TextAlign = ContentAlignment.MiddleRight;
            rowDel.Controls.Add(btnDel);
            rowDel.Controls.Add(lblHint);

            Panel rowSave = Row(Ui.S(38));
            TableLayoutPanel tSave = Table(2);
            btnAdd = Ui.MakeButton(Loc.T("Simpan", "Save"), false);
            btnPingNew = Ui.MakeButton("Ping", false);
            btnAdd.Font = Ui.Font(8.5f, FontStyle.Regular);
            btnPingNew.Font = Ui.Font(8.5f, FontStyle.Regular);
            FillCell(tSave, 0, btnAdd); FillCell(tSave, 1, btnPingNew);
            rowSave.Controls.Add(tSave);

            Panel rowInputs = Row(Ui.S(38));
            TableLayoutPanel tIn = new TableLayoutPanel();
            tIn.Dock = DockStyle.Fill;
            tIn.ColumnCount = 2;
            tIn.RowCount = 1;
            tIn.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38f));
            tIn.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62f));
            txtName = new TextBox();
            txtHost = new TextBox();
            txtName.Font = Ui.Font(9f, FontStyle.Regular);
            txtHost.Font = Ui.Font(9f, FontStyle.Regular);
            txtName.Dock = DockStyle.Top; txtHost.Dock = DockStyle.Top;
            txtName.Margin = new Padding(0, Ui.S(2), Ui.S(3), 0);
            txtHost.Margin = new Padding(Ui.S(3), Ui.S(2), 0, 0);
            tIn.Controls.Add(txtName, 0, 0);
            tIn.Controls.Add(txtHost, 1, 0);
            rowInputs.Controls.Add(tIn);

            Label lblAdd = SmallCaps(Loc.T("TAMBAH FAVORIT", "ADD FAVORITE"));
            lblAdd.Dock = DockStyle.Top;
            lblAdd.Height = Ui.S(22);
            lblAdd.TextAlign = ContentAlignment.BottomLeft;

            Panel rowHeader = Row(Ui.S(26));
            Label lblFav = SmallCaps(Loc.T("FAVORIT", "FAVORITES"));
            lblFav.Dock = DockStyle.Left;
            lblFav.AutoSize = true;
            lblFav.TextAlign = ContentAlignment.MiddleLeft;
            lblFavCount = new Label();
            lblFavCount.Text = "0 item";
            lblFavCount.Dock = DockStyle.Right;
            lblFavCount.AutoSize = true;
            lblFavCount.TextAlign = ContentAlignment.MiddleRight;
            lblFavCount.ForeColor = Theme.Faint;
            lblFavCount.Font = Ui.Font(8f, FontStyle.Regular);
            rowHeader.Controls.Add(lblFavCount);
            rowHeader.Controls.Add(lblFav);

            Panel gap = new Panel();
            gap.Dock = DockStyle.Top;
            gap.Height = Ui.S(6);

            sidebar.Controls.Add(listWrap);
            sidebar.Controls.Add(gap);
            sidebar.Controls.Add(rowActions);
            sidebar.Controls.Add(rowOpts);
            sidebar.Controls.Add(rowDel);
            sidebar.Controls.Add(rowSave);
            sidebar.Controls.Add(rowInputs);
            sidebar.Controls.Add(lblAdd);
            sidebar.Controls.Add(rowHeader);

            // cue banner + aksi
            txtName.HandleCreated += delegate { Ui.SetCue(txtName, Loc.T("Nama (opsional)", "Name (optional)")); };
            txtHost.HandleCreated += delegate { Ui.SetCue(txtHost, "Host / IP"); };
            txtHost.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    if (AddTargetFromForm())
                    {
                        Target sel = lstFav.SelectedItem as Target;
                        if (sel != null) StartPing(sel.Host, sel.Name);
                    }
                }
            };
            btnAdd.Click += delegate { AddTargetFromForm(); };
            btnPingNew.Click += delegate
            {
                string h = CleanHost(txtHost.Text);
                if (h.Length == 0) { txtHost.Focus(); return; }
                string n = txtName.Text.Trim();
                StartPing(h, n.Length == 0 ? h : n);
            };
            btnDel.Click += delegate { RemoveSelectedFavorites(); };
            btnPingSel.Click += delegate { PingSelected(); };
            btnPingAll.Click += delegate { foreach (Target t in new List<Target>(targets)) StartPing(t.Host, t.Name); };
            btnStopAll.Click += delegate
            {
                foreach (Session s in new List<Session>(order)) s.Stop(DotState.Idle);
                SetConn("idle");
            };
            cmbCount.SelectedIndexChanged += delegate { SaveSettings(); };
            chkCont.Click += delegate { SaveSettings(); };
        }

        private Panel Row(int height)
        {
            Panel p = new Panel();
            p.Dock = DockStyle.Top;
            p.Height = height;
            return p;
        }

        private TableLayoutPanel Table(int cols)
        {
            TableLayoutPanel t = new TableLayoutPanel();
            t.Dock = DockStyle.Fill;
            t.ColumnCount = cols;
            t.RowCount = 1;
            for (int i = 0; i < cols; i++) t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / cols));
            return t;
        }

        private void FillCell(TableLayoutPanel t, int col, Button b)
        {
            b.Dock = DockStyle.Fill;
            b.Margin = new Padding(col == 0 ? 0 : Ui.S(3), Ui.S(2), col == t.ColumnCount - 1 ? 0 : Ui.S(3), Ui.S(4));
            t.Controls.Add(b, col, 0);
        }

        private Label SmallCaps(string text)
        {
            Label l = new Label();
            l.Text = text;
            l.ForeColor = Theme.Muted;
            l.Font = Ui.Font(7.5f, FontStyle.Bold);
            return l;
        }

        private void DrawFavItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= lstFav.Items.Count) return;
            Target t = (Target)lstFav.Items[e.Index];
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            bool sel = (e.State & DrawItemState.Selected) != 0;
            using (SolidBrush b = new SolidBrush(lstFav.BackColor))
                g.FillRectangle(b, e.Bounds);
            Rectangle r = new Rectangle(e.Bounds.X + Ui.S(2), e.Bounds.Y + Ui.S(2), e.Bounds.Width - Ui.S(5), e.Bounds.Height - Ui.S(5));
            if (sel)
            {
                using (GraphicsPath p = Ui.RoundRect(r, Ui.S(7)))
                {
                    using (SolidBrush b = new SolidBrush(ColorTranslator.FromHtml("#E0EAFF")))
                        g.FillPath(b, p);
                    using (Pen pen = new Pen(ColorTranslator.FromHtml("#BFD3FF")))
                        g.DrawPath(pen, p);
                }
            }
            using (Font nf = Ui.Font(9.5f, FontStyle.Bold))
            using (Font hf = Ui.Font(8.5f, FontStyle.Regular))
            {
                TextRenderer.DrawText(g, t.Name, nf, new Rectangle(r.X + Ui.S(10), r.Y + Ui.S(3), r.Width - Ui.S(16), Ui.S(18)),
                    Theme.Text, TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(g, t.Host, hf, new Rectangle(r.X + Ui.S(10), r.Y + Ui.S(20), r.Width - Ui.S(16), Ui.S(16)),
                    Theme.Muted, TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }

        // ------------------------------------------------------------------ data
        private void LoadTargets()
        {
            targets.Clear();
            object data = Json.TryReadFile(dataFile);
            List<object> list = data as List<object>;
            if (list == null)
            {
                targets.Add(new Target("Google DNS", "8.8.8.8"));
                targets.Add(new Target("Cloudflare DNS", "1.1.1.1"));
                targets.Add(new Target("Google", "www.google.com"));
                targets.Add(new Target(Loc.T("Komputer ini", "This computer"), "127.0.0.1"));
            }
            else
            {
                foreach (object o in list)
                {
                    string h = Json.GetString(o, "host");
                    if (string.IsNullOrEmpty(h) || h.Trim().Length == 0) continue;
                    string n = Json.GetString(o, "name");
                    if (string.IsNullOrEmpty(n) || n.Trim().Length == 0) n = h;
                    targets.Add(new Target(n, h));
                }
            }
            RefreshFavList();
            SaveTargets();
        }

        private void SaveTargets()
        {
            StringBuilder sb = new StringBuilder("[");
            for (int i = 0; i < targets.Count; i++)
            {
                if (i > 0) sb.Append(",");
                sb.Append("\r\n    {\r\n        \"name\":  ").Append(Json.Quote(targets[i].Name));
                sb.Append(",\r\n        \"host\":  ").Append(Json.Quote(targets[i].Host)).Append("\r\n    }");
            }
            sb.Append(targets.Count > 0 ? "\r\n]" : "]");
            Json.TryWriteFile(dataFile, sb.ToString());
        }

        private void LoadSettings()
        {
            object cfg = Json.TryReadFile(settingsFile);
            if (cfg == null) return;
            int packets = Json.GetInt(cfg, "packets", 4);
            if (packets == 2 || packets == 4 || packets == 8 || packets == 16) cmbCount.SelectedItem = packets;
            chkCont.Checked = Json.GetBool(cfg, "continuous", false);
            string lay = Json.GetString(cfg, "layout");
            if (lay == "mini" || lay == "normal") layout = lay;
            miniBarHidden = Json.GetBool(cfg, "miniHideBar", false);
        }

        private void SaveSettings()
        {
            if (loading) return;
            int packets = 4;
            if (cmbCount.SelectedItem is int) packets = (int)cmbCount.SelectedItem;
            string json = "{\r\n    \"language\":  " + Json.Quote(Loc.Lang) + ",\r\n    \"packets\":  " + packets + ",\r\n    \"continuous\":  " +
                          (chkCont.Checked ? "true" : "false") + ",\r\n    \"layout\":  " + Json.Quote(layout) + ",\r\n    \"miniHideBar\":  " +
                          (miniBarHidden ? "true" : "false") + "\r\n}";
            Json.TryWriteFile(settingsFile, json);
        }

        private void RefreshFavList()
        {
            lstFav.BeginUpdate();
            lstFav.Items.Clear();
            foreach (Target t in targets) lstFav.Items.Add(t);
            lstFav.EndUpdate();
            lblFavCount.Text = targets.Count + " item";
            lblSideEmpty.Visible = targets.Count == 0;
        }

        private static string CleanHost(string raw)
        {
            string h = (raw ?? "").Trim();
            if (System.Text.RegularExpressions.Regex.IsMatch(h, "^[a-zA-Z][a-zA-Z0-9+.-]*://"))
            {
                try { h = new Uri(h).Host; } catch { }
            }
            return h.TrimEnd(new char[] { '/' });
        }

        private bool AddTargetFromForm()
        {
            string h = CleanHost(txtHost.Text);
            if (h.Length == 0) { txtHost.Focus(); return false; }
            string n = txtName.Text.Trim();
            if (n.Length == 0) n = h;

            Target exist = null;
            foreach (Target t in targets)
                if (string.Equals(t.Host, h, StringComparison.OrdinalIgnoreCase)) { exist = t; break; }
            if (exist != null)
            {
                SelectOnly(exist);
                txtName.Text = ""; txtHost.Text = "";
                return true;
            }
            Target nt = new Target(n, h);
            targets.Insert(0, nt);
            SaveTargets();
            RefreshFavList();
            SelectOnly(nt);
            txtName.Text = ""; txtHost.Text = "";
            return true;
        }

        private void SelectOnly(Target t)
        {
            lstFav.ClearSelected();
            int idx = lstFav.Items.IndexOf(t);
            if (idx >= 0) { lstFav.SelectedIndex = idx; lstFav.TopIndex = Math.Max(0, idx); }
        }

        private void RemoveSelectedFavorites()
        {
            List<Target> sel = new List<Target>();
            foreach (object o in lstFav.SelectedItems) sel.Add((Target)o);
            if (sel.Count == 0) return;
            foreach (Target t in sel) targets.Remove(t);
            SaveTargets();
            RefreshFavList();
        }

        private void PingSelected()
        {
            List<Target> sel = new List<Target>();
            foreach (object o in lstFav.SelectedItems) sel.Add((Target)o);
            foreach (Target t in sel) StartPing(t.Host, t.Name);
        }

        // ------------------------------------------------------------------ sesi
        private void SetConn(string state)
        {
            conn.State = state;
        }

        private void StartPing(string rawHost, string label)
        {
            string h = CleanHost(rawHost);
            if (h.Length == 0) return;
            if (string.IsNullOrEmpty(label) || label.Trim().Length == 0) label = h;
            string key = h.ToLowerInvariant();
            Session s;
            if (sessions.TryGetValue(key, out s))
            {
                SelectSession(s);
                if (!s.IsRunning)
                {
                    s.Reset(label);
                    s.Start(CurrentPackets(), chkCont.Checked);
                }
                return;
            }
            s = new Session(label, h, new Action<string>(SetConn), layout == "mini");
            s.SetStatColumns(Width < Ui.S(620) ? 2 : 4);
            sessions[key] = s;
            order.Add(s);
            s.View.Dock = DockStyle.Fill;
            viewHost.Controls.Add(s.View);
            s.FitToWidth(AvailTextWidth());
            tabStrip.Controls.Add(s.Header);
            Session captured = s;
            s.Header.TabSelected += delegate { SelectSession(captured); };
            s.Header.CloseClicked += delegate { RemoveSession(captured); };
            s.Header.ViewModeToggled += delegate { captured.ToggleViewMode(); };
            tabArea.Visible = true;
            emptyHint.Visible = false;
            SelectSession(s);
            s.Start(CurrentPackets(), chkCont.Checked);
        }

        private int CurrentPackets()
        {
            if (cmbCount.SelectedItem is int) return (int)cmbCount.SelectedItem;
            return 4;
        }

        private void SelectSession(Session s)
        {
            selected = s;
            foreach (Session x in order)
            {
                bool on = (x == s);
                x.Header.Selected = on;
                x.View.Visible = on;
            }
            if (s != null) s.View.BringToFront();
        }

        private void RemoveSession(Session s)
        {
            s.Stop(DotState.Idle);
            sessions.Remove(s.Key);
            int idx = order.IndexOf(s);
            order.Remove(s);
            tabStrip.Controls.Remove(s.Header);
            viewHost.Controls.Remove(s.View);
            s.Dispose();
            if (order.Count == 0)
            {
                selected = null;
                tabArea.Visible = false;
                emptyHint.Visible = true;
                SetConn("idle");
            }
            else if (selected == s || selected == null)
            {
                SelectSession(order[Math.Min(idx, order.Count - 1)]);
            }
        }

        private void TickSessions()
        {
            DateTime now = DateTime.UtcNow;
            foreach (Session s in new List<Session>(order))
            {
                try { s.Step(now); } catch { }
            }
        }

        // ------------------------------------------------------------------ layout
        private void SetLayout(string newLayout, bool resize, bool persist)
        {
            layout = newLayout;
            bool mini = (newLayout == "mini");
            Text = mini ? "OnlyPing by KingSyah" : "OnlyPing";
            if (mini)
            {
                sidebar.Visible = false;
                lblTitle.Visible = false;
                lblBadge.Visible = false;
                btnMode.Text = "Normal";
                MinimumSize = new Size(Ui.S(340), Ui.S(220));
                content.Padding = new Padding(Ui.S(6));
                if (resize && WindowState == FormWindowState.Normal) Size = new Size(Ui.S(500), Ui.S(300));
            }
            else
            {
                btnMode.Text = "Mini";
                lblBadge.Text = " NORMAL ";
                MinimumSize = new Size(Ui.S(380), Ui.S(300));
                content.Padding = new Padding(Ui.S(10));
                if (resize && WindowState == FormWindowState.Normal) Size = new Size(Ui.S(1040), Ui.S(660));
            }
            foreach (Session s in order) s.SetMini(mini);
            ApplyTopBar();
            if (persist) SaveSettings();
            UpdateResponsive();
            PerformLayout();
            RefitConsoles();
        }

        // Bar atas: normal = tinggi penuh; mini = ringkas (lebih pendek, tombol lebih kecil),
        // atau disembunyikan sepenuhnya (tinggal strip tipis di tepi atas; klik / F10 untuk memunculkan).
        private void ApplyTopBar()
        {
            if (topBar == null || miniStrip == null) return;
            bool mini = (layout == "mini");
            bool hide = mini && miniBarHidden;

            int bh = mini ? 30 : 44;
            int btnH = mini ? 22 : 28;
            int btnTop = mini ? 4 : 8;
            topBar.Height = Ui.S(bh);
            foreach (Button b in new Button[] { btnFav, btnMode, btnWidget, btnSettings, btnFull, btnHideBar })
            {
                b.Height = Ui.S(btnH);
                b.Margin = new Padding(Ui.S(6), Ui.S(btnTop), 0, 0);
            }
            int logoSize = mini ? 18 : 22;
            logo.Size = new Size(Ui.S(logoSize), Ui.S(logoSize));
            logo.Margin = new Padding(0, Ui.S(mini ? 6 : 11), Ui.S(8), 0);
            conn.Margin = new Padding(0, Ui.S(mini ? 4 : 11), 0, 0);
            btnHideBar.Visible = mini;
            btnFull.Font = Ui.Font(mini ? 9f : 11f, FontStyle.Regular);

            topBar.Visible = !fullscreen && !hide;
            miniStrip.Visible = !fullscreen && hide;
        }

        private void SetMiniBarHidden(bool hidden)
        {
            if (layout != "mini") return;
            miniBarHidden = hidden;
            if (!hidden)
            {
                miniStrip.Height = Ui.S(4);
                miniStripHint.Visible = false;
            }
            ApplyTopBar();
            SaveSettings();
        }

        private void UpdateResponsive()
        {
            if (topBar == null) return;
            int w = ClientSize.Width;
            if (w <= 0) return;
            bool mini = (layout == "mini");

            if (!mini) sidebar.Visible = !(w < Ui.S(780));
            bool showTitle = (w >= Ui.S(640)) && !mini;
            lblTitle.Visible = showTitle;
            lblBadge.Visible = showTitle;
            conn.ShowText = !(mini || w < Ui.S(560));
            conn.Visible = !(w < Ui.S(460));
            lblCredit.Visible = !(w < Ui.S(700));
            int cols = (w < Ui.S(620)) ? 2 : 4;
            foreach (Session s in order) s.SetStatColumns(cols);
            FitTopBar();
        }

        // Susun tombol bar atas sesuai lebar jendela. Yang paling tidak penting disembunyikan lebih dulu
        // (Widget, lalu Favorit dipendekkan, lalu tombol layout, lalu lencana koneksi), sehingga tombol
        // layar penuh dan sembunyikan-bar tidak pernah terpotong. Fungsi yang disembunyikan tetap ada di menu Favorit.
        private void FitTopBar()
        {
            if (topBar == null || btnFav == null) return;
            int w = ClientSize.Width;
            if (w <= 0) return;
            bool mini = (layout == "mini");
            int gap = Ui.S(6);
            int wFav = Ui.S(70), wFavShort = Ui.S(44), wMode = Ui.S(62), wWidget = Ui.S(70), wFull = Ui.S(34), wHide = Ui.S(30);

            bool showWidget = true, showMode = true, favShort = false;
            bool connOn = conn.Visible;
            for (int step = 0; step <= 4; step++)
            {
                conn.Visible = connOn;
                int left = leftFlow.GetPreferredSize(Size.Empty).Width;
                int right = Ui.S(8)
                    + (mini ? wHide + gap : 0)
                    + (favShort ? wFavShort : wFav) + gap
                    + (showMode ? wMode + gap : 0)
                    + (showWidget ? wWidget + gap : 0)
                    + wFull + gap;
                if (left + right <= w - Ui.S(8) || step == 4) break;
                if (step == 0) showWidget = false;
                else if (step == 1) favShort = true;
                else if (step == 2) showMode = false;
                else if (step == 3) connOn = false;
            }
            btnWidget.Visible = showWidget;
            btnMode.Visible = showMode;
            btnFav.Text = favShort ? "Fav" : Loc.T("Favorit", "Favorites");
            btnFav.Width = favShort ? wFavShort : wFav;
        }

        // Lebar (px) area teks konsol yang benar-benar tersedia: lebar panel ping dikurangi padding,
        // lebar scrollbar, dan sedikit margin dalam RichTextBox.
        private int AvailTextWidth()
        {
            // Dari panel "content" (selalu sudah ter-layout), bukan viewHost: viewHost baru dapat ukuran
            // setelah tab pertama tampil, sehingga tab pertama bisa salah ukuran.
            int panelW = content.ClientSize.Width - content.Padding.Left - content.Padding.Right;
            return panelW - Ui.S(12) - Ui.S(8) - SystemInformation.VerticalScrollBarWidth - Ui.S(6);
        }

        private void RefitConsoles()
        {
            int w = AvailTextWidth();
            foreach (Session s in order) s.FitToWidth(w);
        }

        // ------------------------------------------------------------------ layar penuh
        private void EnterFullscreen()
        {
            if (fullscreen) return;
            fullscreen = true;
            prevState = WindowState;
            topBar.Visible = false;
            miniStrip.Visible = false;
            fullBar.Height = Ui.S(6);
            fullBar.BackColor = Theme.Bg;
            fullBarHint.Visible = false;
            fullBar.Visible = true;
            WindowState = FormWindowState.Normal;
            FormBorderStyle = FormBorderStyle.None;
            WindowState = FormWindowState.Maximized;
        }

        private void ExitFullscreen()
        {
            if (!fullscreen) return;
            fullscreen = false;
            fullBar.Visible = false;
            ApplyTopBar();
            WindowState = FormWindowState.Normal;
            FormBorderStyle = FormBorderStyle.Sizable;
            if (prevState == FormWindowState.Maximized) WindowState = FormWindowState.Maximized;
        }

        // ------------------------------------------------------------------ menu & widget
        private void ShowFavMenu()
        {
            ContextMenuStrip cm = new ContextMenuStrip();
            if (targets.Count == 0)
            {
                ToolStripMenuItem none = new ToolStripMenuItem(Loc.T("(Belum ada favorit)", "(No favorites yet)"));
                none.Enabled = false;
                cm.Items.Add(none);
            }
            else
            {
                foreach (Target t in targets)
                {
                    Target tt = t;
                    ToolStripMenuItem mi = new ToolStripMenuItem(t.Name + "   -   " + t.Host);
                    mi.Click += delegate { StartPing(tt.Host, tt.Name); };
                    cm.Items.Add(mi);
                }
                cm.Items.Add(new ToolStripSeparator());
                ToolStripMenuItem all = new ToolStripMenuItem(Loc.T("Ping semua favorit", "Ping all favorites"));
                all.Click += delegate { foreach (Target t in new List<Target>(targets)) StartPing(t.Host, t.Name); };
                cm.Items.Add(all);
            }
            cm.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem miNormal = new ToolStripMenuItem(Loc.T("Layout normal", "Normal layout"));
            miNormal.Checked = (layout == "normal");
            miNormal.Click += delegate { SetLayout("normal", true, true); };
            ToolStripMenuItem miMini = new ToolStripMenuItem(Loc.T("Layout mini", "Mini layout"));
            miMini.Checked = (layout == "mini");
            miMini.Click += delegate { SetLayout("mini", true, true); };
            cm.Items.Add(miNormal);
            cm.Items.Add(miMini);
            cm.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem miWidget = new ToolStripMenuItem(Loc.T("Widget monitor (system tray)", "Monitor widget (system tray)"));
            miWidget.Click += delegate { LaunchWidget(); };
            ToolStripMenuItem miFull = new ToolStripMenuItem(Loc.T("Layar penuh tanpa bar  (F11)", "Full screen without bar  (F11)"));
            miFull.Click += delegate { if (fullscreen) ExitFullscreen(); else EnterFullscreen(); };
            cm.Items.Add(miWidget);
            cm.Items.Add(miFull);
            cm.Show(btnFav, new Point(0, btnFav.Height));
        }

        // Bahasa diterapkan dengan memulai ulang aplikasi (semua teks dibuat saat jendela dibangun).
        private void ChangeLanguage(string lang)
        {
            if (lang == Loc.Lang) return;
            Loc.SetLanguage(lang);
            if (MessageBox.Show(Loc.T("Mulai ulang sekarang? Ping yang berjalan akan berhenti.\nWidget yang terbuka perlu ditutup lalu dibuka lagi.",
                    "Restart now? Running pings will stop.\nAn open widget must be closed and reopened."),
                    "OnlyPing", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                Application.Restart();
        }

        private void ShowLanguageMenu()
        {
            ContextMenuStrip cm = new ContextMenuStrip();
            
            ToolStripMenuItem miLangID = new ToolStripMenuItem("Bahasa Indonesia", Flag("ID"));
            miLangID.Checked = (Loc.Lang == "ID");
            miLangID.Click += delegate { ChangeLanguage("ID"); };
            ToolStripMenuItem miLangEN = new ToolStripMenuItem("English", Flag("EN"));
            miLangEN.Checked = (Loc.Lang == "EN");
            miLangEN.Click += delegate { ChangeLanguage("EN"); };
            cm.Items.Add(miLangID);
            cm.Items.Add(miLangEN);
            
            cm.Show(btnSettings, new Point(0, btnSettings.Height));
        }

        private void LaunchWidget()
        {
            // Widget berjalan di proses terpisah dari exe yang sama. Jika sudah berjalan,
            // peluncuran kedua hanya memunculkan panelnya lagi.
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(Application.ExecutablePath, "--widget");
                psi.WorkingDirectory = AppPaths.Dir;
                psi.UseShellExecute = false;
                Process.Start(psi);
            }
            catch (Exception ex)
            {
                MessageBox.Show(Loc.T("Widget tidak dapat dijalankan.\r\n\r\n", "Unable to start the widget.\r\n\r\n") + ex.Message, "OnlyPing",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // ------------------------------------------------------------------ mode uji
        // --selftest: ping semua favorit (sekali jalan), tutup sendiri setelah selesai (maks. 30 detik).
        // Hasil singkat ditulis ke %TEMP%\onlyping-selftest.txt.
        private void BeginSelfTest()
        {
            chkCont.Checked = false;
            Stopwatch watch = Stopwatch.StartNew();
            bool started = false;
            Timer t = new Timer();
            t.Interval = 100;
            t.Tick += delegate
            {
                try
                {
                    if (!started)
                    {
                        if (watch.ElapsedMilliseconds < 600) return;
                        started = true;
                        foreach (Target tg in new List<Target>(targets)) StartPing(tg.Host, tg.Name);
                        return;
                    }
                    bool running = false;
                    foreach (Session s in order) if (s.IsRunning) running = true;
                    if ((!running && watch.ElapsedMilliseconds > 1500) || watch.ElapsedMilliseconds > 30000)
                    {
                        t.Stop();
                        WriteSelfTestReport(watch.ElapsedMilliseconds);
                        Close();
                    }
                }
                catch (Exception ex)
                {
                    t.Stop();
                    try { File.WriteAllText(Path.Combine(Path.GetTempPath(), "onlyping-selftest.txt"), "GAGAL\r\n" + ex); } catch { }
                    Close();
                }
            };
            t.Start();
        }

        private void WriteSelfTestReport(long ms)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("SELESAI dalam " + ms + " ms");
            foreach (Session s in order)
                sb.AppendLine(s.Host + ": terkirim=" + s.Sent + ", diterima=" + s.Received);
            try { File.WriteAllText(Path.Combine(Path.GetTempPath(), "onlyping-selftest.txt"), sb.ToString()); } catch { }
        }

        // ------------------------------------------------------------------ keyboard
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.F5) { PingSelected(); return true; }
            if (keyData == Keys.F10 && layout == "mini" && !fullscreen) { SetMiniBarHidden(!miniBarHidden); return true; }
            if (keyData == Keys.F11) { if (fullscreen) ExitFullscreen(); else EnterFullscreen(); return true; }
            if (keyData == Keys.Escape && fullscreen) { ExitFullscreen(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void OnClosingApp()
        {
            try
            {
                timer.Stop();
                SaveSettings();
                foreach (Session s in new List<Session>(order)) s.Dispose();
            }
            catch { }
        }
    }
}
