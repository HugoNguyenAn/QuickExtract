using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Microsoft.Win32;
using QuickExtract.Models;

namespace QuickExtract.Services;

public sealed class RegistryBackup
{
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public Dictionary<string, ProgIdCommandBackup> ProgIds { get; set; } = new();
}

public sealed class ProgIdCommandBackup
{
    public bool Existed { get; set; }
    public string? DefaultCommand { get; set; }
    public bool DelegateExecuteExisted { get; set; }
    public string? DelegateExecuteValue { get; set; }
}

public sealed record InstallStatus(
    bool IsRegistered,
    bool IsDefaultForRar,
    bool IsDefaultForZip,
    string InstalledExePath,
    List<ExtensionStatus> Extensions);

public sealed record ExtensionStatus(
    string Extension,
    string EffectiveProgId,
    string EffectiveCommand,
    bool IsHandledByQuickExtract);

public static class RegistryManager
{
    public const string ProgId = "QuickExtract.Archive";
    public const string AppRegistryName = "QuickExtract";

    public static readonly string[] TargetExtensions =
    [
        ".rar", ".zip", ".7z", ".tar", ".gz", ".bz2", ".xz",
        ".tgz", ".tbz2", ".txz", ".zipx", ".z", ".lzh", ".arj"
    ];

    private static readonly string[] LegacyOverriddenProgIds =
    [
        "WinRAR",
        "WinRAR.ZIP",
        "CompressedFolder",
        "ArchiveFolder"
    ];

    public static string BackupPath => Path.Combine(AppSettings.AppDataDir, "backup-reg.json");
    public static string InstallDir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Programs",
        "QuickExtract");
    public static string InstalledExePath => Path.Combine(InstallDir, "QuickExtract.exe");

    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
    private static extern int AssocQueryString(
        uint flags,
        uint str,
        string pszAssoc,
        string? pszExtra,
        StringBuilder pszOut,
        ref uint pcchOut);

    private const uint ASSOCSTR_COMMAND = 1;
    private const uint ASSOCSTR_PROGID = 20;

    private static string QueryAssoc(string extension, uint assocStr)
    {
        try
        {
            uint len = 1024;
            var sb = new StringBuilder((int)len);
            int hr = AssocQueryString(0, assocStr, extension, "open", sb, ref len);
            return hr == 0 ? sb.ToString() : string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }

    public static InstallStatus GetStatus()
    {
        bool isRegistered = false;
        using (var regKey = Registry.CurrentUser.OpenSubKey($@"Software\Classes\{ProgId}\shell\open\command"))
        {
            isRegistered = IsQuickExtractCommand(regKey?.GetValue(null) as string ?? string.Empty);
        }

        var exts = new List<ExtensionStatus>();
        foreach (var ext in TargetExtensions)
        {
            string progId = QueryAssoc(ext, ASSOCSTR_PROGID);
            string cmd = QueryAssoc(ext, ASSOCSTR_COMMAND);
            exts.Add(new ExtensionStatus(ext, progId, cmd, IsQuickExtractCommand(cmd)));
        }

        bool isRar = exts.Any(e => e.Extension == ".rar" && e.IsHandledByQuickExtract);
        bool isZip = exts.Any(e => e.Extension == ".zip" && e.IsHandledByQuickExtract);
        return new InstallStatus(isRegistered, isRar, isZip, GetCurrentExePath(), exts);
    }

    public static void Install(string? exePathOverride = null)
    {
        string exePath = Path.GetFullPath(exePathOverride ?? GetCurrentExePath());
        string commandValue = $"\"{exePath}\" \"%1\"";

        // Restore any legacy ProgId overrides we may have written earlier (keeps WinRAR/NanaZip clean for Open With).
        RestoreLegacyProgIdOverrides();

        // 1. Register dedicated QuickExtract.Archive ProgId
        using (var pidKey = Registry.CurrentUser.CreateSubKey($@"Software\Classes\{ProgId}", writable: true))
        {
            pidKey.SetValue(null, "File nén (QuickExtract)", RegistryValueKind.String);
            pidKey.SetValue("FriendlyTypeName", "File nén (QuickExtract)", RegistryValueKind.String);
        }
        using (var iconKey = Registry.CurrentUser.CreateSubKey($@"Software\Classes\{ProgId}\DefaultIcon", writable: true))
        {
            iconKey.SetValue(null, $"\"{exePath}\",0", RegistryValueKind.String);
        }
        using (var cmdKey = Registry.CurrentUser.CreateSubKey($@"Software\Classes\{ProgId}\shell\open\command", writable: true))
        {
            cmdKey.SetValue(null, commandValue, RegistryValueKind.String);
        }

        // 2. Register Applications\QuickExtract.exe
        using (var appKey = Registry.CurrentUser.CreateSubKey(@"Software\Classes\Applications\QuickExtract.exe", writable: true))
        {
            appKey.SetValue("FriendlyAppName", "QuickExtract", RegistryValueKind.String);
        }
        using (var appCmdKey = Registry.CurrentUser.CreateSubKey(@"Software\Classes\Applications\QuickExtract.exe\shell\open\command", writable: true))
        {
            appCmdKey.SetValue(null, commandValue, RegistryValueKind.String);
        }
        using (var supKey = Registry.CurrentUser.CreateSubKey(@"Software\Classes\Applications\QuickExtract.exe\SupportedTypes", writable: true))
        {
            foreach (var ext in TargetExtensions)
            {
                supKey.SetValue(ext, string.Empty, RegistryValueKind.String);
            }
        }

        // 3. Register Capabilities & RegisteredApplications (official Windows 11 Default Apps integration)
        using (var capKey = Registry.CurrentUser.CreateSubKey(@"Software\QuickExtract\Capabilities", writable: true))
        {
            capKey.SetValue("ApplicationName", "QuickExtract", RegistryValueKind.String);
            capKey.SetValue("ApplicationDescription", "Bảng giải nén Windows 11 hiện đại — Double-click file RAR/ZIP, nhấn Enter để giải nén ngay.", RegistryValueKind.String);
            capKey.SetValue("ApplicationIcon", $"\"{exePath}\",0", RegistryValueKind.String);
        }
        using (var faKey = Registry.CurrentUser.CreateSubKey(@"Software\QuickExtract\Capabilities\FileAssociations", writable: true))
        {
            foreach (var ext in TargetExtensions)
            {
                faKey.SetValue(ext, ProgId, RegistryValueKind.String);
            }
        }
        using (var regApps = Registry.CurrentUser.CreateSubKey(@"Software\RegisteredApplications", writable: true))
        {
            regApps.SetValue(AppRegistryName, @"Software\QuickExtract\Capabilities", RegistryValueKind.String);
        }

        // 4. Register OpenWithProgids + subtle right-click menu entry
        foreach (var ext in TargetExtensions)
        {
            using (var owp = Registry.CurrentUser.CreateSubKey($@"Software\Classes\{ext}\OpenWithProgids", writable: true))
            {
                owp.SetValue(ProgId, Array.Empty<byte>(), RegistryValueKind.None);
            }

            var verbKeyPath = $@"Software\Classes\SystemFileAssociations\{ext}\shell\QuickExtract";
            using (var vk = Registry.CurrentUser.CreateSubKey(verbKeyPath, writable: true))
            {
                vk.SetValue(null, "Giải nén nhanh…", RegistryValueKind.String);
                vk.SetValue("Icon", $"\"{exePath}\",0", RegistryValueKind.String);
                using var ck = vk.CreateSubKey("command", writable: true);
                ck.SetValue(null, commandValue, RegistryValueKind.String);
            }
        }

        // 5. Override HKCU CompressedFolder so .zip works immediately even before Default Apps click,
        //    only if CompressedFolder is NOT already handled elsewhere cleanly.
        TryCreateStartMenuShortcut(exePath);
        ShellIntegration.NotifyAssociationChanged();
    }

    public static void OpenDefaultAppsSettings()
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = $"ms-settings:defaultapps?registeredAppUser={Uri.EscapeDataString(AppRegistryName)}",
                UseShellExecute = true
            });
        }
        catch
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "ms-settings:defaultapps",
                UseShellExecute = true
            });
        }
    }

    public static void Uninstall()
    {
        RestoreLegacyProgIdOverrides();

        Registry.CurrentUser.DeleteSubKeyTree($@"Software\Classes\{ProgId}", throwOnMissingSubKey: false);
        Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\Applications\QuickExtract.exe", throwOnMissingSubKey: false);
        Registry.CurrentUser.DeleteSubKeyTree(@"Software\QuickExtract", throwOnMissingSubKey: false);

        using (var regApps = Registry.CurrentUser.OpenSubKey(@"Software\RegisteredApplications", writable: true))
        {
            regApps?.DeleteValue(AppRegistryName, throwOnMissingValue: false);
        }

        foreach (var ext in TargetExtensions)
        {
            using (var owp = Registry.CurrentUser.OpenSubKey($@"Software\Classes\{ext}\OpenWithProgids", writable: true))
            {
                owp?.DeleteValue(ProgId, throwOnMissingValue: false);
            }

            Registry.CurrentUser.DeleteSubKeyTree(
                $@"Software\Classes\SystemFileAssociations\{ext}\shell\QuickExtract",
                throwOnMissingSubKey: false);
        }

        TryDeleteStartMenuShortcut();
        try { if (File.Exists(BackupPath)) File.Delete(BackupPath); } catch { }
        ShellIntegration.NotifyAssociationChanged();
    }

    private static void RestoreLegacyProgIdOverrides()
    {
        var backup = LoadBackup();
        foreach (var progId in LegacyOverriddenProgIds)
        {
            string keyPath = progId is "CompressedFolder" or "ArchiveFolder"
                ? $@"Software\Classes\{progId}\shell\Open\Command"
                : $@"Software\Classes\{progId}\shell\open\command";

            string currentCmd = string.Empty;
            using (var existing = Registry.CurrentUser.OpenSubKey(keyPath))
            {
                currentCmd = existing?.GetValue(null) as string ?? string.Empty;
            }

            if (!IsQuickExtractCommand(currentCmd)) continue;

            if (backup is not null && backup.ProgIds.TryGetValue(progId, out var entry) && entry.Existed)
            {
                using var key = Registry.CurrentUser.CreateSubKey(keyPath, writable: true);
                if (entry.DefaultCommand is not null)
                    key.SetValue(null, entry.DefaultCommand, RegistryValueKind.String);
                else
                    key.DeleteValue(string.Empty, throwOnMissingValue: false);

                if (entry.DelegateExecuteExisted && entry.DelegateExecuteValue is not null)
                    key.SetValue("DelegateExecute", entry.DelegateExecuteValue, RegistryValueKind.String);
                else
                    key.DeleteValue("DelegateExecute", throwOnMissingValue: false);
            }
            else
            {
                Registry.CurrentUser.DeleteSubKeyTree($@"Software\Classes\{progId}\shell\Open", throwOnMissingSubKey: false);
                Registry.CurrentUser.DeleteSubKeyTree($@"Software\Classes\{progId}\shell\open", throwOnMissingSubKey: false);
            }
        }

        foreach (var folderProgId in new[] { "CompressedFolder", "ArchiveFolder" })
        {
            try
            {
                using var shellKey = Registry.CurrentUser.OpenSubKey(
                    $@"Software\Classes\{folderProgId}\shell", writable: true);
                if (shellKey?.GetValue(null) is string v && string.Equals(v, "Open", StringComparison.OrdinalIgnoreCase))
                {
                    shellKey.DeleteValue(string.Empty, throwOnMissingValue: false);
                }
            }
            catch { }
        }
    }

    public static bool IsQuickExtractCommand(string command) =>
        !string.IsNullOrWhiteSpace(command)
        && command.Contains("QuickExtract.exe", StringComparison.OrdinalIgnoreCase);

    public static string GetCurrentExePath()
    {
        var procPath = Environment.ProcessPath;
        if (!string.IsNullOrWhiteSpace(procPath) && !procPath.EndsWith("dotnet.exe", StringComparison.OrdinalIgnoreCase))
        {
            return procPath;
        }
        return InstalledExePath;
    }

    private static RegistryBackup? LoadBackup()
    {
        try
        {
            if (File.Exists(BackupPath))
            {
                return JsonSerializer.Deserialize<RegistryBackup>(File.ReadAllText(BackupPath));
            }
        }
        catch { }
        return null;
    }

    private static string StartMenuShortcutPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.Programs),
        "QuickExtract.lnk");

    private static void TryCreateStartMenuShortcut(string exePath)
    {
        try
        {
            var shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType is null) return;
            dynamic shell = Activator.CreateInstance(shellType)!;
            dynamic shortcut = shell.CreateShortcut(StartMenuShortcutPath);
            shortcut.TargetPath = exePath;
            shortcut.WorkingDirectory = Path.GetDirectoryName(exePath) ?? Environment.CurrentDirectory;
            shortcut.IconLocation = $"{exePath},0";
            shortcut.Description = "QuickExtract — Giải nén nhanh khi double-click file RAR/ZIP";
            shortcut.Save();
            Marshal.FinalReleaseComObject(shortcut);
            Marshal.FinalReleaseComObject(shell);
        }
        catch { }
    }

    private static void TryDeleteStartMenuShortcut()
    {
        try
        {
            if (File.Exists(StartMenuShortcutPath)) File.Delete(StartMenuShortcutPath);
        }
        catch { }
    }
}
