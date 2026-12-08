using System;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading.Tasks;

namespace PingCepat
{
    // Hasil satu kali ping (atau kegagalan sebelum ping terkirim, mis. DNS gagal).
    internal sealed class ProbeResult
    {
        public IPStatus Status = IPStatus.Unknown;
        public IPAddress Address;
        public long Rtt;
        public int Ttl = -1;
        public Exception Error;

        public bool Ok { get { return Error == null && Status == IPStatus.Success; } }
    }

    // Mesin ping bersama (dipakai tab ping dan widget tray).
    // DNS + ICMP dijalankan di thread pool, jadi UI tidak membeku walau DNS lambat / jaringan putus.
    // Satu objek Ping baru untuk setiap paket, jadi tidak ada masalah "async call already in progress".
    internal static class PingProbe
    {
        public static Task<ProbeResult> Start(string host, int timeoutMs)
        {
            return Task.Factory.StartNew<ProbeResult>(delegate { return Run(host, timeoutMs); });
        }

        public static ProbeResult Run(string host, int timeoutMs)
        {
            ProbeResult r = new ProbeResult();
            try
            {
                IPAddress ip;
                if (!IPAddress.TryParse(host, out ip))
                {
                    IPAddress[] all = Dns.GetHostAddresses(host);
                    ip = null;
                    // Utamakan IPv4 supaya perilakunya sama dengan ping biasa di jaringan tanpa IPv6.
                    foreach (IPAddress a in all)
                        if (a.AddressFamily == AddressFamily.InterNetwork) { ip = a; break; }
                    if (ip == null && all.Length > 0) ip = all[0];
                    if (ip == null) throw new SocketException((int)SocketError.NoData);
                }
                using (Ping p = new Ping())
                {
                    PingReply rep = p.Send(ip, timeoutMs);
                    r.Status = rep.Status;
                    r.Address = rep.Address ?? ip;
                    r.Rtt = rep.RoundtripTime;
                    if (rep.Options != null) r.Ttl = rep.Options.Ttl;
                }
            }
            catch (Exception ex)
            {
                r.Error = ex;
            }
            return r;
        }

        // Pesan kesalahan berbahasa Indonesia dari pengecualian apa pun.
        public static string Describe(Exception ex)
        {
            Exception root = ex;
            while (root != null && root.InnerException != null) root = root.InnerException;
            if (root == null) return "kesalahan tidak diketahui";
            string msg = root.Message;
            SocketException se = root as SocketException;
            if (se != null)
            {
                switch (se.SocketErrorCode)
                {
                    case SocketError.HostNotFound: msg = "nama host tidak ditemukan"; break;
                    case SocketError.NoData: msg = "host tidak punya alamat IP"; break;
                    case SocketError.TryAgain: msg = "DNS tidak merespons, coba lagi"; break;
                    case SocketError.NetworkUnreachable: msg = "jaringan tidak dapat dijangkau"; break;
                    case SocketError.HostUnreachable: msg = "host tidak dapat dijangkau"; break;
                    case SocketError.TimedOut: msg = "koneksi habis waktu"; break;
                }
            }
            if (string.IsNullOrEmpty(msg) || msg.Trim().Length == 0) msg = "kesalahan tidak diketahui";
            return msg;
        }
    }
}
