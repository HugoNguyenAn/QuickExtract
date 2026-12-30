# Changelog

All notable changes to **QuickExtract** are documented in this file.

## [1.0.3] - 2026-12-31

### Improved
- Crisp HiDPI application icon rendering across high-DPI displays.
- Auto-refresh registration & default-app status whenever the Control Window regains focus.
- Prominent Fluent Accent button styling for setting Windows 11 Default Apps.
- Added `Microsoft.Windows.CsWin32` compile-time source generator package for clean Win32 interop.

## [1.0.2] - 2026-12-31

### Added
- Native Windows 11 **Fluent Mica** UI with automatic Dark/Light theme and Windows accent color sync.
- Per-Monitor V2 DPI awareness and long-path awareness (`app.manifest`).
- Double-click quick extraction popup for `.rar`, `.zip`, `.7z`, `.tar`, `.gz`, `.bz2`, `.xz`, `.tgz`, `.tbz2`, `.txz`, `.zipx`, `.z`, `.lzh`, and `.arj`.
- Smart single-root folder detection (avoids ugly `Folder\Folder` double nesting) and automatic collision renaming (`Name (2)`).
- Password-protected archive detection with clear inline wrong-password feedback.
- Full Unicode filename support via UnRAR UTF-16LE (`-scu`) and CRLF-safe parser for NanaZipC / 7-Zip.
- Opens destination folder cleanly in File Explorer after extraction via `ShellExecuteW`.
- Proper Windows 11 Default Apps registration (`HKCU\Software\Classes\QuickExtract.Archive`, `Capabilities`, `RegisteredApplications`) with automatic backup to `%LOCALAPPDATA%\QuickExtract\backup-reg.json`.
- Control & Status panel with engine detection (`NanaZip`, `UnRAR`, `7-Zip`), register/unregister toggle, and quick Windows Default Apps launcher.
