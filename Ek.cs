using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Management;
using System.Windows.Forms;
using Microsoft.Win32;

namespace WinOnarim
{
    partial class MainForm
    {
        Item current;
        Panel ring = new Panel();

        static void Round(Control c, int r)
        {
            EventHandler h = delegate
            {
                GraphicsPath p = new GraphicsPath();
                p.AddArc(0, 0, r, r, 180, 90); p.AddArc(c.Width - r, 0, r, r, 270, 90);
                p.AddArc(c.Width - r, c.Height - r, r, r, 0, 90); p.AddArc(0, c.Height - r, r, r, 90, 90);
                p.CloseFigure(); c.Region = new Region(p);
            };
            c.SizeChanged += h; h(c, EventArgs.Empty);
        }

        void AddRing()
        {
            ring.Size = new Size(112, 112); ring.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            ring.Location = new Point(top.Width - 130, 9);
            ring.Paint += delegate(object s, PaintEventArgs e)
            {
                int problems = items.FindAll(delegate(Item i) { return i.State == State.Problem || i.State == State.Failed; }).Count;
                bool scanned = items.Exists(delegate(Item i) { return i.State != State.Unknown; });
                int score = scanned ? Math.Max(0, 100 - problems * 12) : 0;
                Color c = score > 75 ? Color.FromArgb(46, 190, 125) : score > 45 ? Color.Orange : Color.FromArgb(230, 80, 80);
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (Pen back = new Pen(surface, 10)) e.Graphics.DrawEllipse(back, 8, 8, 96, 96);
                using (Pen front = new Pen(c, 10)) e.Graphics.DrawArc(front, 8, 8, 96, 96, -90, score * 3.6f);
                TextRenderer.DrawText(e.Graphics, scanned ? score.ToString() : "?", new Font("Segoe UI Semibold", 22), ring.ClientRectangle, fg,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            };
            top.Controls.Add(ring);
        }

        void Details(Item i)
        {
            string text = T("NE KONTROL EDİLİR / YAPILIR", "WHAT IS CHECKED / DONE") + "\r\n" + T(i.DescTr, i.DescEn)
                + "\r\n\r\n" + T("ÇALIŞTIRILACAK İŞLEM", "ACTION THAT WILL RUN") + "\r\n" + i.How
                + "\r\n\r\n" + T("BULGULAR VE İŞLEM KAYDI", "FINDINGS AND ACTION LOG") + "\r\n"
                + (i.Notes.Count == 0 ? T("Henüz kayıt yok. Önce tarayın.", "No records yet. Scan first.") : string.Join("\r\n", i.Notes.ToArray()));
            using (Form f = new Form())
            {
                f.Text = T(i.Tr, i.En); f.Size = new Size(720, 500); f.StartPosition = FormStartPosition.CenterParent;
                TextBox b = new TextBox { Multiline = true, ReadOnly = true, Dock = DockStyle.Fill, ScrollBars = ScrollBars.Vertical,
                    BorderStyle = BorderStyle.None, BackColor = surface, ForeColor = fg, Font = Font, Text = text };
                f.Controls.Add(b); b.Select(0, 0); f.ShowDialog(this);
            }
        }

        void Deep(string cat, string t, string e, string dt, string de, string how, bool manual, Func<State> s, Func<bool> f)
        {
            Add(cat, t, e, dt, de, s, f);
            items[items.Count - 1].How = how;
            items[items.Count - 1].Manual = manual;
        }

        bool Open(string target) { Process.Start(target); return true; }

        int Events(string logName, string query, int days)
        {
            string q = "*[System[(" + query + ") and TimeCreated[timediff(@SystemTime) <= " + (days * 86400000L) + "]]]";
            EventLogQuery eq = new EventLogQuery(logName, PathType.LogName, q);
            eq.ReverseDirection = true;
            int n = 0;
            using (EventLogReader r = new EventLogReader(eq))
                for (EventRecord x = r.ReadEvent(); x != null && n < 30; x = r.ReadEvent())
                {
                    string who = x.Properties.Count > 0 ? Convert.ToString(x.Properties[0].Value) : "";
                    Log(x.TimeCreated + "  ID " + x.Id + "  " + who);
                    n++;
                }
            return n;
        }

        State UnusedApps()
        {
            string pf = Path.Combine(Environment.GetEnvironmentVariable("SystemRoot"), "Prefetch");
            Dictionary<string, DateTime> used = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
            foreach (FileInfo f in new DirectoryInfo(pf).GetFiles("*.pf"))
            {
                int dash = f.Name.LastIndexOf('-');
                if (dash < 0) continue;
                string name = f.Name.Substring(0, dash);
                if (!used.ContainsKey(name) || used[name] < f.LastWriteTime) used[name] = f.LastWriteTime;
            }
            if (used.Count == 0) { Log(T("Kullanım verisi yok (Prefetch boş).", "No usage data (Prefetch is empty).")); return State.Optional; }
            int found = 0;
            string key = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";
            foreach (RegistryKey hive in new[] { Registry.LocalMachine, Registry.CurrentUser })
                foreach (string path in new[] { key, key.Replace("SOFTWARE", @"SOFTWARE\WOW6432Node") })
                    using (RegistryKey root = hive.OpenSubKey(path))
                    {
                        if (root == null) continue;
                        foreach (string sub in root.GetSubKeyNames())
                            using (RegistryKey k = root.OpenSubKey(sub))
                            {
                                try
                                {
                                    string name = k.GetValue("DisplayName") as string, loc = k.GetValue("InstallLocation") as string;
                                    if (name == null || string.IsNullOrEmpty(loc) || !Directory.Exists(loc.Trim('"'))) continue;
                                    string[] exes = Directory.GetFiles(loc.Trim('"'), "*.exe");
                                    bool recent = false;
                                    foreach (string x in exes)
                                    {
                                        DateTime d;
                                        if (used.TryGetValue(Path.GetFileName(x), out d) && d > DateTime.Now.AddDays(-90)) recent = true;
                                    }
                                    if (exes.Length > 0 && !recent) { Log(T("Kullanılmıyor olabilir: ", "Possibly unused: ") + name); found++; }
                                }
                                catch { }
                            }
                    }
            return found > 0 ? State.Problem : State.Ok;
        }

        void DefineDeep()
        {
            Deep("sys", "Kullanılmayan uygulamalar", "Unused applications",
                "Son 90 günde çalıştığına dair iz bulunmayan programları listeler. Tahmindir; silmeden önce kontrol edin.",
                "Lists programs with no sign of running in 90 days. An estimate; verify before removing.",
                "Kayıt defteri + Prefetch (salt okunur). Onar: Uygulamalar ekranını açar, hiçbir şeyi kendiliğinden silmez.\r\nRead only. Repair opens the Apps screen; nothing is removed automatically.",
                true, UnusedApps, delegate { return Open("ms-settings:appsfeatures"); });
            Deep("sys", "Uygulama çökmeleri", "Application crashes", "Son 7 gündeki çökme kayıtlarını listeler.", "Lists crashes from the last 7 days.",
                "Application olay günlüğü, ID 1000 ve 1002. Onar: Güvenilirlik İzleyicisi açılır.\r\nOpens Reliability Monitor.",
                true, delegate { return Events("Application", "EventID=1000 or EventID=1002", 7) > 0 ? State.Problem : State.Ok; },
                delegate { Process.Start("perfmon.exe", "/rel"); return true; });
            Deep("sys", "Mavi ekran ve ani kapanma", "Blue screens and sudden shutdowns", "Son 30 günü inceler.", "Checks the last 30 days.",
                "System olay günlüğü, Kernel-Power 41 ve BugCheck 1001. Onar: Bellek Tanılama açılır.\r\nOpens Memory Diagnostic.",
                true, delegate { return Events("System", "(EventID=41 and Provider[@Name='Microsoft-Windows-Kernel-Power']) or (EventID=1001 and Provider[@Name='Microsoft-Windows-WER-SystemErrorReporting'])", 30) > 0 ? State.Problem : State.Ok; },
                delegate { return Open("mdsched.exe"); });
            Deep("sys", "Başlamayan hizmetler", "Failed services", "Otomatik olması gerekirken hata verip duran hizmetleri bulur.", "Finds automatic services that stopped with an error.",
                "WMI Win32_Service sorgusu. Onar: bulunan her hizmet için net start.\r\nRuns net start for each one.",
                false, delegate { return Failed().Count > 0 ? State.Problem : State.Ok; },
                delegate { bool ok = true; foreach (string s in Failed()) ok = Cmd("net start \"" + s + "\"") && ok; return ok; });
            Deep("sys", "Başlangıç programları", "Startup programs", "Açılışta çalışan programları listeler.", "Lists programs that run at startup.",
                "Run kayıt anahtarları. Onar: Başlangıç ayarları açılır.\r\nOpens Startup settings.",
                true, delegate {
                    int n = 0;
                    foreach (RegistryKey hive in new[] { Registry.LocalMachine, Registry.CurrentUser })
                        using (RegistryKey k = hive.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run"))
                            if (k != null) foreach (string v in k.GetValueNames()) { Log(v + " = " + k.GetValue(v)); n++; }
                    return n > 8 ? State.Problem : State.Ok; },
                delegate { return Open("ms-settings:startupapps"); });
            Deep("sys", "Virüs taraması", "Virus scan", "Microsoft Defender hızlı taraması yapar.", "Runs a Microsoft Defender quick scan.",
                "MpCmdRun.exe -Scan -ScanType 1", false, delegate { return State.Optional; },
                delegate { return Cmd("\"%ProgramFiles%\\Windows Defender\\MpCmdRun.exe\" -Scan -ScanType 1"); });
        }

        List<string> Failed()
        {
            List<string> r = new List<string>();
            using (ManagementObjectSearcher q = new ManagementObjectSearcher("SELECT Name, DisplayName, ExitCode FROM Win32_Service WHERE StartMode='Auto' AND State='Stopped' AND ExitCode<>0 AND ExitCode<>1077"))
                foreach (ManagementObject o in q.Get()) { r.Add((string)o["Name"]); Log(o["DisplayName"] + " (" + o["ExitCode"] + ")"); }
            return r;
        }

        static string Meaning(object code)
        {
            switch (Convert.ToInt32(code))
            {
                case 1: return T("yapılandırılmamış", "not configured");
                case 10: return T("aygıt başlatılamıyor", "device cannot start");
                case 22: return T("devre dışı", "disabled");
                case 28: return T("sürücü yüklü değil", "driver not installed");
                case 31: return T("sürücü yüklenemiyor", "driver cannot load");
                case 43: return T("aygıt hata bildirdi", "device reported a problem");
                default: return T("hata kodu ", "error code ") + code;
            }
        }
    }
}
