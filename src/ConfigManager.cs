using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;

namespace MpAutoEnd
{
    public enum DetectionMode
    {
        /// <summary>
        /// 尋找最右側有效填充位置（推薦：即使狀態條中間有數字文字遮擋仍能準確偵測）
        /// </summary>
        RightmostFill = 0,

        /// <summary>
        /// 計算整個狀態條中符合目標顏色的欄位比例
        /// </summary>
        FilledRatio = 1
    }

    public sealed class BarConfig
    {
        public bool Enabled { get; set; }
        public int RegionX { get; set; }
        public int RegionY { get; set; }
        public int RegionWidth { get; set; }
        public int RegionHeight { get; set; }

        public int TargetR { get; set; }
        public int TargetG { get; set; }
        public int TargetB { get; set; }

        /// <summary>
        /// 色彩容差（RGB 歐氏距離，建議 40 ~ 85）
        /// </summary>
        public int ColorTolerance { get; set; }

        /// <summary>
        /// 觸發門檻百分比（低於此值時按下按鍵，預設 50%）
        /// </summary>
        public double ThresholdPercent { get; set; }

        /// <summary>
        /// 觸發冷卻時間（毫秒），避免連續狂按
        /// </summary>
        public int CooldownMs { get; set; }

        /// <summary>
        /// 觸發按鍵的虛擬鍵碼（HP 預設 0x2E = Delete，MP 預設 0x23 = End）
        /// </summary>
        public int TriggerKeyVk { get; set; }

        public BarConfig()
        {
            Enabled = true;
            TargetR = 15;
            TargetG = 120;
            TargetB = 230;
            ColorTolerance = 60;
            ThresholdPercent = 50.0;
            CooldownMs = 1500;
            TriggerKeyVk = 0x23;
        }

        public static BarConfig CreateDefaultHp()
        {
            return new BarConfig
            {
                Enabled = true,
                TargetR = 225,
                TargetG = 38,
                TargetB = 12,
                ColorTolerance = 65,
                ThresholdPercent = 50.0,
                CooldownMs = 1000,
                TriggerKeyVk = 0x2E // Delete (Del)
            };
        }

        public static BarConfig CreateDefaultMp()
        {
            return new BarConfig
            {
                Enabled = true,
                TargetR = 15,
                TargetG = 120,
                TargetB = 230,
                ColorTolerance = 60,
                ThresholdPercent = 50.0,
                CooldownMs = 1500,
                TriggerKeyVk = 0x23 // End
            };
        }

        public Rectangle Region
        {
            get { return new Rectangle(RegionX, RegionY, RegionWidth, RegionHeight); }
            set
            {
                RegionX = value.X;
                RegionY = value.Y;
                RegionWidth = value.Width;
                RegionHeight = value.Height;
            }
        }

        public Color TargetColor
        {
            get { return Color.FromArgb(ClampByte(TargetR), ClampByte(TargetG), ClampByte(TargetB)); }
            set
            {
                TargetR = value.R;
                TargetG = value.G;
                TargetB = value.B;
            }
        }

        public bool HasValidRegion
        {
            get { return RegionWidth >= 4 && RegionHeight >= 2; }
        }

        private static int ClampByte(int value)
        {
            if (value < 0) return 0;
            if (value > 255) return 255;
            return value;
        }
    }

    public sealed class AppConfig
    {
        public BarConfig Hp { get; set; }
        public BarConfig Mp { get; set; }

        /// <summary>
        /// 偵測間隔（毫秒）
        /// </summary>
        public int CheckIntervalMs { get; set; }

        /// <summary>
        /// 是否使用硬體掃描碼模式（遊戲相容性更佳）
        /// </summary>
        public bool UseScanCode { get; set; }

        /// <summary>
        /// 偵測演算法模式
        /// </summary>
        public DetectionMode Mode { get; set; }

        /// <summary>
        /// 僅在目標視窗為前景時觸發（避免切到其他視窗誤按）
        /// </summary>
        public bool OnlyWhenTargetWindowActive { get; set; }

        /// <summary>
        /// 鎖定的目標視窗標題關鍵字
        /// </summary>
        public string TargetWindowTitle { get; set; }

        /// <summary>
        /// 當偵測到狀態條為 0% 時是否暫停觸發（防止讀取黑畫面或切場景誤按）
        /// </summary>
        public bool IgnoreWhenZeroPercent { get; set; }

        public AppConfig()
        {
            Hp = BarConfig.CreateDefaultHp();
            Mp = BarConfig.CreateDefaultMp();
            CheckIntervalMs = 200;
            UseScanCode = true;
            Mode = DetectionMode.RightmostFill;
            OnlyWhenTargetWindowActive = false;
            TargetWindowTitle = string.Empty;
            IgnoreWhenZeroPercent = false;
        }
    }

    public static class ConfigManager
    {
        public static string DefaultConfigPath
        {
            get
            {
                string dir = AppDomain.CurrentDomain.BaseDirectory;
                return Path.Combine(dir, "config.ini");
            }
        }

        public static AppConfig Load(string path)
        {
            var cfg = new AppConfig();
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                return cfg;
            }

            try
            {
                string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                foreach (string rawLine in lines)
                {
                    string line = rawLine.Trim();
                    if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";")) continue;

                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;

                    string key = line.Substring(0, eq).Trim();
                    string val = line.Substring(eq + 1).Trim();

                    int intVal;
                    double dblVal;
                    bool boolVal;

                    if (key.StartsWith("Hp."))
                    {
                        ApplyBarField(cfg.Hp, key.Substring(3), val);
                        continue;
                    }
                    if (key.StartsWith("Mp."))
                    {
                        ApplyBarField(cfg.Mp, key.Substring(3), val);
                        continue;
                    }

                    // 向下相容舊版僅 MP 設定檔鍵名
                    switch (key)
                    {
                        case "RegionX": if (int.TryParse(val, out intVal)) cfg.Mp.RegionX = intVal; break;
                        case "RegionY": if (int.TryParse(val, out intVal)) cfg.Mp.RegionY = intVal; break;
                        case "RegionWidth": if (int.TryParse(val, out intVal)) cfg.Mp.RegionWidth = intVal; break;
                        case "RegionHeight": if (int.TryParse(val, out intVal)) cfg.Mp.RegionHeight = intVal; break;
                        case "TargetR": if (int.TryParse(val, out intVal)) cfg.Mp.TargetR = intVal; break;
                        case "TargetG": if (int.TryParse(val, out intVal)) cfg.Mp.TargetG = intVal; break;
                        case "TargetB": if (int.TryParse(val, out intVal)) cfg.Mp.TargetB = intVal; break;
                        case "ColorTolerance": if (int.TryParse(val, out intVal)) cfg.Mp.ColorTolerance = intVal; break;
                        case "ThresholdPercent":
                            if (double.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out dblVal))
                                cfg.Mp.ThresholdPercent = dblVal;
                            break;
                        case "CooldownMs": if (int.TryParse(val, out intVal)) cfg.Mp.CooldownMs = intVal; break;
                        case "TriggerKeyVk": if (int.TryParse(val, out intVal)) cfg.Mp.TriggerKeyVk = intVal; break;

                        // 共用設定
                        case "CheckIntervalMs": if (int.TryParse(val, out intVal)) cfg.CheckIntervalMs = intVal; break;
                        case "UseScanCode": if (bool.TryParse(val, out boolVal)) cfg.UseScanCode = boolVal; break;
                        case "Mode":
                            if (int.TryParse(val, out intVal) && Enum.IsDefined(typeof(DetectionMode), intVal))
                                cfg.Mode = (DetectionMode)intVal;
                            break;
                        case "OnlyWhenTargetWindowActive": if (bool.TryParse(val, out boolVal)) cfg.OnlyWhenTargetWindowActive = boolVal; break;
                        case "TargetWindowTitle": cfg.TargetWindowTitle = val; break;
                        case "IgnoreWhenZeroPercent": if (bool.TryParse(val, out boolVal)) cfg.IgnoreWhenZeroPercent = boolVal; break;
                    }
                }
            }
            catch
            {
                // 設定檔損毀時退回預設值
            }

            return cfg;
        }

        private static void ApplyBarField(BarConfig bar, string field, string val)
        {
            int intVal;
            double dblVal;
            bool boolVal;

            switch (field)
            {
                case "Enabled": if (bool.TryParse(val, out boolVal)) bar.Enabled = boolVal; break;
                case "RegionX": if (int.TryParse(val, out intVal)) bar.RegionX = intVal; break;
                case "RegionY": if (int.TryParse(val, out intVal)) bar.RegionY = intVal; break;
                case "RegionWidth": if (int.TryParse(val, out intVal)) bar.RegionWidth = intVal; break;
                case "RegionHeight": if (int.TryParse(val, out intVal)) bar.RegionHeight = intVal; break;
                case "TargetR": if (int.TryParse(val, out intVal)) bar.TargetR = intVal; break;
                case "TargetG": if (int.TryParse(val, out intVal)) bar.TargetG = intVal; break;
                case "TargetB": if (int.TryParse(val, out intVal)) bar.TargetB = intVal; break;
                case "ColorTolerance": if (int.TryParse(val, out intVal)) bar.ColorTolerance = intVal; break;
                case "ThresholdPercent":
                    if (double.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out dblVal))
                        bar.ThresholdPercent = dblVal;
                    break;
                case "CooldownMs": if (int.TryParse(val, out intVal)) bar.CooldownMs = intVal; break;
                case "TriggerKeyVk": if (int.TryParse(val, out intVal)) bar.TriggerKeyVk = intVal; break;
            }
        }

        public static void Save(AppConfig cfg, string path)
        {
            if (cfg == null || string.IsNullOrEmpty(path)) return;

            var sb = new StringBuilder();
            sb.AppendLine("# HP / MP 自動偵測補水工具設定檔");
            AppendBarConfig(sb, "Hp", cfg.Hp);
            AppendBarConfig(sb, "Mp", cfg.Mp);
            sb.AppendLine("CheckIntervalMs=" + cfg.CheckIntervalMs);
            sb.AppendLine("UseScanCode=" + cfg.UseScanCode);
            sb.AppendLine("Mode=" + (int)cfg.Mode);
            sb.AppendLine("OnlyWhenTargetWindowActive=" + cfg.OnlyWhenTargetWindowActive);
            sb.AppendLine("TargetWindowTitle=" + (cfg.TargetWindowTitle ?? string.Empty).Replace("\r", "").Replace("\n", ""));
            sb.AppendLine("IgnoreWhenZeroPercent=" + cfg.IgnoreWhenZeroPercent);

            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
        }

        private static void AppendBarConfig(StringBuilder sb, string prefix, BarConfig bar)
        {
            if (bar == null) return;
            sb.AppendLine(prefix + ".Enabled=" + bar.Enabled);
            sb.AppendLine(prefix + ".RegionX=" + bar.RegionX);
            sb.AppendLine(prefix + ".RegionY=" + bar.RegionY);
            sb.AppendLine(prefix + ".RegionWidth=" + bar.RegionWidth);
            sb.AppendLine(prefix + ".RegionHeight=" + bar.RegionHeight);
            sb.AppendLine(prefix + ".TargetR=" + bar.TargetR);
            sb.AppendLine(prefix + ".TargetG=" + bar.TargetG);
            sb.AppendLine(prefix + ".TargetB=" + bar.TargetB);
            sb.AppendLine(prefix + ".ColorTolerance=" + bar.ColorTolerance);
            sb.AppendLine(prefix + ".ThresholdPercent=" + bar.ThresholdPercent.ToString("0.##", CultureInfo.InvariantCulture));
            sb.AppendLine(prefix + ".CooldownMs=" + bar.CooldownMs);
            sb.AppendLine(prefix + ".TriggerKeyVk=" + bar.TriggerKeyVk);
        }
    }
}
