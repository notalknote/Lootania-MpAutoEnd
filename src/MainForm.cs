using System;
using System.Collections.Generic;
using System.Drawing;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace MpAutoEnd
{
    public sealed class MainForm : Form
    {
        private const int HOTKEY_ID_TOGGLE = 9001;
        private const uint VK_F8 = 0x77;

        private AppConfig _config;
        private readonly System.Windows.Forms.Timer _monitorTimer;
        private readonly object _sendKeyLock = new object();
        private bool _isMonitoring;
        private bool _isLoadingUi;

        // HP 與 MP 各自的控制項與執行期狀態
        private BarPanelControls _hpPanel;
        private BarPanelControls _mpPanel;

        // 共用 UI 控制項
        private Label _lblAdminStatus;
        private Label _lblStatusBadge;
        private NumericUpDown _numInterval;
        private ComboBox _cmbMode;
        private CheckBox _chkUseScanCode;
        private CheckBox _chkIgnoreZero;
        private CheckBox _chkLivePreview;
        private CheckBox _chkOnlyTargetWindow;
        private TextBox _txtTargetWindow;
        private Button _btnToggle;
        private TextBox _txtLog;

        private sealed class KeyOption
        {
            public string Name { get; private set; }
            public int Vk { get; private set; }
            public KeyOption(string name, int vk) { Name = name; Vk = vk; }
            public override string ToString() { return Name; }
        }

        private sealed class BarPanelControls
        {
            public string BarName { get; set; }
            public Color AccentColor { get; set; }
            public Func<BarConfig> GetConfig { get; set; }

            public GroupBox Group { get; set; }
            public CheckBox ChkEnabled { get; set; }
            public Button BtnSelectRegion { get; set; }
            public Label LblRegionInfo { get; set; }
            public Button BtnPickColor { get; set; }
            public Panel PnlColorPreview { get; set; }
            public Label LblColorInfo { get; set; }
            public PictureBox PicPreview { get; set; }
            public ProgressBar ProgressBar { get; set; }
            public Label LblCurrentPercent { get; set; }
            public NumericUpDown NumThreshold { get; set; }
            public NumericUpDown NumTolerance { get; set; }
            public NumericUpDown NumCooldown { get; set; }
            public ComboBox CmbKey { get; set; }
            public Button BtnTestKey { get; set; }

            public DateTime LastTriggerUtc { get; set; }
            public bool IsSending { get; set; }
            public int TriggerCount { get; set; }
        }

        public MainForm()
        {
            _config = ConfigManager.Load(ConfigManager.DefaultConfigPath);
            _monitorTimer = new System.Windows.Forms.Timer();
            _monitorTimer.Tick += MonitorTimer_Tick;

            InitializeUi();
            LoadConfigToUi();
            UpdateMonitoringUi();
        }

        private void InitializeUi()
        {
            Text = "MpAutoEnd - LOOTANIA 路塔尼亞 HP / MP 自動補水工具（HP:Del / MP:End）";
            ClientSize = new Size(804, 675);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Microsoft JhengHei UI", 9.2f);
            BackColor = Color.FromArgb(245, 247, 250);

            int pad = 12;
            int contentW = ClientSize.Width - pad * 2;
            int y = 10;

            bool isAdmin = IsRunAsAdministrator();
            _lblAdminStatus = new Label
            {
                Location = new Point(pad, y),
                Size = new Size(contentW - 110, 22),
                Text = isAdmin
                    ? "權限狀態：系統管理員（可正常送出按鍵至高權限遊戲）"
                    : "權限狀態：一般使用者（若遊戲無法收到按鍵，請右鍵「以系統管理員身分執行」）",
                ForeColor = isAdmin ? Color.FromArgb(20, 125, 60) : Color.FromArgb(180, 95, 0),
                Font = new Font("Microsoft JhengHei UI", 8.8f, FontStyle.Bold)
            };
            Controls.Add(_lblAdminStatus);

            _lblStatusBadge = new Label
            {
                Location = new Point(ClientSize.Width - pad - 104, y),
                Size = new Size(104, 22),
                Text = "● 待命中",
                TextAlign = ContentAlignment.MiddleRight,
                ForeColor = Color.DimGray,
                Font = new Font("Microsoft JhengHei UI", 9.2f, FontStyle.Bold)
            };
            Controls.Add(_lblStatusBadge);
            y += 26;

            int cardGap = 12;
            int cardW = (contentW - cardGap) / 2;
            int cardH = 342;

            _hpPanel = CreateBarCard(
                "HP",
                "HP 血量監控（補血優先）",
                Color.FromArgb(220, 38, 38),
                new Point(pad, y),
                new Size(cardW, cardH),
                () => _config.Hp);

            _mpPanel = CreateBarCard(
                "MP",
                "MP 魔力監控",
                Color.FromArgb(37, 99, 235),
                new Point(pad + cardW + cardGap, y),
                new Size(cardW, cardH),
                () => _config.Mp);

            y += cardH + 10;

            var grpCommon = new GroupBox
            {
                Text = "共用監控與防誤觸設定",
                Location = new Point(pad, y),
                Size = new Size(contentW, 118)
            };
            Controls.Add(grpCommon);

            int row1Y = 24;
            grpCommon.Controls.Add(new Label { Text = "偵測間隔 (ms)：", Location = new Point(12, row1Y + 3), AutoSize = true });
            _numInterval = new NumericUpDown
            {
                Location = new Point(116, row1Y),
                Size = new Size(76, 24),
                Minimum = 50,
                Maximum = 5000,
                Increment = 50,
                Value = 200
            };
            _numInterval.ValueChanged += SettingControl_Changed;
            grpCommon.Controls.Add(_numInterval);

            grpCommon.Controls.Add(new Label { Text = "偵測演算法：", Location = new Point(210, row1Y + 3), AutoSize = true });
            _cmbMode = new ComboBox
            {
                Location = new Point(296, row1Y),
                Size = new Size(192, 24),
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            _cmbMode.Items.Add("最右填充位置 (防文字遮擋)");
            _cmbMode.Items.Add("整體填色比例");
            _cmbMode.SelectedIndexChanged += SettingControl_Changed;
            grpCommon.Controls.Add(_cmbMode);

            _chkLivePreview = new CheckBox
            {
                Text = "待命時持續預覽畫面（不按鍵）",
                Location = new Point(510, row1Y + 2),
                Size = new Size(256, 22),
                Checked = true
            };
            _chkLivePreview.CheckedChanged += (s, e) => RefreshTimerState();
            grpCommon.Controls.Add(_chkLivePreview);

            int row2Y = 54;
            _chkUseScanCode = new CheckBox
            {
                Text = "硬體掃描碼送鍵（遊戲相容性最佳）",
                Location = new Point(12, row2Y),
                Size = new Size(260, 22),
                Checked = true
            };
            _chkUseScanCode.CheckedChanged += SettingControl_Changed;
            grpCommon.Controls.Add(_chkUseScanCode);

            _chkIgnoreZero = new CheckBox
            {
                Text = "條狀為 0% 時略過（防換圖／黑畫面誤喝水）",
                Location = new Point(296, row2Y),
                Size = new Size(340, 22),
                Checked = false
            };
            _chkIgnoreZero.CheckedChanged += SettingControl_Changed;
            grpCommon.Controls.Add(_chkIgnoreZero);

            int row3Y = 82;
            _chkOnlyTargetWindow = new CheckBox
            {
                Text = "僅在視窗標題包含以下文字時觸發：",
                Location = new Point(12, row3Y + 2),
                Size = new Size(236, 22)
            };
            _chkOnlyTargetWindow.CheckedChanged += SettingControl_Changed;
            grpCommon.Controls.Add(_chkOnlyTargetWindow);

            _txtTargetWindow = new TextBox
            {
                Location = new Point(252, row3Y),
                Size = new Size(contentW - 266, 24)
            };
            _txtTargetWindow.TextChanged += SettingControl_Changed;
            grpCommon.Controls.Add(_txtTargetWindow);

            y += 126;

            _btnToggle = new Button
            {
                Text = "開始監控（全域快捷鍵 F8）",
                Location = new Point(pad, y),
                Size = new Size(contentW, 42),
                BackColor = Color.FromArgb(22, 163, 74),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Microsoft JhengHei UI", 11f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            _btnToggle.FlatAppearance.BorderSize = 0;
            _btnToggle.Click += (s, e) => ToggleMonitoring();
            Controls.Add(_btnToggle);
            y += 50;

            _txtLog = new TextBox
            {
                Location = new Point(pad, y),
                Size = new Size(contentW, ClientSize.Height - y - 10),
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = Color.White,
                Font = new Font("Consolas", 8.8f)
            };
            Controls.Add(_txtLog);
        }

        private BarPanelControls CreateBarCard(
            string barName,
            string groupTitle,
            Color accentColor,
            Point location,
            Size size,
            Func<BarConfig> configGetter)
        {
            var panel = new BarPanelControls
            {
                BarName = barName,
                AccentColor = accentColor,
                GetConfig = configGetter,
                LastTriggerUtc = DateTime.MinValue
            };

            var grp = new GroupBox
            {
                Text = groupTitle,
                Location = location,
                Size = size,
                ForeColor = accentColor,
                Font = new Font("Microsoft JhengHei UI", 9.5f, FontStyle.Bold)
            };
            Controls.Add(grp);
            panel.Group = grp;

            var normalFont = new Font("Microsoft JhengHei UI", 9f, FontStyle.Regular);
            int innerW = size.Width - 24;
            int ry = 22;

            panel.ChkEnabled = new CheckBox
            {
                Text = "啟用 " + barName + " 自動監控",
                Location = new Point(12, ry),
                Size = new Size(160, 22),
                ForeColor = Color.Black,
                Font = new Font("Microsoft JhengHei UI", 9f, FontStyle.Bold),
                Checked = true
            };
            panel.ChkEnabled.CheckedChanged += SettingControl_Changed;
            grp.Controls.Add(panel.ChkEnabled);

            panel.LblCurrentPercent = new Label
            {
                Location = new Point(size.Width - 160, ry),
                Size = new Size(148, 22),
                Text = barName + "：-- %",
                TextAlign = ContentAlignment.MiddleRight,
                ForeColor = accentColor,
                Font = new Font("Microsoft JhengHei UI", 9.5f, FontStyle.Bold)
            };
            grp.Controls.Add(panel.LblCurrentPercent);
            ry += 26;

            panel.BtnSelectRegion = new Button
            {
                Text = "框選 " + barName + " 條區域",
                Location = new Point(12, ry),
                Size = new Size(124, 30),
                BackColor = accentColor,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Microsoft JhengHei UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            panel.BtnSelectRegion.FlatAppearance.BorderSize = 0;
            panel.BtnSelectRegion.Click += (s, e) => SelectRegionForPanel(panel);
            grp.Controls.Add(panel.BtnSelectRegion);

            panel.LblRegionInfo = new Label
            {
                Location = new Point(142, ry + 6),
                Size = new Size(innerW - 132, 20),
                Text = "尚未框選區域",
                ForeColor = Color.FromArgb(55, 65, 81),
                Font = normalFont
            };
            grp.Controls.Add(panel.LblRegionInfo);
            ry += 36;

            panel.BtnPickColor = new Button
            {
                Text = "吸管微調顏色",
                Location = new Point(12, ry),
                Size = new Size(124, 28),
                BackColor = Color.White,
                ForeColor = Color.Black,
                FlatStyle = FlatStyle.Flat,
                Font = normalFont,
                Cursor = Cursors.Hand
            };
            panel.BtnPickColor.Click += (s, e) => PickColorForPanel(panel);
            grp.Controls.Add(panel.BtnPickColor);

            panel.PnlColorPreview = new Panel
            {
                Location = new Point(144, ry + 2),
                Size = new Size(28, 24),
                BorderStyle = BorderStyle.FixedSingle
            };
            grp.Controls.Add(panel.PnlColorPreview);

            panel.LblColorInfo = new Label
            {
                Location = new Point(178, ry + 5),
                Size = new Size(innerW - 168, 20),
                ForeColor = Color.FromArgb(55, 65, 81),
                Font = normalFont
            };
            grp.Controls.Add(panel.LblColorInfo);
            ry += 36;

            panel.PicPreview = new PictureBox
            {
                Location = new Point(12, ry),
                Size = new Size(innerW, 34),
                BorderStyle = BorderStyle.FixedSingle,
                SizeMode = PictureBoxSizeMode.StretchImage,
                BackColor = Color.FromArgb(24, 24, 28)
            };
            grp.Controls.Add(panel.PicPreview);
            ry += 40;

            panel.ProgressBar = new ProgressBar
            {
                Location = new Point(12, ry),
                Size = new Size(innerW, 14),
                Minimum = 0,
                Maximum = 100
            };
            grp.Controls.Add(panel.ProgressBar);
            ry += 22;

            grp.Controls.Add(new Label
            {
                Text = "低於觸發 (%)：",
                Location = new Point(12, ry + 3),
                AutoSize = true,
                ForeColor = Color.Black,
                Font = normalFont
            });
            panel.NumThreshold = new NumericUpDown
            {
                Location = new Point(108, ry),
                Size = new Size(64, 24),
                Minimum = 1,
                Maximum = 99,
                Value = 50,
                Font = normalFont
            };
            panel.NumThreshold.ValueChanged += SettingControl_Changed;
            grp.Controls.Add(panel.NumThreshold);

            grp.Controls.Add(new Label
            {
                Text = "色彩容差：",
                Location = new Point(192, ry + 3),
                AutoSize = true,
                ForeColor = Color.Black,
                Font = normalFont
            });
            panel.NumTolerance = new NumericUpDown
            {
                Location = new Point(264, ry),
                Size = new Size(64, 24),
                Minimum = 5,
                Maximum = 150,
                Value = 60,
                Font = normalFont
            };
            panel.NumTolerance.ValueChanged += SettingControl_Changed;
            grp.Controls.Add(panel.NumTolerance);
            ry += 32;

            grp.Controls.Add(new Label
            {
                Text = "自動按鍵：",
                Location = new Point(12, ry + 3),
                AutoSize = true,
                ForeColor = Color.Black,
                Font = normalFont
            });
            panel.CmbKey = new ComboBox
            {
                Location = new Point(84, ry),
                Size = new Size(102, 24),
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = normalFont
            };
            PopulateKeyOptions(panel.CmbKey);
            panel.CmbKey.SelectedIndexChanged += SettingControl_Changed;
            grp.Controls.Add(panel.CmbKey);

            grp.Controls.Add(new Label
            {
                Text = "冷卻 (ms)：",
                Location = new Point(194, ry + 3),
                AutoSize = true,
                ForeColor = Color.Black,
                Font = normalFont
            });
            panel.NumCooldown = new NumericUpDown
            {
                Location = new Point(264, ry),
                Size = new Size(76, 24),
                Minimum = 200,
                Maximum = 30000,
                Increment = 100,
                Value = 1200,
                Font = normalFont
            };
            panel.NumCooldown.ValueChanged += SettingControl_Changed;
            grp.Controls.Add(panel.NumCooldown);
            ry += 34;

            panel.BtnTestKey = new Button
            {
                Text = "測試 " + barName + " 按鍵 (3 秒後)",
                Location = new Point(12, ry),
                Size = new Size(innerW, 28),
                BackColor = Color.White,
                ForeColor = Color.Black,
                FlatStyle = FlatStyle.Flat,
                Font = normalFont,
                Cursor = Cursors.Hand
            };
            panel.BtnTestKey.Click += (s, e) => TestKeyForPanel(panel);
            grp.Controls.Add(panel.BtnTestKey);

            return panel;
        }

        private static void PopulateKeyOptions(ComboBox cmb)
        {
            var options = new List<KeyOption>
            {
                new KeyOption("Delete (Del)", 0x2E),
                new KeyOption("End", 0x23),
                new KeyOption("Home", 0x24),
                new KeyOption("Insert (Ins)", 0x2D),
                new KeyOption("PageUp", 0x21),
                new KeyOption("PageDown", 0x22),
                new KeyOption("F1", 0x70),
                new KeyOption("F2", 0x71),
                new KeyOption("F3", 0x72),
                new KeyOption("F4", 0x73),
                new KeyOption("F5", 0x74),
                new KeyOption("F6", 0x75),
                new KeyOption("F7", 0x76),
                new KeyOption("數字 1", 0x31),
                new KeyOption("數字 2", 0x32),
                new KeyOption("數字 3", 0x33),
                new KeyOption("數字 4", 0x34),
                new KeyOption("數字 5", 0x35),
                new KeyOption("數字 0", 0x30)
            };

            foreach (var opt in options)
            {
                cmb.Items.Add(opt);
            }
        }

        private void LoadConfigToUi()
        {
            _isLoadingUi = true;
            try
            {
                LoadBarToPanel(_hpPanel);
                LoadBarToPanel(_mpPanel);

                _numInterval.Value = ClampDecimal(_config.CheckIntervalMs, _numInterval.Minimum, _numInterval.Maximum);
                _cmbMode.SelectedIndex = _config.Mode == DetectionMode.FilledRatio ? 1 : 0;
                _chkUseScanCode.Checked = _config.UseScanCode;
                _chkIgnoreZero.Checked = _config.IgnoreWhenZeroPercent;
                _chkOnlyTargetWindow.Checked = _config.OnlyWhenTargetWindowActive;
                _txtTargetWindow.Text = _config.TargetWindowTitle ?? string.Empty;
            }
            finally
            {
                _isLoadingUi = false;
            }

            RefreshTimerState();
            AppendLog("程式已就緒。請分別框選 HP 與 MP 條區域，確認即時預覽無誤後按 F8 開始監控。");
        }

        private void LoadBarToPanel(BarPanelControls panel)
        {
            BarConfig bar = panel.GetConfig();
            panel.ChkEnabled.Checked = bar.Enabled;
            panel.NumThreshold.Value = ClampDecimal((decimal)bar.ThresholdPercent, panel.NumThreshold.Minimum, panel.NumThreshold.Maximum);
            panel.NumTolerance.Value = ClampDecimal(bar.ColorTolerance, panel.NumTolerance.Minimum, panel.NumTolerance.Maximum);
            panel.NumCooldown.Value = ClampDecimal(bar.CooldownMs, panel.NumCooldown.Minimum, panel.NumCooldown.Maximum);

            int keyIndex = 0;
            for (int i = 0; i < panel.CmbKey.Items.Count; i++)
            {
                if (((KeyOption)panel.CmbKey.Items[i]).Vk == bar.TriggerKeyVk)
                {
                    keyIndex = i;
                    break;
                }
            }
            panel.CmbKey.SelectedIndex = keyIndex;

            UpdateBarLabels(panel);
        }

        private void UpdateBarLabels(BarPanelControls panel)
        {
            BarConfig bar = panel.GetConfig();
            if (bar.HasValidRegion)
            {
                panel.LblRegionInfo.Text = string.Format(
                    "({0},{1})  {2} x {3} px",
                    bar.RegionX, bar.RegionY, bar.RegionWidth, bar.RegionHeight);
            }
            else
            {
                panel.LblRegionInfo.Text = "尚未框選區域";
            }

            Color c = bar.TargetColor;
            panel.PnlColorPreview.BackColor = c;
            panel.LblColorInfo.Text = string.Format("RGB({0}, {1}, {2})", c.R, c.G, c.B);
        }

        private void SaveUiToConfig()
        {
            if (_isLoadingUi) return;

            SavePanelToBar(_hpPanel);
            SavePanelToBar(_mpPanel);

            _config.CheckIntervalMs = (int)_numInterval.Value;
            _config.Mode = _cmbMode.SelectedIndex == 1 ? DetectionMode.FilledRatio : DetectionMode.RightmostFill;
            _config.UseScanCode = _chkUseScanCode.Checked;
            _config.IgnoreWhenZeroPercent = _chkIgnoreZero.Checked;
            _config.OnlyWhenTargetWindowActive = _chkOnlyTargetWindow.Checked;
            _config.TargetWindowTitle = _txtTargetWindow.Text.Trim();

            try
            {
                ConfigManager.Save(_config, ConfigManager.DefaultConfigPath);
            }
            catch (Exception ex)
            {
                AppendLog("儲存設定檔失敗：" + ex.Message);
            }

            RefreshTimerState();
        }

        private static void SavePanelToBar(BarPanelControls panel)
        {
            BarConfig bar = panel.GetConfig();
            bar.Enabled = panel.ChkEnabled.Checked;
            bar.ThresholdPercent = (double)panel.NumThreshold.Value;
            bar.ColorTolerance = (int)panel.NumTolerance.Value;
            bar.CooldownMs = (int)panel.NumCooldown.Value;

            var selectedKey = panel.CmbKey.SelectedItem as KeyOption;
            if (selectedKey != null)
            {
                bar.TriggerKeyVk = selectedKey.Vk;
            }
        }

        private void SettingControl_Changed(object sender, EventArgs e)
        {
            SaveUiToConfig();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (!NativeMethods.RegisterHotKey(Handle, HOTKEY_ID_TOGGLE, NativeMethods.MOD_NONE, VK_F8))
            {
                AppendLog("提示：全域快捷鍵 F8 可能已被其他程式佔用，請改用介面按鈕開關。");
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            _monitorTimer.Stop();
            NativeMethods.UnregisterHotKey(Handle, HOTKEY_ID_TOGGLE);
            SaveUiToConfig();
            base.OnFormClosing(e);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeMethods.WM_HOTKEY && m.WParam.ToInt32() == HOTKEY_ID_TOGGLE)
            {
                ToggleMonitoring();
                return;
            }
            base.WndProc(ref m);
        }

        private void SelectRegionForPanel(BarPanelControls panel)
        {
            if (_isMonitoring) ToggleMonitoring();

            _monitorTimer.Stop();
            Hide();
            Thread.Sleep(180);

            try
            {
                using (var selector = new RegionSelectForm(panel.BarName))
                {
                    if (selector.ShowDialog() == DialogResult.OK)
                    {
                        BarConfig bar = panel.GetConfig();
                        bar.Region = selector.SelectedRegion;

                        Thread.Sleep(120);
                        using (Bitmap sample = MpDetector.CaptureRegion(bar.Region))
                        {
                            bar.TargetColor = MpDetector.AutoSampleBarColor(sample);
                        }

                        int centerX = bar.RegionX + bar.RegionWidth / 2;
                        int centerY = bar.RegionY + bar.RegionHeight / 2;
                        string windowTitle = NativeMethods.GetWindowTitleAtPoint(centerX, centerY);
                        if (!string.IsNullOrEmpty(windowTitle) && string.IsNullOrEmpty(_txtTargetWindow.Text.Trim()))
                        {
                            _isLoadingUi = true;
                            _txtTargetWindow.Text = windowTitle;
                            _config.TargetWindowTitle = windowTitle;
                            _isLoadingUi = false;
                        }

                        UpdateBarLabels(panel);
                        SaveUiToConfig();
                        AppendLog(string.Format(
                            "[{0}] 已框選區域 ({1},{2} {3}x{4})，自動取樣顏色 RGB({5},{6},{7})。",
                            panel.BarName, bar.RegionX, bar.RegionY, bar.RegionWidth, bar.RegionHeight,
                            bar.TargetR, bar.TargetG, bar.TargetB));
                    }
                }
            }
            finally
            {
                Show();
                Activate();
                RefreshTimerState();
            }
        }

        private void PickColorForPanel(BarPanelControls panel)
        {
            if (_isMonitoring) ToggleMonitoring();

            _monitorTimer.Stop();
            Hide();
            Thread.Sleep(180);

            try
            {
                using (var picker = new ColorPickerForm())
                {
                    if (picker.ShowDialog() == DialogResult.OK)
                    {
                        BarConfig bar = panel.GetConfig();
                        bar.TargetColor = picker.SelectedColor;
                        UpdateBarLabels(panel);
                        SaveUiToConfig();
                        AppendLog(string.Format(
                            "[{0}] 已吸管取色：RGB({1}, {2}, {3})。",
                            panel.BarName, bar.TargetR, bar.TargetG, bar.TargetB));
                    }
                }
            }
            finally
            {
                Show();
                Activate();
                RefreshTimerState();
            }
        }

        private async void TestKeyForPanel(BarPanelControls panel)
        {
            panel.BtnTestKey.Enabled = false;
            string originalText = "測試 " + panel.BarName + " 按鍵 (3 秒後)";
            try
            {
                BarConfig bar = panel.GetConfig();
                string keyName = GetKeyName(panel);
                AppendLog(string.Format("[{0}] 測試按鍵：請於 3 秒內切回遊戲視窗，即將送出 [{1}]...", panel.BarName, keyName));
                for (int i = 3; i >= 1; i--)
                {
                    panel.BtnTestKey.Text = string.Format("倒數 {0} 秒...", i);
                    await Task.Delay(1000);
                }

                ushort vk = (ushort)bar.TriggerKeyVk;
                bool useScan = _config.UseScanCode;
                bool ok = await Task.Run(() =>
                {
                    lock (_sendKeyLock)
                    {
                        return NativeMethods.SendKeyPress(vk, useScan);
                    }
                });

                AppendLog(ok
                    ? string.Format("[{0}] 已測試送出按鍵 [{1}]（模式：{2}）。", panel.BarName, keyName, useScan ? "硬體掃描碼" : "標準虛擬鍵")
                    : string.Format("[{0}] 送出按鍵 [{1}] 失敗，請嘗試以系統管理員身分執行。", panel.BarName, keyName));
            }
            finally
            {
                panel.BtnTestKey.Text = originalText;
                panel.BtnTestKey.Enabled = true;
            }
        }

        private void ToggleMonitoring()
        {
            if (!_isMonitoring)
            {
                bool hpReady = _config.Hp.Enabled && _config.Hp.HasValidRegion;
                bool mpReady = _config.Mp.Enabled && _config.Mp.HasValidRegion;

                if (!hpReady && !mpReady)
                {
                    MessageBox.Show(
                        "請至少啟用並框選一個狀態條區域（HP 條或 MP 條）。",
                        "尚未設定監控區域",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                    return;
                }

                _isMonitoring = true;
                _hpPanel.LastTriggerUtc = DateTime.MinValue;
                _mpPanel.LastTriggerUtc = DateTime.MinValue;

                var activeParts = new List<string>();
                if (hpReady)
                {
                    activeParts.Add(string.Format("HP < {0:0.#}% 按 [{1}]", _config.Hp.ThresholdPercent, GetKeyName(_hpPanel)));
                }
                if (mpReady)
                {
                    activeParts.Add(string.Format("MP < {0:0.#}% 按 [{1}]", _config.Mp.ThresholdPercent, GetKeyName(_mpPanel)));
                }

                AppendLog("開始監控：" + string.Join("；", activeParts.ToArray()));
            }
            else
            {
                _isMonitoring = false;
                AppendLog("已停止監控。");
            }

            UpdateMonitoringUi();
            RefreshTimerState();
        }

        private void UpdateMonitoringUi()
        {
            if (_isMonitoring)
            {
                _btnToggle.Text = "停止監控（全域快捷鍵 F8）";
                _btnToggle.BackColor = Color.FromArgb(220, 38, 38);
                _lblStatusBadge.Text = "● 監控中";
                _lblStatusBadge.ForeColor = Color.FromArgb(22, 163, 74);
            }
            else
            {
                _btnToggle.Text = "開始監控（全域快捷鍵 F8）";
                _btnToggle.BackColor = Color.FromArgb(22, 163, 74);
                _lblStatusBadge.Text = "● 待命中";
                _lblStatusBadge.ForeColor = Color.DimGray;
            }
        }

        private void RefreshTimerState()
        {
            bool hasAnyRegion = _config.Hp.HasValidRegion || _config.Mp.HasValidRegion;
            if (!hasAnyRegion)
            {
                _monitorTimer.Stop();
                return;
            }

            if (_isMonitoring)
            {
                _monitorTimer.Interval = Math.Max(50, _config.CheckIntervalMs);
                _monitorTimer.Start();
            }
            else if (_chkLivePreview != null && _chkLivePreview.Checked)
            {
                _monitorTimer.Interval = 300;
                _monitorTimer.Start();
            }
            else
            {
                _monitorTimer.Stop();
            }
        }

        private void MonitorTimer_Tick(object sender, EventArgs e)
        {
            bool canTrigger = _isMonitoring;
            if (canTrigger && _config.OnlyWhenTargetWindowActive && !string.IsNullOrEmpty(_config.TargetWindowTitle))
            {
                string fgTitle = NativeMethods.GetForegroundWindowTitle();
                if (fgTitle.IndexOf(_config.TargetWindowTitle, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    canTrigger = false;
                }
            }

            // 優先偵測並觸發 HP（保命優先），接著處理 MP
            ProcessBarTick(_hpPanel, canTrigger);
            ProcessBarTick(_mpPanel, canTrigger);
        }

        private void ProcessBarTick(BarPanelControls panel, bool allowTrigger)
        {
            BarConfig bar = panel.GetConfig();
            if (!bar.HasValidRegion) return;

            try
            {
                using (Bitmap capture = MpDetector.CaptureRegion(bar.Region))
                using (MpAnalysisResult result = MpDetector.AnalyzeBitmap(
                    capture,
                    bar.TargetColor,
                    bar.ColorTolerance,
                    _config.Mode,
                    bar.ThresholdPercent,
                    buildPreview: true))
                {
                    UpdatePanelPreview(panel, bar, result);

                    if (!allowTrigger || !bar.Enabled) return;

                    if (_config.IgnoreWhenZeroPercent && result.Percent <= 0.1)
                    {
                        return;
                    }

                    if (result.Percent < bar.ThresholdPercent)
                    {
                        TryTriggerPanelKey(panel, bar, result.Percent);
                    }
                }
            }
            catch (Exception ex)
            {
                AppendLog(string.Format("[{0}] 偵測發生例外：{1}", panel.BarName, ex.Message));
            }
        }

        private static void UpdatePanelPreview(BarPanelControls panel, BarConfig bar, MpAnalysisResult result)
        {
            int pctInt = (int)Math.Round(result.Percent);
            pctInt = Math.Max(0, Math.Min(100, pctInt));
            panel.ProgressBar.Value = pctInt;
            panel.LblCurrentPercent.Text = string.Format("{0}：{1:0.0} %", panel.BarName, result.Percent);
            panel.LblCurrentPercent.ForeColor = result.Percent < bar.ThresholdPercent
                ? Color.FromArgb(220, 38, 38)
                : panel.AccentColor;

            if (result.OverlayPreview != null)
            {
                Image old = panel.PicPreview.Image;
                panel.PicPreview.Image = (Bitmap)result.OverlayPreview.Clone();
                if (old != null) old.Dispose();
            }
        }

        private void TryTriggerPanelKey(BarPanelControls panel, BarConfig bar, double currentPercent)
        {
            if (panel.IsSending) return;

            DateTime now = DateTime.UtcNow;
            if ((now - panel.LastTriggerUtc).TotalMilliseconds < bar.CooldownMs)
            {
                return;
            }

            panel.LastTriggerUtc = now;
            panel.IsSending = true;

            ushort vk = (ushort)bar.TriggerKeyVk;
            bool useScan = _config.UseScanCode;
            string keyName = GetKeyName(panel);
            double threshold = bar.ThresholdPercent;

            Task.Run(() =>
            {
                bool ok = false;
                try
                {
                    lock (_sendKeyLock)
                    {
                        ok = NativeMethods.SendKeyPress(vk, useScan);
                        Thread.Sleep(60);
                    }
                }
                finally
                {
                    panel.IsSending = false;
                }

                if (!IsDisposed)
                {
                    try
                    {
                        BeginInvoke((Action)(() =>
                        {
                            panel.TriggerCount++;
                            AppendLog(ok
                                ? string.Format("[{0}] 偵測為 {1:0.0}%（< {2:0.#}%）→ 自動按下 [{3}]（累計 {4} 次）",
                                    panel.BarName, currentPercent, threshold, keyName, panel.TriggerCount)
                                : string.Format("[{0}] 為 {1:0.0}% 但送出 [{2}] 失敗，請確認管理員權限。",
                                    panel.BarName, currentPercent, keyName));
                        }));
                    }
                    catch { }
                }
            });
        }

        private static string GetKeyName(BarPanelControls panel)
        {
            var opt = panel.CmbKey.SelectedItem as KeyOption;
            return opt != null ? opt.Name : (panel.BarName == "HP" ? "Delete (Del)" : "End");
        }

        private void AppendLog(string message)
        {
            string line = string.Format("[{0:HH:mm:ss}] {1}{2}", DateTime.Now, message, Environment.NewLine);
            if (_txtLog.TextLength > 14000)
            {
                _txtLog.Clear();
            }
            _txtLog.AppendText(line);
        }

        private static decimal ClampDecimal(decimal val, decimal min, decimal max)
        {
            if (val < min) return min;
            if (val > max) return max;
            return val;
        }

        private static bool IsRunAsAdministrator()
        {
            try
            {
                using (WindowsIdentity id = WindowsIdentity.GetCurrent())
                {
                    var principal = new WindowsPrincipal(id);
                    return principal.IsInRole(WindowsBuiltInRole.Administrator);
                }
            }
            catch
            {
                return false;
            }
        }
    }
}
