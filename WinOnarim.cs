using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Management;
using System.Net;
using System.ServiceProcess;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace WinOnarim
{
    enum State { Unknown, Ok, Problem, Optional, Fixed, Failed }

    class Item
    {
        public string Cat, Tr, En, DescTr, DescEn;
        public Func<State> Scan;
        public Func<bool> Fix;
        public State State;
        public Panel Card;
        public string How = "";
        public bool Manual;
        public List<string> Notes = new List<string>();
        public LinkLabel More;
        public CheckBox Box;
        public Label Desc, Status;
    }

    partial class MainForm : Form
    {
        static bool tr = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "tr";
        static int theme = 0;
        static readonly string Settings = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WinOnarim.txt");

        List<Item> items = new List<Item>();
        Panel side = new Panel(), top = new Panel();
        FlowLayoutPanel list = new FlowLayoutPanel(), nav = new FlowLayoutPanel();
        TextBox log = new TextBox();
        Label title = new Label(), summary = new Label();
        Button all, scan, fix, win;
        ComboBox lang = new ComboBox(), skin = new ComboBox();
        ProgressBar bar = new ProgressBar();
        string filter = "all";
        bool busy, filling;
        Color bg, surface, fg, muted, accent;

        static string T(string t, string e) { return tr ? t : e; }

        public MainForm()
        {
            LoadSettings();
            Text = "WinOnarim";
            Font = new Font("Segoe UI", 10);
            Size = new Size(1080, 740);
            MinimumSize = new Size(980, 640);
            StartPosition = FormStartPosition.CenterScreen;

            list.Dock = DockStyle.Fill; list.AutoScroll = true; list.Padding = new Padding(16, 8, 0, 8);
            list.FlowDirection = FlowDirection.TopDown; list.WrapContents = false;
            list.Resize += delegate { SizeCards(); };
            log.Dock = DockStyle.Bottom; log.Height = 150; log.Multiline = true; log.ReadOnly = true;
            log.ScrollBars = ScrollBars.Vertical; log.BorderStyle = BorderStyle.None; log.Font = new Font("Consolas", 9);
            bar.Dock = DockStyle.Bottom; bar.Height = 4;

            top.Dock = DockStyle.Top; top.Height = 130;
            title.SetBounds(20, 12, 520, 36); title.Font = new Font("Segoe UI Semibold", 18);
            summary.SetBounds(22, 50, 520, 24);
            all = Btn(20, 82, 200, delegate { Run(true, true); });
            scan = Btn(232, 82, 150, delegate { Run(true, false); });
            fix = Btn(394, 82, 180, delegate { Run(false, true); });
            top.Controls.AddRange(new Control[] { title, summary, all, scan, fix });
            AddRing();

            side.Dock = DockStyle.Left; side.Width = 210;
            nav.SetBounds(10, 20, 190, 230); nav.FlowDirection = FlowDirection.TopDown;
            foreach (string c in new[] { "all", "net", "sys", "dev" })
            {
                string key = c;
                Button b = Btn(0, 0, 184, delegate { filter = key; Apply(); });
                b.Tag = key; b.TextAlign = ContentAlignment.MiddleLeft; nav.Controls.Add(b);
            }
            win = Btn(13, 260, 184, delegate { Process.Start("ms-settings:troubleshoot"); });
            lang.SetBounds(13, 320, 184, 28); skin.SetBounds(13, 360, 184, 28);
            lang.DropDownStyle = skin.DropDownStyle = ComboBoxStyle.DropDownList;
            lang.FlatStyle = skin.FlatStyle = FlatStyle.Flat;
            lang.Items.AddRange(new object[] { "Türkçe", "English" });
            lang.SelectedIndex = tr ? 0 : 1;
            lang.SelectedIndexChanged += delegate { if (!filling) { tr = lang.SelectedIndex == 0; Apply(); Save(); } };
            skin.SelectedIndexChanged += delegate { if (!filling) { theme = skin.SelectedIndex; Apply(); Save(); } };
            side.Controls.AddRange(new Control[] { nav, win, lang, skin });

            Controls.Add(list); Controls.Add(bar); Controls.Add(log); Controls.Add(top); Controls.Add(side);
            Define();
            string[] how = { "%TEMP% + Windows\\Temp", "ipconfig /flushdns, ipconfig /renew", "netsh winsock reset, netsh int ip reset", "netsh advfirewall set allprofiles state on",
                "sc config wuauserv start= demand, net start wuauserv", "DISM /RestoreHealth, sfc /scannow", "chkdsk /scan", "net start Audiosrv",
                "net stop Spooler, spool\\PRINTERS, net start Spooler", "WMI Win32_PnPEntity, pnputil /scan-devices", "net start w32time, w32tm /resync" };
            for (int n = 0; n < how.Length; n++) items[n].How = how[n];
            DefineDeep();
            foreach (Item i in items) AddCard(i);
            Apply();
            FormClosing += delegate(object s, FormClosingEventArgs e)
            {
                if (busy) { e.Cancel = true; MessageBox.Show(T("İşlem sürerken kapatılamaz.", "Cannot close while working.")); }
            };
        }

        Button Btn(int x, int y, int w, EventHandler click)
        {
            Button b = new Button();
            b.SetBounds(x, y, w, 38); b.FlatStyle = FlatStyle.Flat; b.FlatAppearance.BorderSize = 0;
            b.Cursor = Cursors.Hand; b.Click += click; Round(b, 14);
            return b;
        }

        void Add(string cat, string t, string e, string dt, string de, Func<State> s, Func<bool> f)
        {
            items.Add(new Item { Cat = cat, Tr = t, En = e, DescTr = dt, DescEn = de, Scan = s, Fix = f });
        }

        void Define()
        {
            Add("sys", "Disk alanı", "Disk space", "24 saatten eski geçici dosyaları siler.", "Deletes temp files older than 24 hours.",
                delegate { DriveInfo d = new DriveInfo(Environment.GetEnvironmentVariable("SystemDrive"));
                    return d.AvailableFreeSpace < d.TotalSize / 10 ? State.Problem : State.Ok; },
                delegate { Clean(new DirectoryInfo(Path.GetTempPath()));
                    Clean(new DirectoryInfo(Path.Combine(Environment.GetEnvironmentVariable("SystemRoot"), "Temp"))); return true; });
            Add("net", "DNS ve internet", "DNS and internet", "DNS önbelleğini temizler, IP adresini yeniler.", "Flushes DNS cache and renews the IP address.",
                delegate { try { Dns.GetHostEntry("www.microsoft.com"); return State.Ok; } catch { return State.Problem; } },
                delegate { bool a = Cmd("ipconfig /flushdns"); return Cmd("ipconfig /renew") && a; });
            Add("net", "Ağ bileşenlerini sıfırlama", "Reset network stack", "Winsock ve TCP/IP sıfırlanır. Yeniden başlatma gerekir; özel ağ ayarları silinebilir.", "Resets Winsock and TCP/IP. Restart required; custom network settings may be lost.",
                delegate { return State.Optional; },
                delegate { bool a = Cmd("netsh winsock reset"); return Cmd("netsh int ip reset") && a; });
            Add("net", "Güvenlik duvarı", "Firewall", "Windows Güvenlik Duvarını açar.", "Turns Windows Firewall on.",
                delegate { foreach (string p in new[] { "DomainProfile", "StandardProfile", "PublicProfile" })
                    {
                        object v = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy\" + p, "EnableFirewall", 1);
                        if (v != null && Convert.ToInt32(v) == 0) return State.Problem;
                    }
                    return State.Ok; },
                delegate { return Cmd("netsh advfirewall set allprofiles state on"); });
            Add("sys", "Windows Update", "Windows Update", "Devre dışı kalmış güncelleme hizmetini etkinleştirir.", "Re-enables a disabled update service.",
                delegate { object v = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\wuauserv", "Start", 3);
                    return v == null || Convert.ToInt32(v) == 4 ? State.Problem : State.Ok; },
                delegate { bool a = Cmd("sc config wuauserv start= demand"); return Cmd("net start wuauserv") && a; });
            Add("sys", "Sistem dosyaları", "System files", "DISM ve SFC ile onarır. Uzun sürebilir.", "Repairs with DISM and SFC. May take a long time.",
                delegate { return State.Optional; },
                delegate { bool a = Cmd("DISM /Online /Cleanup-Image /RestoreHealth"); return Run1("sfc.exe", "/scannow", Encoding.Unicode) && a; });
            Add("sys", "Disk hataları", "Disk errors", "Sistem diskini çevrimiçi denetler (chkdsk /scan).", "Checks the system drive online (chkdsk /scan).",
                delegate { return State.Optional; },
                delegate { return Cmd("chkdsk %SystemDrive% /scan"); });
            Add("dev", "Ses hizmeti", "Audio service", "Durmuş ses hizmetini başlatır.", "Starts the stopped audio service.",
                delegate { return Running("Audiosrv") ? State.Ok : State.Problem; },
                delegate { return Cmd("net start Audiosrv"); });
            Add("dev", "Yazdırma kuyruğu", "Print queue", "Bekleyen tüm yazdırma işlerini siler ve hizmeti yeniden başlatır.", "Deletes all pending print jobs and restarts the service.",
                delegate { return Running("Spooler") ? State.Optional : State.Problem; },
                delegate { Cmd("net stop Spooler"); Cmd("del /q /f \"%SystemRoot%\\System32\\spool\\PRINTERS\\*\""); return Cmd("net start Spooler"); });
            Add("dev", "Aygıt sürücüleri", "Device drivers", "Hatalı aygıtları bulur ve donanımı yeniden tarar.", "Finds faulty devices and rescans hardware.",
                delegate {
                    State r = State.Ok;
                    using (ManagementObjectSearcher q = new ManagementObjectSearcher("SELECT Name, ConfigManagerErrorCode FROM Win32_PnPEntity WHERE ConfigManagerErrorCode <> 0"))
                        foreach (ManagementObject o in q.Get()) { Log(T("Aygıt: ", "Device: ") + o["Name"] + ": " + Meaning(o["ConfigManagerErrorCode"])); r = State.Problem; }
                    return r; },
                delegate { return Cmd("pnputil /scan-devices"); });
            Add("sys", "Saat eşitleme", "Clock sync", "Sistem saatini internetten eşitler.", "Syncs the system clock online.",
                delegate { return State.Optional; },
                delegate { Cmd("net start w32time"); return Cmd("w32tm /resync"); });
        }

        static bool Running(string name)
        {
            using (ServiceController s = new ServiceController(name)) return s.Status == ServiceControllerStatus.Running;
        }

        void Clean(DirectoryInfo dir)
        {
            try
            {
                foreach (FileInfo f in dir.GetFiles())
                    try { if (f.LastWriteTime < DateTime.Now.AddDays(-1)) f.Delete(); } catch { }
                foreach (DirectoryInfo d in dir.GetDirectories())
                    if ((d.Attributes & FileAttributes.ReparsePoint) == 0) Clean(d);
            }
            catch { }
        }

        bool Cmd(string command)
        {
            Encoding oem = Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.OEMCodePage);
            return Run1("cmd.exe", "/c " + command, oem);
        }

        bool Run1(string file, string args, Encoding enc)
        {
            Log("> " + (file == "cmd.exe" ? args.Substring(3) : file + " " + args));
            ProcessStartInfo p = new ProcessStartInfo(file, args);
            p.UseShellExecute = false; p.CreateNoWindow = true;
            p.RedirectStandardOutput = true; p.StandardOutputEncoding = enc;
            using (Process x = Process.Start(p))
            {
                string line;
                while ((line = x.StandardOutput.ReadLine()) != null)
                    if (line.Trim().Length > 0) Log(line.Trim());
                x.WaitForExit();
                return x.ExitCode == 0;
            }
        }

        void Log(string s)
        {
            if (InvokeRequired && current != null) current.Notes.Add(s);
            if (InvokeRequired) { BeginInvoke(new Action<string>(Log), s); return; }
            log.AppendText(s + Environment.NewLine);
        }

        void Run(bool doScan, bool doFix)
        {
            if (busy) return;
            busy = true; all.Enabled = scan.Enabled = fix.Enabled = lang.Enabled = skin.Enabled = list.Enabled = false;
            bar.Style = ProgressBarStyle.Marquee;
            Thread t = new Thread(delegate()
            {
                try
                {
                    if (doScan)
                        foreach (Item i in items)
                        {
                            current = i; i.Notes.Clear();
                            try { i.State = i.Scan(); }
                            catch (Exception ex) { i.State = State.Failed; Log(ex.Message); }
                            Item c = i;
                            Invoke((Action)delegate { c.Box.Checked = c.State == State.Problem && !c.Manual; Refresh(c); });
                        }
                    current = null;
                    if (doFix) FixSelected();
                    current = null;
                }
                catch (Exception ex) { Log(ex.Message); }
                Invoke((Action)delegate
                {
                    busy = false; all.Enabled = scan.Enabled = fix.Enabled = lang.Enabled = skin.Enabled = list.Enabled = true;
                    bar.Style = ProgressBarStyle.Blocks; Apply();
                });
            });
            t.IsBackground = true; t.Start();
        }

        bool Ask(string text)
        {
            return (bool)Invoke((Func<bool>)delegate { return MessageBox.Show(this, text, "WinOnarim", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes; });
        }

        void FixSelected()
        {
            List<Item> chosen = items.FindAll(delegate(Item i) { return i.Box.Checked; });
            if (chosen.Count == 0) { Log(T("Onarılacak öğe seçilmedi.", "Nothing selected to repair.")); return; }
            string names = "";
            foreach (Item i in chosen) names += "\n• " + T(i.Tr, i.En) + ": " + T(i.DescTr, i.DescEn) + "\n   " + i.How;
            if (!Ask(T("Şu onarımlar uygulanacak:", "These repairs will run:") + names + "\n\n" + T("Devam edilsin mi?", "Continue?"))) return;
            bool restore = !chosen.Exists(delegate(Item i) { return !i.Manual; }) || Run1("powershell.exe", "-NoProfile -Command \"Checkpoint-Computer -Description WinOnarim -ErrorAction Stop\"", Encoding.Default);
            if (!restore && !Ask(T("Geri yükleme noktası oluşturulamadı. Yine de devam edilsin mi?", "Could not create a restore point. Continue anyway?"))) return;
            foreach (Item i in chosen)
            {
                current = i;
                Log(DateTime.Now.ToString("HH:mm") + "  " + T(i.Tr, i.En) + ": " + T(i.DescTr, i.DescEn));
                try { bool ok = i.Fix(); if (!i.Manual) i.State = ok ? State.Fixed : State.Failed; }
                catch (Exception ex) { i.State = State.Failed; Log(ex.Message); }
                Item c = i;
                Invoke((Action)delegate { c.Box.Checked = false; Refresh(c); });
            }
            Log(T("Bitti. Bilgisayarı yeniden başlatmanız önerilir.", "Done. Restarting the computer is recommended."));
        }

        void AddCard(Item i)
        {
            i.Card = new Panel { Height = 86, Margin = new Padding(0, 0, 0, 8) };
            i.Box = new CheckBox { Bounds = new Rectangle(16, 10, 400, 26), Font = new Font("Segoe UI Semibold", 11) };
            i.Desc = new Label { Location = new Point(33, 40), Height = 30, AutoEllipsis = true };
            i.Status = new Label { Size = new Size(150, 24), TextAlign = ContentAlignment.MiddleRight };
            i.Card.Controls.AddRange(new Control[] { i.Box, i.Status, i.Desc });
            i.More = new LinkLabel { AutoSize = true, LinkBehavior = LinkBehavior.HoverUnderline };
            i.More.LinkClicked += delegate { Details(i); };
            i.Card.Controls.Add(i.More); i.More.BringToFront();
            i.Card.Paint += delegate(object s, PaintEventArgs e) { using (SolidBrush b = new SolidBrush(i.Status.ForeColor)) e.Graphics.FillRectangle(b, 0, 0, 6, i.Card.Height); };
            Round(i.Card, 18);
            list.Controls.Add(i.Card);
        }

        void SizeCards()
        {
            foreach (Item i in items)
            {
                i.Card.Width = list.ClientSize.Width - 36;
                i.Status.Location = new Point(i.Card.Width - 165, 12);
                i.Desc.Width = i.Card.Width - 180; i.Desc.Height = 42;
                i.More.Location = new Point(i.Card.Width - 100, 52);
            }
        }

        void Refresh(Item i)
        {
            string[] t = { "Taranmadı", "Sorun yok", "Sorun bulundu", "İsteğe bağlı", "Onarım tamamlandı", "Başarısız" };
            string[] e = { "Not scanned", "No problem", "Problem found", "Optional", "Repair completed", "Failed" };
            i.Status.Text = tr ? t[(int)i.State] : e[(int)i.State];
            i.Status.ForeColor = i.State == State.Problem || i.State == State.Failed ? Color.FromArgb(225, 80, 80)
                : i.State == State.Ok || i.State == State.Fixed ? Color.FromArgb(40, 160, 100) : muted;
            i.Card.Invalidate(); ring.Invalidate();
        }

        void Apply()
        {
            filling = true;
            skin.Items.Clear();
            skin.Items.AddRange(new object[] { T("Koyu", "Dark"), T("Açık", "Light"), T("Okyanus", "Ocean") });
            skin.SelectedIndex = theme;
            filling = false;
            bg = new[] { Color.FromArgb(28, 30, 36), Color.FromArgb(242, 244, 248), Color.FromArgb(10, 42, 58) }[theme];
            surface = new[] { Color.FromArgb(40, 43, 52), Color.White, Color.FromArgb(18, 60, 80) }[theme];
            fg = theme == 1 ? Color.FromArgb(25, 30, 40) : Color.WhiteSmoke;
            muted = theme == 1 ? Color.FromArgb(95, 105, 120) : Color.FromArgb(165, 180, 195);
            accent = new[] { Color.FromArgb(92, 110, 230), Color.FromArgb(0, 103, 192), Color.FromArgb(0, 140, 150) }[theme];

            BackColor = list.BackColor = top.BackColor = bg; ForeColor = fg;
            side.BackColor = log.BackColor = lang.BackColor = skin.BackColor = surface;
            log.ForeColor = muted; lang.ForeColor = skin.ForeColor = fg;
            title.Text = T("Windows sorun giderici", "Windows troubleshooter");
            all.Text = T("Tara ve onar", "Scan and repair"); scan.Text = T("Yalnızca tara", "Scan only");
            fix.Text = T("Seçilenleri onar", "Repair selected"); win.Text = T("Windows araçları", "Windows tools");
            foreach (Button b in new[] { all, scan, fix, win }) { b.BackColor = b == all ? accent : surface; b.ForeColor = b == all ? Color.White : fg; }
            win.BackColor = bg;
            foreach (Button b in nav.Controls)
            {
                string k = (string)b.Tag;
                b.Text = k == "all" ? T("Tümü", "All") : k == "net" ? T("Ağ", "Network") : k == "sys" ? T("Sistem", "System") : T("Aygıtlar", "Devices");
                b.BackColor = k == filter ? accent : surface; b.ForeColor = k == filter ? Color.White : fg;
            }
            int problems = 0;
            foreach (Item i in items)
            {
                i.Card.Visible = filter == "all" || i.Cat == filter;
                i.Card.BackColor = surface; i.Box.ForeColor = fg; i.Desc.ForeColor = muted;
                i.Box.Text = T(i.Tr, i.En); i.Desc.Text = T(i.DescTr, i.DescEn);
                i.More.Text = T("Ayrıntılar", "Details"); i.More.LinkColor = accent == surface ? fg : theme == 1 ? accent : Color.LightSkyBlue;
                Refresh(i);
                if (i.State == State.Problem) problems++;
            }
            summary.ForeColor = muted;
            summary.Text = T("Bulunan sorun: ", "Problems found: ") + problems;
            SizeCards();
        }

        static void LoadSettings()
        {
            try { string[] a = File.ReadAllText(Settings).Split(';'); tr = a[0] == "tr"; theme = Math.Max(0, Math.Min(2, int.Parse(a[1]))); }
            catch { }
        }

        static void Save()
        {
            try { File.WriteAllText(Settings, (tr ? "tr" : "en") + ";" + theme); } catch { }
        }

        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.Run(new MainForm());
        }
    }
}
