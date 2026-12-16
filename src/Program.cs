using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("OnlyPing")]
[assembly: AssemblyDescription("OnlyPing - aplikasi ping native C# (WinForms)")]
[assembly: AssemblyProduct("OnlyPing")]
[assembly: AssemblyCompany("KingSyah")]
[assembly: AssemblyVersion("1.0.7.0")]
[assembly: AssemblyFileVersion("1.0.7.0")]

namespace OnlyPing
{
    // Opsi baris perintah. Mendukung gaya baru (--mini) dan gaya PowerShell lama (-Layout mini).
    internal sealed class StartupOptions
    {
        public string Layout = "";        // "", "normal", "mini"
        public bool StartPings;           // ping semua favorit saat dibuka
        public bool Fullscreen;           // mulai di layar penuh tanpa bar
        public bool SelfTest;             // uji otomatis: ping semua favorit lalu menutup sendiri
        public bool Widget;               // jalankan widget system tray saja
        public bool ShowHelp;
        public string Host = "";          // host yang langsung di-ping (atau target widget)

        public static StartupOptions Parse(string[] args)
        {
            StartupOptions o = new StartupOptions();
            if (args == null) return o;
            for (int i = 0; i < args.Length; i++)
            {
                string a = (args[i] ?? "").Trim();
                if (a.Length == 0) continue;

                bool flag = a[0] == '-' || a[0] == '/';
                if (!flag)
                {
                    if (o.Host.Length == 0) o.Host = a;
                    continue;
                }

                string name = a.TrimStart(new char[] { '-', '/' }).ToLowerInvariant();
                string value = null;
                int eq = name.IndexOf('=');
                if (eq >= 0) { value = name.Substring(eq + 1); name = name.Substring(0, eq); }

                switch (name)
                {
                    case "widget":
                    case "monitor":
                        o.Widget = true; break;
                    case "mini":
                        o.Layout = "mini"; break;
                    case "normal":
                        o.Layout = "normal"; break;
                    case "layout":
                        if (value == null && i + 1 < args.Length) value = (args[++i] ?? "").Trim().ToLowerInvariant();
                        if (value == "mini" || value == "normal") o.Layout = value;
                        break;
                    case "startpings":
                    case "start-pings":
                        o.StartPings = true; break;
                    case "fullscreen":
                        o.Fullscreen = true; break;
                    case "selftest":
                    case "self-test":
                        o.SelfTest = true; break;
                    case "help":
                    case "h":
                    case "?":
                        o.ShowHelp = true; break;
                }
            }
            return o;
        }

        public static string HelpText
        {
            get
            {
                return "OnlyPing.exe [host] [--mini | --normal] [--start-pings]\r\n" +
                       "             [--fullscreen] [--widget] [--selftest] [--help]\r\n\r\n" +
                       Loc.T("host = host/IP yang langsung di-ping, mis. OnlyPing.exe 1.1.1.1",
                             "host = host/IP to ping right away, e.g. OnlyPing.exe 1.1.1.1");
            }
        }
    }

    // Lokasi file data (targets.json, settings.json, widget-settings.json).
    // Portabel: di folder exe. Jika folder itu tidak bisa ditulis (mis. Program Files), pakai %APPDATA%\PingCepat.
    internal static class AppPaths
    {
        private static string dir;

        public static string Dir
        {
            get
            {
                if (dir == null) dir = Resolve();
                return dir;
            }
        }

        private static string Resolve()
        {
            string exeDir = AppDomain.CurrentDomain.BaseDirectory;
            try { exeDir = Path.GetDirectoryName(Application.ExecutablePath); } catch { }
            if (string.IsNullOrEmpty(exeDir)) exeDir = AppDomain.CurrentDomain.BaseDirectory;
            if (IsWritable(exeDir)) return exeDir;

            try
            {
                string app = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PingCepat");
                Directory.CreateDirectory(app);
                return app;
            }
            catch { return exeDir; }
        }

        private static bool IsWritable(string folder)
        {
            try
            {
                string probe = Path.Combine(folder, ".tulis-" + Guid.NewGuid().ToString("N") + ".tmp");
                File.WriteAllText(probe, "x");
                File.Delete(probe);
                return true;
            }
            catch { return false; }
        }
    }

    // Ikon aplikasi: dari resource tersemat (ping.ico), cadangan dari ikon exe, terakhir ikon sistem.
    internal static class AppIcon
    {
        private const string ResName = "OnlyPing.ping.ico";
        private static Icon icon;

        public static Icon Get()
        {
            if (icon == null) icon = Load();
            return icon;
        }

        private static Icon Load()
        {
            try
            {
                using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(ResName))
                {
                    if (s != null) return new Icon(s);
                }
            }
            catch { }
            try
            {
                Icon i = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (i != null) return i;
            }
            catch { }
            return SystemIcons.Application;
        }

        // Bitmap ikon dengan ukuran tertentu (memilih gambar ikon yang paling pas di dalam .ico).
        public static System.Drawing.Bitmap Bitmap(int size)
        {
            try
            {
                using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(ResName))
                {
                    if (s != null)
                    {
                        using (Icon ic = new Icon(s, new Size(size, size)))
                            return new System.Drawing.Bitmap(ic.ToBitmap(), size, size);
                    }
                }
            }
            catch { }
            try { return new System.Drawing.Bitmap(Get().ToBitmap(), size, size); }
            catch { return new System.Drawing.Bitmap(size, size); }
        }
    }

    internal static class Program
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        private static bool errorShown;

        [STAThread]
        private static int Main(string[] args)
        {
            // Wajib sebelum jendela apa pun dibuat, supaya tajam di layar 125% / 150%.
            try { SetProcessDPIAware(); } catch { }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e) { ReportError(e.Exception, false); };
            AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e)
            {
                ReportError(e.ExceptionObject as Exception, true);
            };

            StartupOptions opt = StartupOptions.Parse(args);
            Loc.LoadLanguage();
            if (opt.ShowHelp)
            {
                MessageBox.Show(StartupOptions.HelpText, "OnlyPing", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return 0;
            }

            try
            {
                if (opt.Widget) return RunWidget(opt);
                Application.Run(new MainForm(opt));
                return 0;
            }
            catch (Exception ex)
            {
                ReportError(ex, true);
                return 1;
            }
        }

        // Widget: satu instance saja. Peluncuran kedua hanya memunculkan panel milik instance pertama.
        private static int RunWidget(StartupOptions opt)
        {
            bool createdNew;
            using (Mutex mutex = new Mutex(true, @"Local\OnlyPingWidget", out createdNew))
            {
                EventWaitHandle show = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\OnlyPingWidgetShow");
                if (!createdNew)
                {
                    show.Set();
                    show.Close();
                    return 0;
                }
                try
                {
                    Application.Run(new WidgetApp(opt.Host, show));
                }
                finally
                {
                    try { mutex.ReleaseMutex(); } catch { }
                    show.Close();
                }
            }
            return 0;
        }

        // Aplikasi tanpa konsol: catat error ke %TEMP%\onlyping-error.txt dan tampilkan satu pesan.
        private static void ReportError(Exception ex, bool fatal)
        {
            string text = ex == null ? Loc.T("(kesalahan tidak diketahui)", "(unknown error)") : ex.ToString();
            try
            {
                File.AppendAllText(Path.Combine(Path.GetTempPath(), "onlyping-error.txt"),
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\r\n" + text + "\r\n\r\n", new UTF8Encoding(false));
            }
            catch { }
            if (errorShown) return;   // jangan membanjiri pengguna dengan dialog yang sama
            errorShown = true;
            try
            {
                MessageBox.Show(
                    Loc.T("Terjadi kesalahan tak terduga", "An unexpected error occurred") + (fatal ? Loc.T(" dan aplikasi harus ditutup", " and the app must close") : "") + ".\r\n\r\n" +
                    (ex == null ? "" : ex.Message + "\r\n\r\n") +
                    Loc.T("Detail dicatat di:\r\n", "Details logged in:\r\n") + Path.Combine(Path.GetTempPath(), "onlyping-error.txt"),
                    "OnlyPing", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch { }
        }
    }
}
