# MpAutoEnd — 【LOOTANIA 路塔尼亞】HP / MP 自動偵測補水工具

![Game](https://img.shields.io/badge/Game-LOOTANIA%20%E8%B7%AF%E5%A1%94%E5%B0%BC%E4%BA%9E-e11d48?style=flat-square)
![Platform](https://img.shields.io/badge/Platform-Windows%2010%20%2F%2011-0078D6?style=flat-square)
![Framework](https://img.shields.io/badge/.NET%20Framework-4.x%20(Built--in)-512BD4?style=flat-square)
![License](https://img.shields.io/badge/License-MIT-green?style=flat-square)
![Size](https://img.shields.io/badge/Binary-~50%20KB%20Portable-orange?style=flat-square)

**MpAutoEnd** 是一款專為 **【LOOTANIA 路塔尼亞】** 調校的極輕量、免安裝 Windows 原生單一執行檔（約 50 KB），即時偵測遊戲畫面下方的 **HP 血量條** 與 **MP 魔力條**，當數值低於設定門檻（預設 `50%`）時，自動按下對應藥水鍵（預設 **HP 紅水按 `Delete (Del)`**、**MP 藍水按 `End`**）。

本工具完全不讀取、不修改遊戲記憶體，僅透過標準 Windows GDI 畫面擷取與 `SendInput` 硬體掃描碼模擬按鍵，同時也相容其他具有橫向 HP / MP 狀態條的遊戲。

---

## 功能特色

- **專為【LOOTANIA 路塔尼亞】預設最佳化**：
  - 內建對齊《LOOTANIA 路塔尼亞》介面之 **HP 紅條**（`RGB(225, 38, 12)`、容差 `65`）與 **MP 藍條**（`RGB(15, 120, 230)`、容差 `60`）參數，框選即可精準辨識。
  - 預設對應常見藥水快捷鍵：**HP → `Delete (Del)`**（冷卻 `1000 ms`）、**MP → `End`**（冷卻 `1500 ms`），皆可自由改選其他按鍵。
- **HP + MP 雙條獨立監控與補血優先**：
  - 兩條各自獨立設定啟用開關、框選區域、觸發門檻（`1% ~ 99%`）、色彩容差、按鍵與冷卻時間。
  - 當 HP 與 MP 同時低於門檻時，**優先送出 HP 補血鍵**，並透過序列化鎖間隔 `60 ms` 後再送出 MP 鍵，避免兩鍵同時送出被遊戲吃掉。
- **視覺化拖曳框選＋像素放大鏡吸管**：
  - 支援多螢幕與高 DPI 縮放，框選時自動定格畫面並顯示 50% 中線參考。
  - 放開滑鼠後自動取樣條狀代表色，另提供 11×11 像素放大鏡吸管微調。
- **防文字遮擋演算法與即時視覺預覽**：
  - 預設採用「最右填充位置」演算法，即使有數字或雜訊干擾仍能準確判定比例。
  - 主視窗即時顯示辨識預覽條（頂部亮綠線＝已辨識色彩、黃／紅線＝門檻、白線＝目前偵測位置）。
- **遊戲相容按鍵模擬與測試**：
  - 採用 Win32 `SendInput` 硬體掃描碼（Scan Code）並正確附加 `KEYEVENTF_EXTENDEDKEY`，確保 `Delete`、`End` 等擴充鍵不會被誤判為小鍵盤數字鍵。
  - 內建「**3 秒倒數測試按鍵**」，方便直接切回《LOOTANIA 路塔尼亞》驗證是否順利喝水。
- **完善防誤觸保護**：
  - 全域快捷鍵 **`F8`** 一鍵啟動／暫停監控。
  - 支援「**條狀為 0% 時略過**」（過傳點、換圖黑畫面不誤喝水）。
  - 支援「**僅在視窗標題包含指定文字時觸發**」（切出遊戲看攻略或聊天不亂按鍵）。
  - 設定自動儲存在同目錄 `config.ini`，下次開啟免重新框選。

---

## 系統需求

- Windows 10 / Windows 11（內建 .NET Framework 4.x，無須安裝任何額外執行環境）

---

## 快速使用教學（LOOTANIA 路塔尼亞）

### 1. 下載執行檔
前往本專案的 **[Releases](../../releases)** 頁面，下載最新版本的 `MpAutoEnd.exe` 或 `MpAutoEnd-v1.0.0-win.zip` 解壓即可直接執行。

> **權限提醒**：若《LOOTANIA 路塔尼亞》客戶端是以管理員權限執行，請對 `MpAutoEnd.exe` 按滑鼠右鍵選擇「**以系統管理員身分執行（Run as administrator）**」，否則 Windows UIPI 安全機制會阻擋按鍵送入遊戲。

### 2. 操作步驟
1. 啟動《LOOTANIA 路塔尼亞》並確認藥水已放上快捷鍵（預設 `Del` 紅水、`End` 藍水，或於本程式自行修改對應鍵）。
2. 執行 `MpAutoEnd.exe`。
3. 點擊「**框選 HP 條區域**」，用滑鼠左鍵框住畫面下方 `HP` 字樣右側的整條**紅色長條**（不用包含左邊 `HP` 文字與右邊數字）。
4. 點擊「**框選 MP 條區域**」，用滑鼠左鍵框住 `MP` 字樣右側的整條**藍色長條**。
5. 確認「即時預覽條」上方的亮綠線與顯示百分比正確。
6. 建議勾選「**條狀為 0% 時略過**」與「**僅在視窗標題包含以下文字時觸發**」防止換圖或切視窗誤喝水。
7. 點擊「**測試 HP 按鍵 (3 秒後)**」與「**測試 MP 按鍵 (3 秒後)**」切回遊戲確認能正常喝水。
8. 按下 **`F8`**（或點擊「開始監控」）即可開始自動補水！

---

## 常見問題排解

1. **偵測百分比正確，但遊戲內沒有喝水反應？**
   - 確認遊戲視窗位於最前景，並對 `MpAutoEnd.exe` 右鍵選擇「**以系統管理員身分執行**」。
   - 若仍無反應，請取消勾選「**硬體掃描碼送鍵**」改用標準虛擬鍵碼再測試。
2. **即時預覽畫面是全黑的？**
   - 請將遊戲顯示模式改為「**無邊框視窗（Borderless Windowed）**」或「**視窗模式（Windowed）**」，避免全螢幕獨佔模式封鎖 GDI 截圖。
3. **過傳點或切出桌面時誤喝水？**
   - 請勾選「**條狀為 0% 時略過（防換圖／黑畫面誤喝水）**」及「**僅在視窗標題包含以下文字時觸發**」。

---

## 從原始碼自行編譯

免安裝 Visual Studio，直接使用 Windows 內建 `.NET Framework` 的 `csc.exe` 即可一鍵編譯：

```powershell
# 僅編譯執行檔（輸出至 dist\MpAutoEnd.exe）
powershell -ExecutionPolicy Bypass -File .\build.ps1

# 編譯並打包 Release ZIP 與 SHA256 校驗碼
powershell -ExecutionPolicy Bypass -File .\build.ps1 -Version 1.0.0 -Package
```

### 專案目錄結構

```text
.
├── src/
│   ├── AssemblyInfo.cs    # 執行檔版本與中繼資料
│   ├── Program.cs         # 應用程式進入點與高 DPI 感知啟用
│   ├── NativeMethods.cs   # Win32 SendInput、全域熱鍵與視窗查詢 P/Invoke
│   ├── ConfigManager.cs   # HP / MP 設定模型與 config.ini 讀寫
│   ├── MpDetector.cs      # 螢幕區域擷取、自動取色與條狀比例分析引擎
│   ├── OverlayForms.cs    # 多螢幕拖曳框選遮罩與 11x11 像素放大鏡吸管
│   └── MainForm.cs        # HP / MP 雙卡片圖形化操作介面與防衝突送鍵排程
├── .github/workflows/
│   └── release.yml        # GitHub Actions 自動編譯與發佈工作流
├── build.ps1              # 本地一鍵編譯與打包腳本
├── CHANGELOG.md           # 版本更新紀錄
├── LICENSE                # MIT 開源授權條款
└── README.md              # 專案說明文件
```

---

## 免責聲明

本工具僅供個人學習螢幕影像辨識、Windows API（GDI / `SendInput`）開發與操作輔助研究用途，不涉及任何遊戲記憶體讀寫或封包竄改。請遵守《LOOTANIA 路塔尼亞》與相關平台之使用者服務條款，使用本工具所產生之任何風險與責任由使用者自行承擔。
