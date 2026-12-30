<div align="center">

<img src="Assets/QuickExtract.png" width="96" height="96" alt="QuickExtract Logo" />

# QuickExtract

**Fast, clean, native Windows 11 Fluent double-click archive extractor.**

[![Build & Verify](https://github.com/HugoNguyenAn/QuickExtract/actions/workflows/build.yml/badge.svg)](https://github.com/HugoNguyenAn/QuickExtract/actions/workflows/build.yml)
[![Release](https://img.shields.io/github/v/release/HugoNguyenAn/QuickExtract?style=flat-square&color=0078D4&label=Release)](https://github.com/HugoNguyenAn/QuickExtract/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/HugoNguyenAn/QuickExtract/total?style=flat-square&color=2EA44F&label=Downloads)](https://github.com/HugoNguyenAn/QuickExtract/releases)
[![License: MIT](https://img.shields.io/badge/License-MIT-green.svg?style=flat-square)](LICENSE)
[![Platform](https://img.shields.io/badge/Platform-Windows%2011%20%2F%2010%20(x64)-0078D4?style=flat-square)](#requirements)
[![.NET](https://img.shields.io/badge/.NET-10.0-512BD4?style=flat-square&logo=dotnet&logoColor=white)](#build-from-source)
[![Free Forever](https://img.shields.io/badge/Free%20Forever-Open%20Source-brightgreen?style=flat-square)](#free-forever)
[![Offline](https://img.shields.io/badge/100%25%20Offline-Zero%20Telemetry-0F766E?style=flat-square)](SECURITY.md)

<p>
  <a href="#quick-install-for-users"><strong>Install Guide</strong></a> ·
  <a href="#features"><strong>Features</strong></a> ·
  <a href="#supported-formats"><strong>Formats</strong></a> ·
  <a href="#alternative-zero-install-winrar-registry-tweak"><strong>WinRAR .reg Tweak</strong></a> ·
  <a href="#build-from-source"><strong>Build from Source</strong></a> ·
  <a href="#tiếng-việt"><strong>Tiếng Việt</strong></a>
</p>

</div>

---

## Free Forever

**QuickExtract** is crafted for everyday Windows users who just want double-clicking a `.rar`, `.zip`, or `.7z` file to *extract cleanly and open the folder* — without ads, nag screens, or bloated menus.

- **Free Forever** — no trials, no license popups, no "Pro" tier.
- **Open Source (MIT)** — transparent, auditable, and free to fork or modify.
- **100% Offline & Private** — zero telemetry, zero analytics, zero network calls, zero accounts.
- **Tiny Native Footprint** — `.NET 10` WPF Fluent Mica app (~380 KB single-file exe) with **Per-Monitor V2 DPI** awareness and **Long Path** support.

---

## Features

- **One Double-Click Extract Popup** — Double-click any archive to get a crisp Windows 11 **Fluent Mica** popup showing file size, item count, uncompressed size, and encryption status.
- **Smart Single-Root Detection** — Automatically detects when an archive already contains a single root folder and avoids ugly `Folder\Folder` double nesting.
- **Auto-Rename Collisions** — If the destination folder already exists, QuickExtract safely extracts into `Name (2)`, `Name (3)`, etc. instead of overwriting files.
- **Multi-Part & Compound Archive Ready** — Handles multi-volume `.part01.rar` and double-compressed `.tar.gz` / `.tar.bz2` / `.tar.xz` archives seamlessly.
- **Password Protection Support** — Automatically detects encrypted archives, prompts inline for the password, and shows clear feedback when a password is incorrect.
- **Full Unicode Support** — Preserves Vietnamese, Japanese, Chinese, Korean, emoji, and special-character filenames via UnRAR UTF-16LE (`-scu`) and CRLF-safe parsing for NanaZip / 7-Zip.
- **Auto-Open Folder** — Cleanly opens the extracted folder in File Explorer right when extraction finishes (via `ShellExecuteW`).
- **Native Windows 11 Default Apps Integration** — Registers properly under `HKCU\Software\Classes\QuickExtract.Archive`, `Capabilities`, and `RegisteredApplications`, so your default app choice stays permanent across restarts. Automatically backs up previous registry values to `%LOCALAPPDATA%\QuickExtract\backup-reg.json`.
- **Dark / Light Mode & Accent Sync** — Automatically mirrors your Windows theme, system accent color, and display scaling.
- **External Viewer Shortcut** — Need to peek inside without extracting? Jump straight to WinRAR or NanaZip if installed.

---

## Supported Formats

| Primary (Recommended Default) | Additional Supported Formats |
| --- | --- |
| `.rar`, `.zip`, `.7z` | `.tar`, `.gz`, `.bz2`, `.xz`, `.tgz`, `.tbz2`, `.txz`, `.zipx`, `.z`, `.lzh`, `.arj` |

QuickExtract automatically uses the best extraction engine already available on your PC:

| Engine | Best For | Auto-Detected Path |
| --- | --- | --- |
| **UnRAR** *(WinRAR)* | `.rar` (full RAR5, recovery, multi-volume) | `Program Files\WinRAR\UnRAR.exe` |
| **NanaZip** *(Recommended)* | `.zip`, `.7z`, `.tar`, `.gz`, `.bz2`, `.xz`, etc. | `%LOCALAPPDATA%\Microsoft\WindowsApps\NanaZipC.exe` |
| **7-Zip** | Fallback for all standard archive formats | `Program Files\7-Zip\7z.exe` |

---

## Quick Install (For Users)

### Step 1 — Make sure you have an extraction engine

If you already have **NanaZip**, **7-Zip**, or **WinRAR**, skip straight to Step 2.  
Otherwise, open **PowerShell / Terminal** and install free open-source **NanaZip** in one line:

```powershell
winget install --id M2Team.NanaZip -e
```

### Step 2 — Download & launch QuickExtract

1. Go to [**Releases**](https://github.com/HugoNguyenAn/QuickExtract/releases/latest).
2. Download **`QuickExtract-v1.0.3-win-x64.zip`** (and optionally `SHA256SUMS.txt`).
3. Extract it to a permanent folder (recommended: `%LOCALAPPDATA%\Programs\QuickExtract\`).
4. Run **`QuickExtract.exe`**.

### Step 3 — Set as Default App on Windows 11

1. In QuickExtract's Control Window, click **`Đăng ký`** (Register).
2. Click **`Mặc định Windows…`** (Windows Default Apps).
3. Choose **QuickExtract** for `.rar`, `.zip`, and `.7z` (and any other formats you prefer).
4. Done! Double-clicking any archive now pops up QuickExtract immediately — and stays permanent after restarting Windows.

> **Verify file integrity (PowerShell):**
> ```powershell
> Get-FileHash .\QuickExtract-v1.0.3-win-x64.zip -Algorithm SHA256
> ```
> Compare the hash with `SHA256SUMS.txt` on the Release page.

### Requirements

- Windows 11 (recommended) or Windows 10 (1809+, x64)
- [.NET 10 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/10.0) *(required for the lightweight framework-dependent build)*
- At least one installed engine: **NanaZip**, **7-Zip**, or **WinRAR** *(WinRAR recommended if you frequently extract RAR5 archives)*

---

## CLI Commands (Optional)

| Command | Action |
| --- | --- |
| `QuickExtract.exe` | Opens the Control & Status panel |
| `QuickExtract.exe "path\to\file.rar"` | Opens the quick extract popup for that archive |
| `QuickExtract.exe --install` | Silently registers QuickExtract in `HKCU` Default Apps |
| `QuickExtract.exe --uninstall` | Silently removes registration and restores backup |
| `QuickExtract.exe --status` | Writes current registration status JSON to `%LOCALAPPDATA%\QuickExtract\last-cli.txt` |

---

## Alternative: Zero-Install WinRAR Registry Tweak (`.reg`)

If you already use **WinRAR** (installed at `C:\Program Files\WinRAR\WinRAR.exe`) and want instant double-click extraction **without installing any app or `.NET` runtime**, this repository also includes a tiny per-user registry tweak:

- **Apply:** [`extras/winrar_doubleclick_extract.reg`](extras/winrar_doubleclick_extract.reg)
- **Undo / Restore default:** [`extras/winrar_doubleclick_undo.reg`](extras/winrar_doubleclick_undo.reg)

### What it does
Overrides only your current user (`HKEY_CURRENT_USER`) open command for `.rar` and `.zip` associated with WinRAR:

```reg
[HKEY_CURRENT_USER\Software\Classes\WinRAR.ZIP\shell\open\command]
@="\"C:\\Program Files\\WinRAR\\WinRAR.exe\" x -ad \"%1\""

[HKEY_CURRENT_USER\Software\Classes\WinRAR\shell\open\command]
@="\"C:\\Program Files\\WinRAR\\WinRAR.exe\" x -ad \"%1\""
```

- `x` — Extract with full directory structure preserved.
- `-ad` — Automatically append the archive name to the destination path (creates a clean subfolder instead of dumping files loose).
- `"%1"` — Passes the double-clicked archive path safely (supports spaces & Unicode paths).
- Uses `HKCU` only — **no administrator rights required** and **never modifies system-wide `HKLM` settings**.

### How to use
1. Download [`winrar_doubleclick_extract.reg`](https://github.com/HugoNguyenAn/QuickExtract/releases/download/v1.0.3/winrar_doubleclick_extract.reg) (or from [`extras/`](extras/winrar_doubleclick_extract.reg)).
2. Double-click `winrar_doubleclick_extract.reg` → click **Yes** → **OK**.
3. Double-clicking any `.rar` or `.zip` file owned by WinRAR now extracts immediately into its own subfolder.

### How to undo
Double-click [`extras/winrar_doubleclick_undo.reg`](extras/winrar_doubleclick_undo.reg) → **Yes** → **OK**. It deletes the two `HKCU` override keys so Windows falls back cleanly to WinRAR's default GUI-open behavior.

### QuickExtract App vs WinRAR `.reg` Tweak

| Feature | QuickExtract App (`v1.0.3`) | WinRAR `.reg` Tweak |
| --- | --- | --- |
| Requires `.NET 10 Runtime` | Yes (x64 Desktop Runtime) | **No** (0 KB app, WinRAR only) |
| Requires WinRAR installed | No (works with NanaZip, 7-Zip, or WinRAR) | Yes (`C:\Program Files\WinRAR\WinRAR.exe`) |
| Supported formats | 14 formats (`.rar`, `.zip`, `.7z`, `.tar`, `.gz`, `.bz2`, `.xz`, ...) | `.rar`, `.zip` (WinRAR ProgIDs) |
| Smart single-root folder detection (avoids `Folder\Folder`) | **Yes** | No (always creates subfolder via `-ad`) |
| Auto-rename collision (`Name (2)`) | **Yes** | No (WinRAR overwrite prompt) |
| Fluent Mica popup & auto-open Explorer | **Yes** | Uses WinRAR's progress dialog |
| Inline password error feedback | **Yes** | Uses WinRAR's password dialog |
| Undo / restore | Click **Gỡ đăng ký** | Double-click `winrar_doubleclick_undo.reg` |

> **Tip:** If your WinRAR is installed in `C:\Program Files (x86)\WinRAR\WinRAR.exe`, open the `.reg` file in Notepad and adjust the path before importing.

---

## Data Storage & Clean Uninstall

All user data stays strictly on your PC under `%LOCALAPPDATA%\QuickExtract\`:

- `settings.json` — User preferences
- `backup-reg.json` — Backup of previous file-association registry keys
- `last-cli.txt` / `last-error.txt` — Optional diagnostic output

**To uninstall cleanly:**
1. Open QuickExtract → click **`Gỡ đăng ký`** (Unregister) — or run `QuickExtract.exe --uninstall`.
2. Delete the folder containing `QuickExtract.exe`.
3. Optionally delete `%LOCALAPPDATA%\QuickExtract\`.

---

## Build From Source

Requires the **.NET 10 SDK** on Windows:

```powershell
git clone https://github.com/HugoNguyenAn/QuickExtract.git
cd QuickExtract
.\verify.ps1
```

To publish a compact single-file executable (framework-dependent, win-x64):

```powershell
dotnet publish QuickExtract.csproj -c Release -r win-x64 --no-self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=false -o dist\QuickExtract-v1.0.3-win-x64
```

### Project Structure

```text
QuickExtract/
├── .github/workflows/build.yml   # Automated CI build & verification
├── Assets/
│   ├── QuickExtract.ico          # Multi-resolution Windows app icon
│   └── QuickExtract.png          # README logo preview
├── extras/
│   ├── winrar_doubleclick_extract.reg  # Zero-install WinRAR HKCU double-click extract tweak
│   └── winrar_doubleclick_undo.reg     # Restore default WinRAR double-click behavior
├── Models/
│   ├── AppSettings.cs            # Local JSON preferences
│   └── ArchiveInfo.cs            # Archive metadata & base-name logic
├── Services/
│   ├── ArchiveService.cs         # UnRAR / NanaZipC / 7-Zip engine runner & parser
│   ├── RegistryManager.cs        # Windows 11 Default Apps registration & backup
│   ├── ShellIntegration.cs       # Explorer launch & multi-monitor DPI centering
│   └── ThemeHelper.cs            # Mica backdrop, Dark/Light & accent color sync
├── Views/
│   ├── ControlWindow.xaml(.cs)   # Status, Default Apps & engine diagnostics panel
│   └── ExtractWindow.xaml(.cs)   # Double-click quick extraction popup
├── App.xaml(.cs)                 # Entry point, CLI flags & resource dictionary
├── app.manifest                  # Per-Monitor V2 DPI & long-path manifest
├── QuickExtract.csproj           # .NET 10 WPF project definition
├── NativeMethods.txt             # CsWin32 source-generator config
├── CHANGELOG.md                  # Release history
├── LICENSE                       # MIT License
├── SECURITY.md                   # Privacy & verification policy
└── verify.ps1                    # Automated version, privacy & build check
```

---

## Tiếng Việt

**QuickExtract** là tiện ích giải nén nhanh khi **double-click** file nén trên Windows 11 — giao diện **Fluent Mica** mượt mà, **miễn phí mãi mãi, mã nguồn mở (MIT), chạy offline 100%, không quảng cáo, không thu thập dữ liệu**.

### Cài đặt nhanh trong 3 bước

1. **Đảm bảo có engine giải nén**: Nếu máy đã cài **NanaZip**, **7-Zip**, hoặc **WinRAR** thì bỏ qua bước này. Nếu chưa có, mở Terminal / PowerShell chạy:
   ```powershell
   winget install --id M2Team.NanaZip -e
   ```
2. **Tải và mở QuickExtract**: Vào mục [**Releases**](https://github.com/HugoNguyenAn/QuickExtract/releases/latest), tải **`QuickExtract-v1.0.3-win-x64.zip`**, giải nén ra thư mục cố định (khuyên dùng `%LOCALAPPDATA%\Programs\QuickExtract\`) rồi chạy `QuickExtract.exe`.
3. **Đặt làm ứng dụng mặc định Windows 11**:
   - Trong cửa sổ QuickExtract bấm **`Đăng ký`** → **`Mặc định Windows…`**.
   - Chọn **QuickExtract** cho `.rar`, `.zip`, `.7z` (và các đuôi bạn muốn).
   - Từ giờ chỉ cần double-click file nén là giải nén gọn gàng, **giữ vĩnh viễn qua restart**.

### Điểm nổi bật

- **Thông minh chống lồng thư mục**: Tự nhận diện file nén đã có 1 thư mục gốc để không bị `Thư mục\Thư mục`.
- **Không ghi đè nhầm**: Thư mục trùng tên sẽ tự đổi sang `Tên (2)`, `Tên (3)`.
- **Hỗ trợ đầy đủ tiếng Việt & Unicode**, file nhiều phần (`.part01.rar`), `.tar.gz/.bz2/.xz`, và file có mật khẩu.
- **Tự mở thư mục trong File Explorer** ngay sau khi giải nén xong.
- **Đồng bộ Dark/Light, màu Accent Windows, nét căng trên màn hình HiDPI**.
- **Gỡ sạch bất cứ lúc nào**: Bấm **`Gỡ đăng ký`** trong app (tự khôi phục registry cũ từ `backup-reg.json`).

### Lựa chọn phụ siêu nhẹ (không cần cài app): File `.reg` cho WinRAR

Nếu máy sếp/bạn đã cài sẵn **WinRAR** (`C:\Program Files\WinRAR\WinRAR.exe`) và chỉ muốn double-click `.rar` / `.zip` là giải nén ngay mà không cần cài thêm `.NET`:

- **Bật:** Tải và double-click [`extras/winrar_doubleclick_extract.reg`](extras/winrar_doubleclick_extract.reg) → **Yes** → **OK** (chạy lệnh `WinRAR.exe x -ad "%1"` riêng trong `HKCU`, không cần quyền Admin, tự tạo thư mục con theo tên file nén).
- **Gỡ / về mặc định WinRAR:** Double-click [`extras/winrar_doubleclick_undo.reg`](extras/winrar_doubleclick_undo.reg) → **Yes** → **OK**.
- Lưu ý: bản app **QuickExtract** vẫn thông minh hơn vì tự chống lồng thư mục (`Folder\Folder`), tự đổi tên `Tên (2)`, tự mở Explorer, hỗ trợ 14 định dạng (`.7z`, `.tar`, `.gz`, `.bz2`, `.xz`...) và chạy được với NanaZip/7-Zip.

---

## Contributing

Issues and pull requests are welcome! Please run `.\verify.ps1` before submitting a PR to confirm version sync, privacy hygiene, and a clean Release build.

## License

Licensed under the [MIT License](LICENSE) — © 2026 [HugoNguyenAn](https://github.com/HugoNguyenAn).
