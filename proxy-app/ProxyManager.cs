using System;
using System.Collections.Generic;
using System.Diagnostics;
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

// زر على شكل Pill مع حالات لونية (عادي/مرور/ضغط)
public class PillButton : Button
{
    public Color FillColor = Color.FromArgb(249, 115, 22);
    private bool hover = false;
    private bool pressed = false;
    public PillButton()
    {
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        UseVisualStyleBackColor = false;
        BackColor = Color.FromArgb(248, 248, 250);
        ForeColor = Color.White;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
    }
    private static Color Shift(Color c, int d)
    {
        return Color.FromArgb(Math.Max(0, Math.Min(255, c.R + d)), Math.Max(0, Math.Min(255, c.G + d)), Math.Max(0, Math.Min(255, c.B + d)));
    }
    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; pressed = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs me) { pressed = true; Invalidate(); base.OnMouseDown(me); }
    protected override void OnMouseUp(MouseEventArgs me) { pressed = false; Invalidate(); base.OnMouseUp(me); }
    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Color fill = FillColor;
        if (!Enabled) fill = Shift(fill, 60);
        else if (pressed) fill = Shift(fill, -30);
        else if (hover) fill = Shift(fill, 25);
        int r = Height / 2;
        using (GraphicsPath path = new GraphicsPath())
        {
            path.AddArc(0, 0, r * 2, r * 2, 90, 180);
            path.AddArc(Width - r * 2, 0, r * 2, r * 2, -90, 180);
            path.CloseFigure();
            using (SolidBrush b = new SolidBrush(fill)) g.FillPath(b, path);
        }
        TextRenderer.DrawText(g, Text, Font, ClientRectangle, ForeColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }
}

// لوحة السحابة المتحركة: نقاط حول السحابة + علامة حسب الحالة
public class CloudPanel : Control
{
    public int Phase = 0;
    public int Mode = 0; // 0 = غير متصل، 1 = جاري الاتصال، 2 = متصل
    private static readonly float[][] Dots = new float[][] {
        new float[]{-125,-48}, new float[]{-98,-72}, new float[]{-145,-8}, new float[]{-108,38},
        new float[]{-72,66}, new float[]{-28,84}, new float[]{122,-56}, new float[]{96,-76},
        new float[]{142,-4}, new float[]{112,46}, new float[]{72,72}, new float[]{32,86}
    };
    public CloudPanel()
    {
        DoubleBuffered = true;
        BackColor = Color.FromArgb(248, 248, 250);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int cx = Width / 2;
        int cy = Height / 2;

        Color outline = Mode == 2 ? Color.FromArgb(46, 160, 90) : (Mode == 1 ? Color.FromArgb(249, 115, 22) : Color.FromArgb(90, 95, 105));
        Color fill = Mode == 2 ? Color.FromArgb(232, 248, 240) : (Mode == 1 ? Color.FromArgb(255, 244, 230) : Color.White);

        // النقاط حول السحابة
        double rot = Mode == 1 ? Phase * 0.03 : 0.0;
        double cr = Math.Cos(rot), sr = Math.Sin(rot);
        for (int i = 0; i < Dots.Length; i++)
        {
            double dx = Dots[i][0], dy = Dots[i][1];
            if (Mode == 1) { double nx = dx * cr - dy * sr; double ny = dx * sr + dy * cr; dx = nx; dy = ny; }
            else dy += Math.Sin(Phase * 0.06 + i * 1.3) * 3.0;
            Color dc;
            if (Mode == 2) dc = Color.FromArgb(80, 200, 140);
            else if (Mode == 1) dc = Color.FromArgb(249, 140, 40);
            else dc = (i % 4 == 0) ? Color.FromArgb(220, 70, 70) : (i % 4 == 1 ? Color.FromArgb(150, 155, 165) : (i % 4 == 2 ? Color.FromArgb(245, 180, 180) : Color.FromArgb(110, 115, 125)));
            int rr = 3 + (i % 3);
            using (SolidBrush b = new SolidBrush(dc))
                g.FillEllipse(b, (float)(cx + dx - rr), (float)(cy + dy - rr), rr * 2, rr * 2);
        }

        // جسم السحابة (Spline مغلق)
        float[] rel = new float[] {
            0.14f,0.76f, 0.12f,0.58f, 0.20f,0.40f, 0.34f,0.28f, 0.46f,0.10f, 0.60f,0.08f,
            0.72f,0.18f, 0.82f,0.36f, 0.88f,0.58f, 0.82f,0.76f, 0.64f,0.82f, 0.34f,0.82f
        };
        PointF[] pts = new PointF[rel.Length / 2];
        float bx = cx - 110, by = cy - 58;
        for (int i = 0; i < pts.Length; i++) pts[i] = new PointF(bx + rel[i * 2] * 220f, by + rel[i * 2 + 1] * 116f);
        using (GraphicsPath path = new GraphicsPath())
        {
            PointF[] closed = new PointF[pts.Length + 1];
            Array.Copy(pts, closed, pts.Length);
            closed[pts.Length] = pts[0];
            path.AddCurve(closed, 0.5f);
            using (SolidBrush b = new SolidBrush(fill)) g.FillPath(b, path);
            using (Pen p = new Pen(outline, 5)) { p.LineJoin = LineJoin.Round; g.DrawPath(p, path); }
        }

        // العلامة الداخلية
        if (Mode == 2)
        {
            using (Pen p = new Pen(Color.FromArgb(34, 160, 90), 7))
            {
                p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round;
                PointF[] chk = new PointF[] { new PointF(cx - 22, cy + 1), new PointF(cx - 7, cy + 16), new PointF(cx + 24, cy - 18) };
                g.DrawLines(p, chk);
            }
        }
        else if (Mode == 1)
        {
            using (Pen p = new Pen(Color.FromArgb(249, 115, 22), 6))
            {
                p.StartCap = LineCap.Round; p.EndCap = LineCap.Round;
                int start = (Phase * 12) % 360;
                g.DrawArc(p, cx - 24, cy - 24, 48, 48, start, 270);
            }
            using (SolidBrush b = new SolidBrush(Color.FromArgb(249, 115, 22)))
                g.FillEllipse(b, cx - 5, cy - 5, 10, 10);
        }
        else
        {
            using (Pen p = new Pen(Color.FromArgb(70, 75, 85), 5))
            {
                p.StartCap = LineCap.Round; p.EndCap = LineCap.Round;
                g.DrawLine(p, cx - 14, cy - 14, cx + 14, cy + 14);
                g.DrawLine(p, cx + 14, cy - 14, cx - 14, cy + 14);
            }
        }
    }
}

public class MainForm : Form
{
    private TextBox txtToken;
    private Label lblState, lblSub;
    private Label lblActiveHost, lblActiveExit, lblActiveUpdated;
    private Label lblStatus;
    private PillButton btnMain;
    private CloudPanel cloud;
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

    private List<string> inProgressRunIds = new List<string>();
    private List<string> cancelledRunIds = new List<string>();
    private string latestRunId = "";
    private bool renewInProgress = false;
    private string renewTargetRunId = "";
    private string opencodeSyncedProxy = "";
    private bool opencodeBusy = false;

    [DllImport("wininet.dll", SetLastError = true)]
    private static extern bool InternetSetOption(IntPtr hInternet, int dwOption, IntPtr lpBuffer, int dwBufferLength);

    private static Color C(int r, int g, int b) { return Color.FromArgb(r, g, b); }

    public MainForm()
    {
        Text = "Proxy Manager";
        ClientSize = new Size(560, 640);
        Font = new Font("Segoe UI", 11);
        BackColor = C(248, 248, 250);
        ForeColor = C(33, 37, 41);
        StartPosition = FormStartPosition.CenterScreen;
        Opacity = 0.0;

        Label lblTok = new Label();
        lblTok.Text = "GitHub Token";
        lblTok.Font = new Font("Segoe UI", 10, FontStyle.Bold);
        lblTok.ForeColor = C(120, 128, 140);
        lblTok.Location = new Point(20, 14);
        lblTok.Size = new Size(300, 22);
        Controls.Add(lblTok);

        txtToken = new TextBox();
        txtToken.Text = "";
        txtToken.UseSystemPasswordChar = true;
        txtToken.BackColor = Color.White;
        txtToken.ForeColor = C(33, 37, 41);
        txtToken.BorderStyle = BorderStyle.FixedSingle;
        txtToken.Location = new Point(20, 38);
        txtToken.Size = new Size(520, 28);
        Controls.Add(txtToken);

        cloud = new CloudPanel();
        cloud.Location = new Point(20, 78);
        cloud.Size = new Size(520, 205);
        Controls.Add(cloud);

        lblState = new Label();
        lblState.Text = "غير متصل";
        lblState.Font = new Font("Segoe UI", 26, FontStyle.Bold);
        lblState.ForeColor = C(33, 37, 41);
        lblState.TextAlign = ContentAlignment.MiddleCenter;
        lblState.Location = new Point(20, 292);
        lblState.Size = new Size(520, 42);
        Controls.Add(lblState);

        lblSub = new Label();
        lblSub.Text = "الإنترنت ديالك ماشي خاص";
        lblSub.Font = new Font("Segoe UI", 13);
        lblSub.ForeColor = C(130, 138, 150);
        lblSub.TextAlign = ContentAlignment.MiddleCenter;
        lblSub.Location = new Point(20, 336);
        lblSub.Size = new Size(520, 30);
        Controls.Add(lblSub);

        btnMain = new PillButton();
        btnMain.Text = "اتصال";
        btnMain.Font = new Font("Segoe UI", 15, FontStyle.Bold);
        btnMain.FillColor = C(249, 115, 22);
        btnMain.Location = new Point(160, 378);
        btnMain.Size = new Size(240, 54);
        btnMain.Click += new EventHandler(OnMainBtn);
        Controls.Add(btnMain);

        lblActiveHost = CenterLabel("", new Font("Consolas", 12, FontStyle.Bold), C(33, 37, 41), 102, 452, 26);
        lblActiveExit = CenterLabel("", new Font("Segoe UI", 11), C(34, 160, 90), 20, 480, 24);
        lblActiveUpdated = CenterLabel("", new Font("Segoe UI", 10), C(150, 158, 170), 20, 504, 22);

        lblStatus = new Label();
        lblStatus.Text = "الصق التوكن ديالك في الخانة أعلاه باش يخدم التطبيق";
        lblStatus.Font = new Font("Segoe UI", 10);
        lblStatus.ForeColor = C(150, 158, 170);
        lblStatus.TextAlign = ContentAlignment.MiddleCenter;
        lblStatus.Location = new Point(20, 538);
        lblStatus.Size = new Size(520, 85);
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

    private Label CenterLabel(string text, Font font, Color color, int x, int y, int h)
    {
        Label l = new Label();
        l.Text = text;
        l.Font = font;
        l.ForeColor = color;
        l.TextAlign = ContentAlignment.MiddleCenter;
        l.Location = new Point(x, y);
        l.Size = new Size(520, h);
        Controls.Add(l);
        return l;
    }

    private void AnimTick()
    {
        if (Opacity < 1.0) Opacity = Math.Min(1.0, Opacity + 0.08);
        animPhase++;
        if (cloud != null) { cloud.Phase = animPhase; cloud.Invalidate(); }
        if (renewInProgress && !isConnected && btnMain != null)
        {
            double t = 0.5 + 0.5 * Math.Sin(animPhase * 0.15);
            int g = (int)(160 + 60 * t);
            btnMain.FillColor = Color.FromArgb(255, g, 90);
            btnMain.Invalidate();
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
            lblState.ForeColor = C(215, 110, 10);
            lblSub.Text = "كنشغلو البروكسي وكنتصلو بيه...";
            if (cloud != null) cloud.Mode = 1;
            btnMain.Text = "جاري الاتصال...";
            btnMain.FillColor = C(255, 170, 90);
            btnMain.Enabled = false;
            return;
        }
        btnMain.Enabled = true;
        if (isConnected)
        {
            lblState.Text = "متصل";
            lblState.ForeColor = C(27, 124, 63);
            lblSub.Text = "الإنترنت ديالك و OpenCode خاص ومحمي";
            if (cloud != null) cloud.Mode = 2;
            btnMain.Text = "قطع الاتصال";
            btnMain.FillColor = C(55, 65, 81);
        }
        else
        {
            lblState.Text = "غير متصل";
            lblState.ForeColor = C(33, 37, 41);
            lblSub.Text = "الإنترنت ديالك ماشي خاص";
            if (cloud != null) cloud.Mode = 0;
            btnMain.Text = "اتصال";
            btnMain.FillColor = C(249, 115, 22);
        }
        btnMain.Invalidate();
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

            // مزامنة OpenCode تلقائياً ملي البروكسي نشط (بلا ما نعاودو كل مرة إلا تبدل الendpoint)
            if (isConnected && activeItem != null)
            {
                string wantUrl = "http://" + ProxyUser + ":" + ProxyPass + "@" + activeItem.Host + ":" + activeItem.Port;
                if (opencodeSyncedProxy != wantUrl && !opencodeBusy && !renewInProgress)
                {
                    string ocResult = ApplyProxyToOpenCode(activeItem);
                    SetStatus(ocResult);
                    return;
                }
            }

            if (renewInProgress && activeItem != null && renewTargetRunId != "" && activeRunId == renewTargetRunId)
            {
                renewInProgress = false;
                ConnectToProxy(activeItem);
                return;
            }

            if (renewInProgress)
                SetStatus("جاري الاتصال: مراقبة Run " + (renewTargetRunId == "" ? "(...)" : renewTargetRunId) + (runErr != "" ? " | خطأ Runs: " + runErr : ""));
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

        SetStatus("تم الاتصال! البروكسي: " + item.Host + ":" + item.Port + " | الخروج: " + exitIp + " | تطبيق على OpenCode...");
        string ocResult = ApplyProxyToOpenCode(item);
        SetStatus("تم الاتصال! البروكسي: " + item.Host + ":" + item.Port + " | الخروج: " + exitIp + " | " + ocResult);
    }

    // ---------- OpenCode background service ----------
    private string FindOpenCodeExe()
    {
        List<string> candidates = new List<string>();
        candidates.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"npm\node_modules\@opencode\cli\bin\opencode.exe"));
        candidates.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\opencode\opencode.exe"));
        candidates.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"opencode\opencode.exe"));
        string pathEnv = Environment.GetEnvironmentVariable("PATH") ?? "";
        foreach (string dir in pathEnv.Split(Path.PathSeparator))
        {
            if (String.IsNullOrWhiteSpace(dir)) continue;
            candidates.Add(Path.Combine(dir.Trim(), "opencode.exe"));
            candidates.Add(Path.Combine(dir.Trim(), "opencode2.exe"));
            candidates.Add(Path.Combine(dir.Trim(), @"node_modules\@opencode\cli\bin\opencode.exe"));
            candidates.Add(Path.Combine(dir.Trim(), "opencode.cmd"));
            candidates.Add(Path.Combine(dir.Trim(), "opencode2.cmd"));
        }
        foreach (string c in candidates)
        {
            try { if (File.Exists(c)) return c; } catch { }
        }
        return "opencode.exe";
    }

    private static string QuoteArg(string a)
    {
        if (a == null) return "\"\"";
        if (a.Length == 0) return "\"\"";
        if (a.IndexOfAny(new char[] { ' ', '"', '\\' }) < 0) return a;
        return "\"" + a.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
    }

    private string RunOpencode(string[] args, int timeoutMs, out int exitCode)
    {
        exitCode = -1;
        string exe = FindOpenCodeExe();
        ProcessStartInfo psi = new ProcessStartInfo();
        string ext = Path.GetExtension(exe).ToLowerInvariant();
        StringBuilder sb = new StringBuilder();
        foreach (string a in args) { if (sb.Length > 0) sb.Append(' '); sb.Append(QuoteArg(a)); }
        if (ext == ".cmd" || ext == ".bat")
        {
            psi.FileName = "cmd.exe";
            psi.Arguments = "/c " + QuoteArg(exe) + " " + sb.ToString();
        }
        else
        {
            psi.FileName = exe;
            psi.Arguments = sb.ToString();
        }
        psi.UseShellExecute = false;
        psi.CreateNoWindow = true;
        using (Process p = Process.Start(psi))
        {
            if (!p.WaitForExit(timeoutMs))
            {
                try { p.Kill(); } catch { }
                throw new Exception("opencode timeout");
            }
            exitCode = p.ExitCode;
            return "";
        }
    }

    private string ApplyProxyToOpenCode(ProxyItem item)
    {
        if (opencodeBusy) return "OpenCode: مشغول";
        opencodeBusy = true;
        try
        {
            string url = "http://" + ProxyUser + ":" + ProxyPass + "@" + item.Host + ":" + item.Port;
            int ec;
            RunOpencode(new string[] { "service", "set", "env", "HTTP_PROXY", url }, 30000, out ec);
            RunOpencode(new string[] { "service", "set", "env", "HTTPS_PROXY", url }, 30000, out ec);
            RunOpencode(new string[] { "service", "set", "env", "NO_PROXY", "localhost,127.0.0.1,::1" }, 30000, out ec);
            RunOpencode(new string[] { "service", "restart" }, 60000, out ec);
            opencodeSyncedProxy = url;
            return "OpenCode: تم تطبيق البروكسي وإعادة التشغيل";
        }
        catch (Exception ex)
        {
            return "OpenCode: فشل (" + ex.Message + ")";
        }
        finally { opencodeBusy = false; }
    }

    private string ClearProxyFromOpenCode()
    {
        if (opencodeBusy) return "OpenCode: مشغول";
        opencodeBusy = true;
        try
        {
            int ec;
            RunOpencode(new string[] { "service", "unset", "env", "HTTP_PROXY" }, 30000, out ec);
            RunOpencode(new string[] { "service", "unset", "env", "HTTPS_PROXY" }, 30000, out ec);
            RunOpencode(new string[] { "service", "unset", "env", "NO_PROXY" }, 30000, out ec);
            RunOpencode(new string[] { "service", "restart" }, 60000, out ec);
            opencodeSyncedProxy = "";
            return "OpenCode: تحيّد البروكسي ورجع مباشر";
        }
        catch (Exception ex)
        {
            return "OpenCode: فشل التحييد (" + ex.Message + ")";
        }
        finally { opencodeBusy = false; }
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
            SetStatus("تم قطع الاتصال وإلغاء " + ok + " Workflow شغال - تحييد البروكسي من OpenCode...");
            string ocResult = ClearProxyFromOpenCode();
            SetStatus("تم قطع الاتصال وإلغاء " + ok + " Workflow شغال - الحالة: غير متصل | " + ocResult);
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
        if (txtToken.Text.Trim() == "")
        {
            SetStatus("الصق التوكن ديالك أولاً في الخانة أعلاه");
            txtToken.Focus();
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

    private void OnMainBtn(object sender, EventArgs e)
    {
        if (renewInProgress) return;
        if (isConnected) OnDisconnectBtn(sender, e);
        else OnConnectBtn(sender, e);
    }

    [STAThread]
    public static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new MainForm());
    }
}
