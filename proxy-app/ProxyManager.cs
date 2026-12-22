using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;

public class ProxyItem
{
    public string Host;
    public string Port;
    public string Display;
    public override string ToString() { return Display; }
}

// لوحة رسوم متحركة: رادار/مؤشر حركة حسب الحالة
public class RadarPanel : Control
{
    public int Phase = 0;
    public int Mode = 0; // 0 = غير متصل، 1 = جاري الاتصال، 2 = متصل
    public RadarPanel()
    {
        DoubleBuffered = true;
        BackColor = Color.FromArgb(38, 44, 58);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int cx = 52;
        int cy = Height / 2;
        if (Mode == 2)
        {
            for (int i = 0; i < 3; i++)
            {
                int r = ((Phase * 2 + i * 28) % 84);
                if (r < 4) continue;
                int alpha = 200 - r * 2;
                if (alpha < 12) alpha = 12;
                using (Pen p = new Pen(Color.FromArgb(alpha, 60, 220, 140), 3))
                    g.DrawEllipse(p, cx - r, cy - r, r * 2, r * 2);
            }
            using (SolidBrush b = new SolidBrush(Color.FromArgb(60, 220, 140)))
                g.FillEllipse(b, cx - 8, cy - 8, 16, 16);
        }
        else if (Mode == 1)
        {
            using (Pen p = new Pen(Color.FromArgb(255, 170, 60), 5))
            {
                int start = (Phase * 15) % 360;
                g.DrawArc(p, cx - 30, cy - 30, 60, 60, start, 270);
            }
            double pulse = 0.5 + 0.5 * Math.Sin(Phase * 0.3);
            int rr = (int)(6 + 4 * pulse);
            using (SolidBrush b = new SolidBrush(Color.FromArgb(255, 170, 60)))
                g.FillEllipse(b, cx - rr, cy - rr, rr * 2, rr * 2);
        }
        else
        {
            using (Pen p = new Pen(Color.FromArgb(120, 130, 145), 2))
            {
                int[] radii = new int[] { 18, 34, 50 };
                foreach (int r in radii) g.DrawEllipse(p, cx - r, cy - r, r * 2, r * 2);
            }
            using (SolidBrush b = new SolidBrush(Color.FromArgb(120, 130, 145)))
                g.FillEllipse(b, cx - 6, cy - 6, 12, 12);
        }
        using (Pen lp = new Pen(Color.FromArgb(70, 80, 100), 2))
        {
            g.DrawLine(lp, 125, cy - 16, Width - 30, cy - 16);
            g.DrawLine(lp, 125, cy, Width - 60, cy);
            g.DrawLine(lp, 125, cy + 16, Width - 30, cy + 16);
        }
    }
}

public class MainForm : Form
{
    private TextBox txtToken;
    private Label lblState;
    private Label lblActiveHost, lblActiveExit, lblActiveUpdated;
    private Label lblStatus;
    private Button btnConnect, btnDisconnect;
    private RadarPanel radar;
    private Timer timer;
    private Timer animTimer;
    private int animPhase = 0;
    private bool refreshing = false;
    private bool isConnected = false;

    private const string OwnerRepo = "Sweetcoinss/gh-proxy-server";
    private const string WorkflowId = "464394160";
    private const string ProxyUser = "global";
    private const string ProxyPass = "s5GDLKrzLax8r829Bt2K";
    // ملاحظة: ماكاينش Token مضمن في التطبيق - المستخدم كيلصق التوكن ديالو بنفسو ملي يفتح التطبيق

    private Color cBtnConnect = Color.FromArgb(34, 160, 90);
    private Color cBtnDisconnect = Color.FromArgb(200, 60, 60);

    private List<string> inProgressRunIds = new List<string>();
    private List<string> cancelledRunIds = new List<string>();
    private string latestRunId = "";
    private bool renewInProgress = false;
    private string renewTargetRunId = "";

    [DllImport("wininet.dll", SetLastError = true)]
    private static extern bool InternetSetOption(IntPtr hInternet, int dwOption, IntPtr lpBuffer, int dwBufferLength);

    private static Color C(int r, int g, int b) { return Color.FromArgb(r, g, b); }

    public MainForm()
    {
        Text = "Proxy Manager - مدير البروكسي العالمي";
        ClientSize = new Size(780, 580);
        Font = new Font("Segoe UI", 11);
        BackColor = C(32, 36, 46);
        ForeColor = Color.White;
        StartPosition = FormStartPosition.CenterScreen;
        Opacity = 0.0;

        Label lblTitle = new Label();
        lblTitle.Text = "مدير البروكسي العالمي";
        lblTitle.Font = new Font("Segoe UI", 18, FontStyle.Bold);
        lblTitle.ForeColor = Color.White;
        lblTitle.Location = new Point(20, 12);
        lblTitle.Size = new Size(720, 38);
        Controls.Add(lblTitle);

        Label lblTok = new Label();
        lblTok.Text = "GitHub Token:";
        lblTok.ForeColor = C(180, 190, 205);
        lblTok.Location = new Point(20, 58);
        lblTok.Size = new Size(110, 25);
        Controls.Add(lblTok);

        txtToken = new TextBox();
        txtToken.Text = "";
        txtToken.UseSystemPasswordChar = true;
        txtToken.BackColor = C(45, 52, 68);
        txtToken.ForeColor = Color.White;
        txtToken.BorderStyle = BorderStyle.FixedSingle;
        txtToken.Location = new Point(135, 56);
        txtToken.Size = new Size(620, 26);
        Controls.Add(txtToken);

        lblState = new Label();
        lblState.Text = "غير متصل";
        lblState.Font = new Font("Segoe UI", 17, FontStyle.Bold);
        lblState.BackColor = Color.Firebrick;
        lblState.ForeColor = Color.White;
        lblState.TextAlign = ContentAlignment.MiddleCenter;
        lblState.Location = new Point(20, 92);
        lblState.Size = new Size(735, 48);
        Controls.Add(lblState);

        radar = new RadarPanel();
        radar.Location = new Point(20, 150);
        radar.Size = new Size(735, 90);
        Controls.Add(radar);

        Panel card = new Panel();
        card.BackColor = C(38, 44, 58);
        card.Location = new Point(20, 252);
        card.Size = new Size(735, 115);
        Controls.Add(card);

        Label lblCardTitle = new Label();
        lblCardTitle.Text = "البروكسي النشط";
        lblCardTitle.Font = new Font("Segoe UI", 11, FontStyle.Bold);
        lblCardTitle.ForeColor = C(120, 200, 255);
        lblCardTitle.Location = new Point(15, 10);
        lblCardTitle.Size = new Size(400, 25);
        card.Controls.Add(lblCardTitle);

        lblActiveHost = new Label();
        lblActiveHost.Text = "لا يوجد بروكسي نشط";
        lblActiveHost.Font = new Font("Consolas", 14, FontStyle.Bold);
        lblActiveHost.ForeColor = Color.White;
        lblActiveHost.Location = new Point(15, 38);
        lblActiveHost.Size = new Size(705, 28);
        card.Controls.Add(lblActiveHost);

        lblActiveExit = new Label();
        lblActiveExit.Text = "";
        lblActiveExit.Font = new Font("Segoe UI", 11);
        lblActiveExit.ForeColor = C(170, 220, 180);
        lblActiveExit.Location = new Point(15, 70);
        lblActiveExit.Size = new Size(705, 25);
        card.Controls.Add(lblActiveExit);

        lblActiveUpdated = new Label();
        lblActiveUpdated.Text = "";
        lblActiveUpdated.Font = new Font("Segoe UI", 10);
        lblActiveUpdated.ForeColor = C(150, 160, 175);
        lblActiveUpdated.Location = new Point(15, 92);
        lblActiveUpdated.Size = new Size(705, 22);
        card.Controls.Add(lblActiveUpdated);

        btnConnect = MakeButton("اتصال", cBtnConnect);
        btnConnect.Location = new Point(20, 382);
        btnConnect.Size = new Size(360, 55);
        btnConnect.Click += new EventHandler(OnConnectBtn);
        Controls.Add(btnConnect);

        btnDisconnect = MakeButton("قطع الاتصال", cBtnDisconnect);
        btnDisconnect.Location = new Point(395, 382);
        btnDisconnect.Size = new Size(360, 55);
        btnDisconnect.Click += new EventHandler(OnDisconnectBtn);
        Controls.Add(btnDisconnect);

        lblStatus = new Label();
        lblStatus.Text = "الصق GitHub Token ديالك في الخانة أعلاه باش يخدم التطبيق";
        lblStatus.ForeColor = C(180, 190, 205);
        lblStatus.Location = new Point(20, 450);
        lblStatus.Size = new Size(735, 110);
        Controls.Add(lblStatus);

        timer = new Timer();
        timer.Interval = 15000;
        timer.Tick += delegate { if (!refreshing) { try { RefreshList(); } catch { } } };
        timer.Start();

        animTimer = new Timer();
        animTimer.Interval = 50;
        animTimer.Tick += delegate { AnimTick(); };
        animTimer.Start();

        this.Shown += new EventHandler(OnShown);
    }

    private Button MakeButton(string text, Color bg)
    {
        Button b = new Button();
        b.Text = text;
        b.Font = new Font("Segoe UI", 16, FontStyle.Bold);
        b.BackColor = bg;
        b.ForeColor = Color.White;
        b.FlatStyle = FlatStyle.Flat;
        b.FlatAppearance.BorderSize = 0;
        b.UseVisualStyleBackColor = false;
        Color hover = Color.FromArgb(Math.Min(255, bg.R + 35), Math.Min(255, bg.G + 35), Math.Min(255, bg.B + 35));
        b.MouseEnter += delegate { b.BackColor = hover; };
        b.MouseLeave += delegate { b.BackColor = bg; };
        return b;
    }

    private void AnimTick()
    {
        if (Opacity < 1.0) Opacity = Math.Min(1.0, Opacity + 0.08);
        animPhase++;
        if (radar != null) { radar.Phase = animPhase; radar.Invalidate(); }
        double t = Math.Sin(animPhase * 0.15);
        if (renewInProgress && !isConnected)
        {
            int g = (int)(150 + 55 * t);
            lblState.BackColor = Color.FromArgb(255, g, 40);
        }
        else if (isConnected)
        {
            int g2 = (int)(175 + 25 * t);
            lblState.BackColor = Color.FromArgb(30, g2, 95);
        }
    }

    private void OnShown(object sender, EventArgs e)
    {
        try { RefreshList(); } catch (Exception ex) { SetStatus("خطأ في التحميل التلقائي: " + ex.Message); }
    }

    private void SetStatus(string s) { lblStatus.Text = s; }

    private string ApiGet(string url, string accept)
    {
        HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
        req.Method = "GET";
        req.Headers.Add("Authorization", "Bearer " + txtToken.Text.Trim());
        req.Accept = accept;
        req.UserAgent = "ProxyManager";
        req.Timeout = 20000;
        using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
        using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
            return sr.ReadToEnd();
    }

    private void ApiPost(string url)
    {
        HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
        req.Method = "POST";
        req.Headers.Add("Authorization", "Bearer " + txtToken.Text.Trim());
        req.Accept = "application/vnd.github+json";
        req.UserAgent = "ProxyManager";
        req.ContentLength = 0;
        req.Timeout = 20000;
        using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse()) { }
    }

    private void ApiPostJson(string url, string json)
    {
        HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
        req.Method = "POST";
        req.Headers.Add("Authorization", "Bearer " + txtToken.Text.Trim());
        req.Accept = "application/vnd.github+json";
        req.ContentType = "application/json";
        req.UserAgent = "ProxyManager";
        req.Timeout = 20000;
        byte[] body = Encoding.UTF8.GetBytes(json);
        req.ContentLength = body.Length;
        using (Stream s = req.GetRequestStream()) s.Write(body, 0, body.Length);
        using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse()) { }
    }

    private void UpdateStateDisplay()
    {
        if (lblState == null) return;
        if (renewInProgress && !isConnected)
        {
            lblState.Text = "جاري الاتصال...";
            lblState.BackColor = Color.DarkOrange;
            if (radar != null) radar.Mode = 1;
            return;
        }
        if (isConnected)
        {
            lblState.Text = "متصل";
            lblState.BackColor = Color.MediumSeaGreen;
            if (radar != null) radar.Mode = 2;
        }
        else
        {
            lblState.Text = "غير متصل";
            lblState.BackColor = Color.Firebrick;
            if (radar != null) radar.Mode = 0;
        }
    }

    private string ReadSystemProxy()
    {
        try
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\InternetSettings"))
            {
                if (key == null) return "";
                object en = key.GetValue("ProxyEnable");
                object srv = key.GetValue("ProxyServer");
                if (en != null && (int)en == 1 && srv != null) return srv.ToString();
            }
        }
        catch { }
        return "";
    }

    private void RefreshList()
    {
        if (refreshing) return;
        refreshing = true;
        Cursor = Cursors.WaitCursor;
        string activeRunId = "";
        ProxyItem activeItem = null;
        try
        {
            lblActiveHost.Text = "لا يوجد بروكسي نشط";
            lblActiveExit.Text = "";
            lblActiveUpdated.Text = "";

            string status = null;
            try
            {
                status = ApiGet("https://api.github.com/repos/" + OwnerRepo + "/contents/proxy-live/status.txt?ref=proxy-live",
                                "application/vnd.github.raw+json");
            }
            catch (Exception ex)
            {
                SetStatus("تعذر جلب حالة البروكسي: " + ex.Message);
            }

            if (status != null)
            {
                activeRunId = RegexMatch(status, "RUN_ID=([^\\r\\n]+)");
                string pubIp = RegexMatch(status, "PUBLIC_IP=([^\\r\\n]+)");
                string updated = RegexMatch(status, "UPDATED=([^\\r\\n]+)");
                Match m = Regex.Match(status, "tcp://([^:\\s/]+):(\\d+)");
                if (m.Success)
                {
                    activeItem = new ProxyItem();
                    activeItem.Host = m.Groups[1].Value;
                    activeItem.Port = m.Groups[2].Value;
                    activeItem.Display = activeItem.Host + ":" + activeItem.Port;
                    lblActiveHost.Text = activeItem.Host + ":" + activeItem.Port;
                    lblActiveExit.Text = "خروج الرنر: " + pubIp;
                    lblActiveUpdated.Text = "آخر تحديث: " + updated;
                }
            }

            string runInfo = "";
            string runErr = "";
            int pendingCount = 0;
            try
            {
                string runsJson = ApiGet("https://api.github.com/repos/" + OwnerRepo + "/actions/workflows/" + WorkflowId + "/runs?per_page=10",
                                         "application/vnd.github+json");
                Regex runRx = new Regex("\"id\"\\s*:\\s*(\\d+)\\s*,\\s*\"name\"\\s*:\\s*\"[^\"]*\".*?\"status\"\\s*:\\s*\"([^\"]+)\".*?\"created_at\"\\s*:\\s*\"([^\"]+)\"", RegexOptions.Singleline);
                latestRunId = "";
                inProgressRunIds.Clear();
                foreach (Match rm in runRx.Matches(runsJson))
                {
                    if (latestRunId == "") latestRunId = rm.Groups[1].Value;
                    string rStatus = rm.Groups[2].Value;
                    if (rStatus != "completed")
                    {
                        inProgressRunIds.Add(rm.Groups[1].Value);
                        if (rm.Groups[1].Value != activeRunId) pendingCount++;
                        if (renewInProgress && renewTargetRunId == "" && !cancelledRunIds.Contains(rm.Groups[1].Value))
                            renewTargetRunId = rm.Groups[1].Value;
                    }
                }
                if (runInfo == "")
                {
                    Match idm = Regex.Match(runsJson, "\"id\"\\s*:\\s*(\\d+)");
                    Match stm = Regex.Match(runsJson, "\"status\"\\s*:\\s*\"([^\"]+)\"");
                    if (idm.Success && stm.Success) runInfo = idm.Groups[1].Value + " (" + stm.Groups[1].Value + ")";
                }
            }
            catch (Exception ex)
            {
                runErr = ex.Message;
            }

            isConnected = (activeItem != null && ReadSystemProxy() == activeItem.Host + ":" + activeItem.Port);
            UpdateStateDisplay();

            if (renewInProgress && activeItem != null && renewTargetRunId != "" && activeRunId == renewTargetRunId)
            {
                renewInProgress = false;
                ConnectToProxy(activeItem);
                return;
            }

            if (renewInProgress)
                SetStatus("جاري الاتصال: مراقبة Run " + (renewTargetRunId == "" ? "(...)" : renewTargetRunId) + " - غادي نتصل تلقائياً ملي يولي نشط | في الطريق: " + pendingCount + (runErr != "" ? " | خطأ Runs: " + runErr : ""));
            else if (activeItem == null && pendingCount == 0)
                SetStatus("لا يوجد بروكسي نشط حالياً - اضغط اتصال | آخر Run: " + runInfo + (runErr != "" ? " | خطأ Runs: " + runErr : ""));
            else if (activeItem == null)
                SetStatus("كاين " + pendingCount + " بروكسي في الطريق قيد الإنشاء | آخر Run: " + runInfo);
            else
                SetStatus("نشط: 1 | في الطريق: " + pendingCount + " | آخر Run: " + runInfo + (runErr != "" ? " | خطأ Runs: " + runErr : ""));
        }
        finally
        {
            Cursor = Cursors.Default;
            refreshing = false;
            if (timer != null) timer.Interval = renewInProgress ? 2000 : 15000;
        }
    }

    private string RegexMatch(string text, string pattern)
    {
        Match m = Regex.Match(text, pattern);
        return m.Success ? m.Groups[1].Value.Trim() : "?";
    }

    private void NotifyProxyChanged()
    {
        InternetSetOption(IntPtr.Zero, 39, IntPtr.Zero, 0);
        InternetSetOption(IntPtr.Zero, 37, IntPtr.Zero, 0);
    }

    private void ConnectToProxy(ProxyItem item)
    {
        try
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\InternetSettings"))
            {
                key.SetValue("ProxyEnable", 1, RegistryValueKind.DWord);
                key.SetValue("ProxyServer", item.Host + ":" + item.Port);
                key.SetValue("ProxyOverride", "localhost;127.*;10.*;172.16.*;192.168.*;<local>");
            }
            NotifyProxyChanged();
            isConnected = true;
            UpdateStateDisplay();
        }
        catch (Exception ex)
        {
            SetStatus("خطأ في ضبط بروكسي ويندوز: " + ex.Message);
            return;
        }

        string exitIp = "";
        try
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create("https://api.ipify.org");
            req.Proxy = new WebProxy("http://" + item.Host + ":" + item.Port, true);
            req.Proxy.Credentials = new NetworkCredential(ProxyUser, ProxyPass);
            req.Timeout = 20000;
            req.UserAgent = "ProxyManager";
            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            using (StreamReader sr = new StreamReader(resp.GetResponseStream()))
                exitIp = sr.ReadToEnd().Trim();
        }
        catch (Exception ex) { exitIp = "(فشل الاختبار: " + ex.Message + ")"; }

        SetStatus("تم الاتصال! البروكسي: " + item.Host + ":" + item.Port + " | الخروج: " + exitIp);
    }

    private void ClearSystemProxy()
    {
        try
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\InternetSettings"))
            {
                key.SetValue("ProxyEnable", 0, RegistryValueKind.DWord);
            }
            NotifyProxyChanged();
        }
        catch { }
    }

    private void OnDisconnectBtn(object sender, EventArgs e)
    {
        try
        {
            Cursor = Cursors.WaitCursor;
            if (inProgressRunIds.Count == 0) RefreshList();
            int ok = 0;
            List<string> targets = new List<string>(inProgressRunIds);
            foreach (string runId in targets)
            {
                try
                {
                    ApiPost("https://api.github.com/repos/" + OwnerRepo + "/actions/runs/" + runId + "/cancel");
                    ok++;
                }
                catch { }
            }
            ClearSystemProxy();
            renewInProgress = false;
            renewTargetRunId = "";
            isConnected = false;
            UpdateStateDisplay();
            SetStatus("تم قطع الاتصال وإلغاء " + ok + " Workflow شغال - الحالة: غير متصل");
            Cursor = Cursors.Default;
            RefreshList();
        }
        catch (Exception ex) { SetStatus("خطأ في قطع الاتصال: " + ex.Message); Cursor = Cursors.Default; }
    }

    private void OnConnectBtn(object sender, EventArgs e)
    {
        if (isConnected)
        {
            SetStatus("انت متصل بالفعل");
            return;
        }
        try
        {
            Cursor = Cursors.WaitCursor;
            SetStatus("الاتصال: التحقق من البروكسي الحالي...");
            if (inProgressRunIds.Count == 0) RefreshList();
            if (isConnected)
            {
                SetStatus("انت متصل بالفعل");
                Cursor = Cursors.Default;
                return;
            }

            cancelledRunIds.Clear();
            int cancelled = 0;
            List<string> targets = new List<string>(inProgressRunIds);
            foreach (string runId in targets)
            {
                try
                {
                    ApiPost("https://api.github.com/repos/" + OwnerRepo + "/actions/runs/" + runId + "/cancel");
                    cancelledRunIds.Add(runId);
                    cancelled++;
                }
                catch { cancelledRunIds.Add(runId); }
            }
            ClearSystemProxy();

            SetStatus("تم إلغاء " + cancelled + " Workflow قديم - تشغيل واحد جديد...");
            ApiPostJson("https://api.github.com/repos/" + OwnerRepo + "/actions/workflows/" + WorkflowId + "/dispatches", "{\"ref\":\"main\"}");

            renewInProgress = true;
            renewTargetRunId = "";
            UpdateStateDisplay();
            SetStatus("تم تشغيل بروكسي جديد - مراقبة... غادي نتصل تلقائياً ملي يولي نشط");
            Cursor = Cursors.Default;
            RefreshList();
        }
        catch (Exception ex)
        {
            SetStatus("خطأ في الاتصال: " + ex.Message);
            Cursor = Cursors.Default;
        }
    }

    [STAThread]
    public static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new MainForm());
    }
}
