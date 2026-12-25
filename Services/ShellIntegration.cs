using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace QuickExtract.Services;

public static class ShellIntegration
{
    private const uint SHCNE_ASSOCCHANGED = 0x08000000;
    private const uint SHCNF_IDLIST = 0x0000;
    private const uint ASFW_ANY = 0xFFFFFFFF;

    private const uint MONITOR_DEFAULTTONEAREST = 0x00000002;
    private const uint FO_DELETE = 0x0003;
    private const ushort FOF_SILENT = 0x0004;
    private const ushort FOF_NOCONFIRMATION = 0x0010;
    private const ushort FOF_ALLOWUNDO = 0x0040;
    private const ushort FOF_NOERRORUI = 0x0400;

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X; public int Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left; public int Top; public int Right; public int Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SHFILEOPSTRUCT
    {
        public IntPtr hwnd;
        public uint wFunc;
        public string pFrom;
        public string? pTo;
        public ushort fFlags;
        public bool fAnyOperationsAborted;
        public IntPtr hNameMappings;
        public string? lpszProgressTitle;
    }

    [DllImport("shell32.dll")]
    private static extern void SHChangeNotify(uint wEventId, uint uFlags, IntPtr dwItem1, IntPtr dwItem2);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHParseDisplayName(string pszName, IntPtr pbc, out IntPtr ppidl, uint sfgaoIn, out uint psfgaoOut);

    [DllImport("shell32.dll")]
    private static extern int SHOpenFolderAndSelectItems(IntPtr pidlFolder, uint cidl, IntPtr[]? apidl, uint dwFlags);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHFileOperation(ref SHFILEOPSTRUCT FileOp);

    [DllImport("user32.dll")]
    private static extern bool AllowSetForegroundWindow(uint dwProcessId);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT lpPoint);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(POINT pt, uint dwFlags);

    [DllImport("user32.dll")]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hwnd);

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);

    public static void NotifyAssociationChanged()
    {
        try
        {
            SHChangeNotify(SHCNE_ASSOCCHANGED, SHCNF_IDLIST, IntPtr.Zero, IntPtr.Zero);
        }
        catch { }
    }

    /// <summary>
    /// Opens a folder cleanly in File Explorer (safe with Vietnamese Unicode, spaces, parentheses, en-dash)
    /// and brings Explorer to the foreground before the app exits.
    /// </summary>
    public static void OpenFolderInExplorer(string folderPath)
    {
        if (string.IsNullOrWhiteSpace(folderPath)) return;

        try
        {
            string normalized = Path.GetFullPath(folderPath).TrimEnd(Path.DirectorySeparatorChar);
            if (!Directory.Exists(normalized))
            {
                var parent = Path.GetDirectoryName(normalized);
                if (!string.IsNullOrEmpty(parent) && Directory.Exists(parent))
                {
                    normalized = parent;
                }
                else
                {
                    return;
                }
            }

            AllowSetForegroundWindow(ASFW_ANY);

            // ShellExecute with UseShellExecute=true passes the directory path directly via Win32 ShellExecuteW
            // (zero cmd/explorer argument quoting bugs with Unicode, spaces, parentheses, or en-dashes).
            Process.Start(new ProcessStartInfo
            {
                FileName = normalized,
                Verb = "open",
                UseShellExecute = true
            });
        }
        catch
        {
            // Fallback using native SHOpenFolderAndSelectItems to reveal the folder in its parent
            try
            {
                string? parent = Path.GetDirectoryName(folderPath);
                if (!string.IsNullOrEmpty(parent)
                    && SHParseDisplayName(parent, IntPtr.Zero, out IntPtr pidlParent, 0, out _) == 0
                    && SHParseDisplayName(folderPath, IntPtr.Zero, out IntPtr pidlItem, 0, out _) == 0)
                {
                    try
                    {
                        SHOpenFolderAndSelectItems(pidlParent, 1, [pidlItem], 0);
                    }
                    finally
                    {
                        Marshal.FreeCoTaskMem(pidlItem);
                        Marshal.FreeCoTaskMem(pidlParent);
                    }
                }
            }
            catch { }
        }
    }

    public static bool MoveToRecycleBin(string filePath)
    {
        try
        {
            if (!File.Exists(filePath)) return false;
            var op = new SHFILEOPSTRUCT
            {
                wFunc = FO_DELETE,
                pFrom = Path.GetFullPath(filePath) + "\0\0",
                fFlags = (ushort)(FOF_ALLOWUNDO | FOF_NOCONFIRMATION | FOF_SILENT | FOF_NOERRORUI)
            };
            return SHFileOperation(ref op) == 0 && !op.fAnyOperationsAborted;
        }
        catch
        {
            return false;
        }
    }

    public static void CenterWindowOnCursorMonitor(Window window)
    {
        try
        {
            if (!GetCursorPos(out var pt)) return;
            var monitor = MonitorFromPoint(pt, MONITOR_DEFAULTTONEAREST);
            var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
            if (!GetMonitorInfo(monitor, ref info)) return;

            double scaleX = 1.0, scaleY = 1.0;
            var hwnd = new WindowInteropHelper(window).Handle;
            if (GetDpiForMonitor(monitor, 0, out uint dx, out uint dy) == 0 && dx > 0 && dy > 0)
            {
                scaleX = dx / 96.0;
                scaleY = dy / 96.0;
            }
            else if (hwnd != IntPtr.Zero)
            {
                uint dpi = GetDpiForWindow(hwnd);
                if (dpi > 0)
                {
                    scaleX = scaleY = dpi / 96.0;
                }
            }

            double workLeft = info.rcWork.Left / scaleX;
            double workTop = info.rcWork.Top / scaleY;
            double workW = (info.rcWork.Right - info.rcWork.Left) / scaleX;
            double workH = (info.rcWork.Bottom - info.rcWork.Top) / scaleY;

            double winW = window.ActualWidth > 0 ? window.ActualWidth : window.Width;
            double winH = window.ActualHeight > 0 ? window.ActualHeight : window.MinHeight;
            if (double.IsNaN(winW) || winW <= 0) winW = 540;
            if (double.IsNaN(winH) || winH <= 0) winH = 310;

            window.Left = workLeft + Math.Max(0, (workW - winW) / 2.0);
            window.Top = workTop + Math.Max(0, (workH - winH) / 2.5);
        }
        catch
        {
            window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }
    }
}
