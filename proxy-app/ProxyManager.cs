using System;
using System.Collections.Generic;
using System.Drawing;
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

public class MainForm : Form
{
    private TextBox txtToken;
    private ListBox lstProxies;
    private ListBox lstPending;
    private Label lblStatus;
    private Button btnConnect, btnDisconnect;
    private Label lblState;
    private bool isConnected = false;
    private Timer timer;
    private bool refreshing = false;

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

    [DllImport("wininet.dll", SetLastError = true)]
    private static extern bool InternetSetOption(IntPtr hInternet, int dwOption, IntPtr lpBuffer, int dwBufferLength);

    public MainForm()
    {
        Text = "Proxy Manager - مدير البروكسي العالمي";
        ClientSize = new Size(780, 660);
        Font = new Font("Segoe UI", 11);
        StartPosition = FormStartPosition.CenterScreen;

        Label lblTitle = new Label();
        lblTitle.Text = "مدير البروكسي العالمي (GitHub Actions)";
        lblTitle.Font = new Font("Segoe UI", 16, FontStyle.Bold);
        lblTitle.Location = new Point(20, 15);
        lblTitle.Size = new Size(720, 35);
        Controls.Add(lblTitle);

        Label lblTok = new Label();
        lblTok.Text = "GitHub Token:";
        lblTok.Location = new Point(20, 60);
        lblTok.Size = new Size(110, 25);
        Controls.Add(lblTok);

        txtToken = new TextBox();
        txtToken.Text = "";
        txtToken.UseSystemPasswordChar = true;
        txtToken.Location = new Point(135, 58);
        txtToken.Size = new Size(620, 25);
        Controls.Add(txtToken);

        lblState = new Label();
        lblState.Text = "غير متصل";
        lblState.Font = new Font("Segoe UI", 16, FontStyle.Bold);
        lblState.BackColor = Color.Firebrick;
        lblState.ForeColor = Color.White;
        lblState.TextAlign = ContentAlignment.MiddleCenter;
        lblState.Location = new Point(20, 92);
        lblState.Size = new Size(735, 45);
        Controls.Add(lblState);

        Label lblList = new Label();
        lblList.Text = "البروكسيات النشطة:";
        lblList.Font = new Font("Segoe UI", 11, FontStyle.Bold);
        lblList.ForeColor = Color.DarkGreen;
        lblList.Location = new Point(20, 150);
        lblList.Size = new Size(400, 25);
        Controls.Add(lblList);

        lstProxies = new ListBox();
        lstProxies.Location = new Point(20, 177);
        lstProxies.Size = new Size(735, 130);
        Controls.Add(lstProxies);

        Label lblPending = new Label();
        lblPending.Text = "قادمون في الطريق (قيد الإنشاء - غادي يظهرو قريباً):";
        lblPending.Font = new Font("Segoe UI", 11, FontStyle.Bold);
        lblPending.ForeColor = Color.DarkOrange;
        lblPending.Location = new Point(20, 317);
        lblPending.Size = new Size(600, 25);
        Controls.Add(lblPending);

        lstPending = new ListBox();
        lstPending.Location = new Point(20, 342);
        lstPending.Size = new Size(735, 110);
        Controls.Add(lstPending);

        btnConnect = new Button();
        btnConnect.Text = "اتصال";
        btnConnect.Font = new Font("Segoe UI", 16, FontStyle.Bold);
        btnConnect.Location = new Point(20, 465);
        btnConnect.Size = new Size(360, 55);
        btnConnect.BackColor = Color.LightGreen;
        btnConnect.Click += new EventHandler(OnConnectBtn);
        Controls.Add(btnConnect);

        btnDisconnect = new Button();
        btnDisconnect.Text = "قطع الاتصال";
        btnDisconnect.Font = new Font("Segoe UI", 16, FontStyle.Bold);
        btnDisconnect.Location = new Point(395, 465);
        btnDisconnect.Size = new Size(360, 55);
        btnDisconnect.BackColor = Color.LightCoral;
        btnDisconnect.Click += new EventHandler(OnDisconnectBtn);
        Controls.Add(btnDisconnect);

        lblStatus = new Label();
        lblStatus.Text = "الصق GitHub Token ديالك في الخانة أعلاه باش يخدم التطبيق - من بعد الزر الكبير كيجدد البروكسي بالكامل";
        lblStatus.Location = new Point(20, 535);
        lblStatus.Size = new Size(735, 100);
        lblStatus.ForeColor = Color.DarkBlue;
        Controls.Add(lblStatus);

        timer = new Timer();
        timer.Interval = 15000;
        timer.Tick += delegate { if (!refreshing) { try { RefreshList(); } catch { } } };
        timer.Start();

        this.Shown += new EventHandler(OnShown);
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
            return;
        }
        if (isConnected)
        {
            lblState.Text = "متصل";
            lblState.BackColor = Color.MediumSeaGreen;
        }
        else
        {
            lblState.Text = "غير متصل";
            lblState.BackColor = Color.Firebrick;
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
            lstProxies.Items.Clear();
            lstPending.Items.Clear();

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
                    activeItem.Display = "نشط: " + activeItem.Host + ":" + activeItem.Port + "  |  خروج الرنر: " + pubIp + "  |  آخر تحديث: " + updated;
                    lstProxies.Items.Add(activeItem);
                }
            }

            string runInfo = "";
            int pendingCount = 0;
            try
            {
                string runsJson = ApiGet("https://api.github.com/repos/" + OwnerRepo + "/actions/workflows/" + WorkflowId + "/runs?per_page=10",
                                         "application/vnd.github+json");
                Regex runRx = new Regex("\"id\"\\s*:\\s*(\\d+)\\s*,\\s*\"name\"\\s*:\\s*\"[^\"]*\".*?\"status\"\\s*:\\s*\"([^\"]+)\".*?\"created_at\"\\s*:\\s*\"([^\"]+)\"", RegexOptions.Singleline);
                latestRunId = "";
                inProgressRunIds.Clear();
                // اكتشاف الهدف ديال التجديد: أول Run شغال ماشي في لائحة الملغيين
                foreach (Match rm in runRx.Matches(runsJson))
                {
                    if (latestRunId == "") latestRunId = rm.Groups[1].Value;
                    string rStatus = rm.Groups[2].Value;
                    if (rStatus != "completed")
                    {
                        inProgressRunIds.Add(rm.Groups[1].Value);
                        if (renewInProgress && renewTargetRunId == "" && !cancelledRunIds.Contains(rm.Groups[1].Value))
                            renewTargetRunId = rm.Groups[1].Value;
                    }
                }
                foreach (Match rm in runRx.Matches(runsJson))
                {
                    string rStatus = rm.Groups[2].Value;
                    if (rStatus != "completed" && rm.Groups[1].Value != activeRunId)
                    {
                        pendingCount++;
                        lstPending.Items.Add("قيد الإنشاء: Run " + rm.Groups[1].Value + " - الحالة: " + rStatus +
                                             " - بدأ: " + rm.Groups[3].Value + " - غادي يظهر كنشط قريباً...");
                        if (runInfo == "") runInfo = rm.Groups[1].Value + " (" + rStatus + ")";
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
                lstPending.Items.Add("تعذر جلب قائمة الـ Runs: " + ex.Message);
            }

            if (lstProxies.Items.Count > 0) lstProxies.SelectedIndex = 0;

            isConnected = (activeItem != null && ReadSystemProxy() == activeItem.Host + ":" + activeItem.Port);
            UpdateStateDisplay();

            // الاتصال التلقائي ملي البروكسي الجديد يولي نشط أثناء التجديد
            if (renewInProgress && activeItem != null && renewTargetRunId != "" && activeRunId == renewTargetRunId)
            {
                renewInProgress = false;
                ConnectToProxy(activeItem);
                return;
            }

            if (renewInProgress)
                SetStatus("جاري التجديد: مراقبة Run " + (renewTargetRunId == "" ? "(...) " : renewTargetRunId) + "- غادي نتصل تلقائياً ملي يولي نشط | في الطريق: " + pendingCount);
            else if (lstProxies.Items.Count == 0 && pendingCount == 0)
                SetStatus("لا يوجد بروكسي نشط حالياً - اضغط تجديد البروكسي | آخر Run: " + runInfo);
            else if (lstProxies.Items.Count == 0)
                SetStatus("كاين " + pendingCount + " بروكسي في الطريق قيد الإنشاء | آخر Run: " + runInfo);
            else
                SetStatus("نشط: " + lstProxies.Items.Count + " | في الطريق: " + pendingCount + " | آخر Run: " + runInfo);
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

        SetStatus("تم التجديد والاتصال! البروكسي: " + item.Host + ":" + item.Port + " | الخروج: " + exitIp);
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
            SetStatus("تجديد البروكسي: التحقق من البروكسي الحالي...");
            if (inProgressRunIds.Count == 0) RefreshList();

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
            SetStatus("تم تشغيل بروكسي جديد - مراقبة... غادي نتصل تلقائياً ملي يولي نشط");
            Cursor = Cursors.Default;
            RefreshList();
        }
        catch (Exception ex)
        {
            SetStatus("خطأ في تجديد البروكسي: " + ex.Message);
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
