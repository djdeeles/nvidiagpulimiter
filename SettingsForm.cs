using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

public class SettingsForm : Form
{
    private GPUController gpuController;
    private TrayApplicationContext trayContext;

    private Label lblStatusText = null!;
    private Label lblClocks = null!;
    private TextBox txtCoreMin = null!;
    private TextBox txtCoreMax = null!;
    private TextBox txtMemLock = null!;
    private Button btnApply = null!;
    private Button btnToggle = null!;
    private CheckBox chkStartup = null!;
    private CheckBox chkForceSave = null!;

    private ListBox lstBlacklist = null!;
    private ListBox lstWhitelist = null!;

    private System.Windows.Forms.Timer uiTimer = null!;

    public SettingsForm(GPUController controller, TrayApplicationContext context)
    {
        this.gpuController = controller;
        this.trayContext = context;
        SetupUI();
        UpdateToggleText();

        uiTimer = new System.Windows.Forms.Timer { Interval = 1000 };
        uiTimer.Tick += UiTimer_Tick;

        this.VisibleChanged += (s, e) =>
        {
            if (this.Visible) uiTimer.Start();
            else uiTimer.Stop();
        };
    }

    private void UiTimer_Tick(object? sender, EventArgs e)
    {
        if (chkForceSave.Checked != gpuController.ForcePowerSave)
        {
            chkForceSave.CheckedChanged -= ChkForceSave_CheckedChanged;
            chkForceSave.Checked = gpuController.ForcePowerSave;
            chkForceSave.CheckedChanged += ChkForceSave_CheckedChanged;
        }

        if (!trayContext.IsAppEnabled)
        {
            lblStatusText.Text = "MOD: DEVRE DIŞI";
            lblStatusText.ForeColor = Color.Gray;
        }
        else if (gpuController.ForcePowerSave)
        {
            lblStatusText.Text = "MOD: ZORUNLU TASARRUF";
            lblStatusText.ForeColor = Color.MediumPurple;
        }
        else
        {
            lblStatusText.Text = gpuController.CurrentState == "LockedClocks" ? "MOD: OTOMATİK (Kilitli)" : "MOD: OTOMATİK (Serbest)";
            lblStatusText.ForeColor = gpuController.CurrentState == "LockedClocks" ? Color.MediumSpringGreen : Color.Tomato;
        }

        lblClocks.Text = $"Anlık Çekirdek, Bellek: {gpuController.GetActualClocks()}";
    }

    private void btnApply_Click(object? sender, EventArgs e)
    {
        if (int.TryParse(txtCoreMin.Text, out int cMin) &&
            int.TryParse(txtCoreMax.Text, out int cMax) &&
            int.TryParse(txtMemLock.Text, out int mLock))
        {
            gpuController.CoreMin = cMin;
            gpuController.CoreMax = cMax;
            gpuController.MemLock = mLock;
            gpuController.SaveConfig();

            if (trayContext.IsAppEnabled)
            {
                gpuController.CurrentState = "Unknown";
                gpuController.SetLockedMode();
            }
            MessageBox.Show("Frekans limitleri kaydedildi!", "Başarılı", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private void btnToggle_Click(object? sender, EventArgs e)
    {
        trayContext.ToggleEnableDisable();
        UpdateToggleText();
        UiTimer_Tick(null, EventArgs.Empty);
    }

    private void UpdateToggleText()
    {
        btnToggle.Text = trayContext.IsAppEnabled ? "Uygulamayı Devre Dışı Bırak" : "Uygulamayı Aktifleştir";
        btnToggle.BackColor = trayContext.IsAppEnabled ? Color.IndianRed : Color.MediumSeaGreen;
    }

    private void ChkForceSave_CheckedChanged(object? sender, EventArgs e)
    {
        gpuController.ForcePowerSave = chkForceSave.Checked;
        gpuController.SaveConfig();
    }

    private void AddAppToList(List<string> targetList, ListBox targetBox, List<string> otherList, ListBox otherBox)
    {
        using (OpenFileDialog ofd = new OpenFileDialog { Filter = "Uygulamalar (*.exe)|*.exe", Title = "Uygulama Seç" })
        {
            if (ofd.ShowDialog() == DialogResult.OK)
            {
                string exeName = Path.GetFileName(ofd.FileName).ToLower();

                if (otherList.Contains(exeName))
                {
                    otherList.Remove(exeName);
                    otherBox.Items.Remove(exeName);
                }

                if (!targetList.Contains(exeName))
                {
                    targetList.Add(exeName);
                    targetBox.Items.Add(exeName);
                    gpuController.SaveConfig();
                }
            }
        }
    }

    private void RemoveAppFromList(List<string> targetList, ListBox targetBox)
    {
        if (targetBox.SelectedItem != null)
        {
            string? exeName = targetBox.SelectedItem.ToString();
            if (exeName != null)
            {
                targetList.Remove(exeName);
                targetBox.Items.Remove(exeName);
                gpuController.SaveConfig();
            }
        }
    }

    private void ChkStartup_CheckedChanged(object? sender, EventArgs e)
    {
        if (chkStartup.Checked)
        {
            if (!gpuController.IsAdministrator())
            {
                MessageBox.Show("Başlangıca eklemek için uygulamayı Yönetici Olarak Çalıştırmalısınız!", "Yetki Hatası", MessageBoxButtons.OK, MessageBoxIcon.Error);
                chkStartup.CheckedChanged -= ChkStartup_CheckedChanged;
                chkStartup.Checked = false;
                chkStartup.CheckedChanged += ChkStartup_CheckedChanged;
                return;
            }

            try
            {
                string exePath = Application.ExecutablePath;
                string tempXml = Path.Combine(Path.GetTempPath(), "GPUMonitorTask.xml");

                string xml = $@"<?xml version=""1.0"" encoding=""UTF-16""?>
                <Task version=""1.2"" xmlns=""http://schemas.microsoft.com/windows/2004/02/mit/task"">
                  <Triggers><LogonTrigger><Enabled>true</Enabled><Delay>PT15S</Delay></LogonTrigger></Triggers>
                  <Principals><Principal id=""Author""><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>
                  <Settings>
                    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
                    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
                    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
                    <AllowHardTerminate>true</AllowHardTerminate>
                    <StartWhenAvailable>true</StartWhenAvailable>
                    <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>
                    <AllowStartOnDemand>true</AllowStartOnDemand>
                    <Enabled>true</Enabled><Hidden>false</Hidden><RunOnlyIfIdle>false</RunOnlyIfIdle>
                    <WakeToRun>false</WakeToRun><ExecutionTimeLimit>PT0S</ExecutionTimeLimit><Priority>7</Priority>
                  </Settings>
                  <Actions Context=""Author""><Exec><Command>""{exePath}""</Command></Exec></Actions>
                </Task>";

                File.WriteAllText(tempXml, xml, Encoding.Unicode);

                ProcessStartInfo psi = new ProcessStartInfo("schtasks", $"/create /tn \"GPUMonitorTask\" /xml \"{tempXml}\" /f")
                { CreateNoWindow = true, UseShellExecute = false, RedirectStandardError = true, RedirectStandardOutput = true };

                using (Process? p = Process.Start(psi))
                {
                    p?.WaitForExit();
                    if (p?.ExitCode != 0)
                    {
                        chkStartup.CheckedChanged -= ChkStartup_CheckedChanged;
                        chkStartup.Checked = false;
                        chkStartup.CheckedChanged += ChkStartup_CheckedChanged;
                        return;
                    }
                }
                File.Delete(tempXml);
            }
            catch { return; }
        }
        else
        {
            try
            {
                Process.Start(new ProcessStartInfo("schtasks", "/delete /tn \"GPUMonitorTask\" /f") { CreateNoWindow = true, UseShellExecute = false })?.WaitForExit();
            }
            catch { }
        }

        gpuController.RunAtStartup = chkStartup.Checked;
        gpuController.SaveConfig();
    }

    private void SetupUI()
    {
        this.Text = "Nvidia GPU Limiter";
        this.Size = new Size(460, 580);
        this.BackColor = Color.FromArgb(30, 30, 30);
        this.ForeColor = Color.White;
        this.FormBorderStyle = FormBorderStyle.FixedDialog;
        this.MaximizeBox = false;
        this.StartPosition = FormStartPosition.CenterScreen;

        Font mainFont = new Font("Segoe UI", 9.5F);
        Font boldFont = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        Font titleFont = new Font("Segoe UI", 12F, FontStyle.Bold);

        lblStatusText = new Label { Location = new Point(20, 15), Size = new Size(400, 25), Font = titleFont };
        lblClocks = new Label { Location = new Point(20, 42), Size = new Size(400, 22), Font = mainFont, ForeColor = Color.LightGray };

        int yPos = 75;
        this.Controls.Add(CreateLabel("Çekirdek Min (MHz):", 20, yPos, 150));
        txtCoreMin = CreateTextBox(gpuController.CoreMin.ToString(), 180, yPos, 240);
        this.Controls.Add(txtCoreMin);

        yPos += 32;
        this.Controls.Add(CreateLabel("Çekirdek Max (MHz):", 20, yPos, 150));
        txtCoreMax = CreateTextBox(gpuController.CoreMax.ToString(), 180, yPos, 240);
        this.Controls.Add(txtCoreMax);

        yPos += 32;
        this.Controls.Add(CreateLabel("Bellek Hızı (MHz):", 20, yPos, 150));
        txtMemLock = CreateTextBox(gpuController.MemLock.ToString(), 180, yPos, 240);
        this.Controls.Add(txtMemLock);

        btnApply = new Button { Text = "Frekansları Uygula", Location = new Point(20, 175), Size = new Size(400, 32), Font = mainFont, BackColor = Color.FromArgb(0, 122, 204), FlatStyle = FlatStyle.Flat, ForeColor = Color.White };
        btnApply.FlatAppearance.BorderSize = 0;
        btnApply.Click += btnApply_Click;

        Label sep1 = new Label { Location = new Point(20, 218), Size = new Size(400, 1), BackColor = Color.Gray };
        this.Controls.Add(sep1);

        chkForceSave = new CheckBox { Text = "Zorunlu Tasarruf Modu (Tam ekranda bile kilidi açma)", Location = new Point(20, 226), Size = new Size(400, 24), Font = mainFont };
        chkForceSave.Checked = gpuController.ForcePowerSave;
        chkForceSave.CheckedChanged += ChkForceSave_CheckedChanged;

        // SOL PANEL: KARA LİSTE
        Label lblBlack = new Label { Text = "Kara Liste (Hep Kilitli)", Location = new Point(20, 258), Size = new Size(190, 20), Font = boldFont, ForeColor = Color.Tomato };
        lstBlacklist = new ListBox { Location = new Point(20, 280), Size = new Size(190, 100), Font = mainFont, BackColor = Color.FromArgb(45, 45, 48), ForeColor = Color.White };
        foreach (var app in gpuController.Blacklist) lstBlacklist.Items.Add(app);

        Button btnAddBlack = new Button { Text = "Ekle", Location = new Point(20, 385), Size = new Size(92, 28), Font = mainFont, BackColor = Color.FromArgb(60, 60, 60), FlatStyle = FlatStyle.Flat };
        btnAddBlack.FlatAppearance.BorderSize = 0;
        btnAddBlack.Click += (s, e) => AddAppToList(gpuController.Blacklist, lstBlacklist, gpuController.Whitelist, lstWhitelist);

        Button btnRemBlack = new Button { Text = "Sil", Location = new Point(118, 385), Size = new Size(92, 28), Font = mainFont, BackColor = Color.IndianRed, FlatStyle = FlatStyle.Flat };
        btnRemBlack.FlatAppearance.BorderSize = 0;
        btnRemBlack.Click += (s, e) => RemoveAppFromList(gpuController.Blacklist, lstBlacklist);

        // SAĞ PANEL: BEYAZ LİSTE
        Label lblWhite = new Label { Text = "Beyaz Liste (Hep Serbest)", Location = new Point(230, 258), Size = new Size(190, 20), Font = boldFont, ForeColor = Color.MediumSpringGreen };
        lstWhitelist = new ListBox { Location = new Point(230, 280), Size = new Size(190, 100), Font = mainFont, BackColor = Color.FromArgb(45, 45, 48), ForeColor = Color.White };
        foreach (var app in gpuController.Whitelist) lstWhitelist.Items.Add(app);

        Button btnAddWhite = new Button { Text = "Ekle", Location = new Point(230, 385), Size = new Size(92, 28), Font = mainFont, BackColor = Color.FromArgb(60, 60, 60), FlatStyle = FlatStyle.Flat };
        btnAddWhite.FlatAppearance.BorderSize = 0;
        btnAddWhite.Click += (s, e) => AddAppToList(gpuController.Whitelist, lstWhitelist, gpuController.Blacklist, lstBlacklist);

        Button btnRemWhite = new Button { Text = "Sil", Location = new Point(328, 385), Size = new Size(92, 28), Font = mainFont, BackColor = Color.IndianRed, FlatStyle = FlatStyle.Flat };
        btnRemWhite.FlatAppearance.BorderSize = 0;
        btnRemWhite.Click += (s, e) => RemoveAppFromList(gpuController.Whitelist, lstWhitelist);

        Label lblNote = new Label { Text = "* Kara liste kilitli, beyaz liste serbesttir; diğerlerinde tam ekran algılama çalışır.", Location = new Point(20, 418), Size = new Size(400, 18), Font = new Font("Segoe UI", 8F, FontStyle.Italic), ForeColor = Color.DarkGray };

        Label sep2 = new Label { Location = new Point(20, 442), Size = new Size(400, 1), BackColor = Color.Gray };
        this.Controls.Add(sep2);

        btnToggle = new Button { Location = new Point(20, 452), Size = new Size(400, 32), Font = mainFont, FlatStyle = FlatStyle.Flat };
        btnToggle.FlatAppearance.BorderSize = 0;
        btnToggle.Click += btnToggle_Click;

        chkStartup = new CheckBox { Text = "Windows başladığında otomatik çalıştır", Location = new Point(20, 492), Size = new Size(400, 24), Font = mainFont, ForeColor = Color.LightGray };
        chkStartup.Checked = gpuController.RunAtStartup;
        chkStartup.CheckedChanged += ChkStartup_CheckedChanged;

        this.Controls.Add(lblStatusText); this.Controls.Add(lblClocks);
        this.Controls.Add(btnApply); this.Controls.Add(chkForceSave);
        this.Controls.Add(lblBlack); this.Controls.Add(lstBlacklist); this.Controls.Add(btnAddBlack); this.Controls.Add(btnRemBlack);
        this.Controls.Add(lblWhite); this.Controls.Add(lstWhitelist); this.Controls.Add(btnAddWhite); this.Controls.Add(btnRemWhite);
        this.Controls.Add(lblNote);
        this.Controls.Add(btnToggle); this.Controls.Add(chkStartup);

        if (!gpuController.IsAdministrator())
        {
            Label lblAdminWarning = new Label { Text = "DİKKAT: Yönetici olarak çalıştırmadınız!", Location = new Point(20, 518), Size = new Size(400, 20), Font = new Font("Segoe UI", 9F, FontStyle.Bold), ForeColor = Color.Tomato };
            this.Controls.Add(lblAdminWarning);
        }
    }

    private Label CreateLabel(string text, int x, int y, int w) => new Label { Text = text, Location = new Point(x, y), Size = new Size(w, 24), Font = new Font("Segoe UI", 9.5F) };
    private TextBox CreateTextBox(string text, int x, int y, int w) => new TextBox { Text = text, Location = new Point(x, y), Size = new Size(w, 24), Font = new Font("Segoe UI", 9.5F), BackColor = Color.FromArgb(45, 45, 48), ForeColor = Color.White, BorderStyle = BorderStyle.FixedSingle };

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        e.Cancel = true;
        this.Hide();
    }
}