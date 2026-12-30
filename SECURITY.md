# Security Policy

## Privacy & Offline Guarantee

QuickExtract runs **100% locally and offline**:

- Zero telemetry, analytics, ads, or crash-reporting uploads.
- Zero external network connections.
- Archive contents and passwords are only passed locally to your installed extractor engine (`UnRAR.exe`, `NanaZipC.exe`, or `7z.exe`) and are never logged or saved to disk.
- All configuration and registry backups stay strictly under `%LOCALAPPDATA%\QuickExtract\`.

## Verifying Downloads

Official releases are published exclusively at:
<https://github.com/HugoNguyenAn/QuickExtract/releases>

Verify the downloaded archive checksum against `SHA256SUMS.txt` from the release page:

```powershell
Get-FileHash .\QuickExtract-v1.0.3-win-x64.zip -Algorithm SHA256
```

## Reporting a Vulnerability

If you discover a security issue, please report it privately via this repository's **Security → Advisories** tab instead of opening a public issue.
