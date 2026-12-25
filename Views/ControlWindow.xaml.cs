using System.Windows;
using Microsoft.Win32;
using QuickExtract.Services;

namespace QuickExtract.Views;

public partial class ControlWindow : Window
{
    private bool _isInstalled;

    public ControlWindow()
    {
        InitializeComponent();
        VersionText.Text = $"v{App.AppVersion}";
        RefreshStatus();
    }

    private void Window_SourceInitialized(object? sender, EventArgs e)
    {
        if (!ThemeHelper.TryEnableMica(this))
        {
            RootBackdrop.SetResourceReference(BackgroundProperty, "WindowFallbackBrush");
        }
        ShellIntegration.CenterWindowOnCursorMonitor(this);
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        ShellIntegration.CenterWindowOnCursorMonitor(this);
    }

    private void Window_Activated(object? sender, EventArgs e)
    {
        RefreshStatus();
    }

    private void RefreshStatus()
    {
        var status = RegistryManager.GetStatus();
        _isInstalled = status.IsRegistered;
        int handledCount = status.Extensions.Count(e => e.IsHandledByQuickExtract);

        if (_isInstalled && status.IsDefaultForRar && status.IsDefaultForZip)
        {
            StatusDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "SuccessBrush");
            StatusTitle.Text = "Đang hoạt động — Vĩnh viễn qua restart";
            StatusDetail.Text = $"Đã là app mặc định cho {handledCount}/{status.Extensions.Count} định dạng (gồm .rar, .zip, .7z). Lưu bằng chuẩn Windows 11 Default Apps nên không bao giờ mất khi restart.";
            ToggleInstallButton.Content = "Gỡ đăng ký";
            ToggleInstallButton.Style = (Style)FindResource("SecondaryButtonStyle");
            DefaultAppsButton.Style = (Style)FindResource("SecondaryButtonStyle");
        }
        else if (_isInstalled)
        {
            StatusDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "WarningTextBrush");
            StatusTitle.Text = "Đã đăng ký — Cần gán mặc định";
            StatusDetail.Text = $"Đang xử lý {handledCount}/{status.Extensions.Count} định dạng. Bấm \"Mặc định Windows…\" để đặt QuickExtract cho .rar / .zip / .7z.";
            ToggleInstallButton.Content = "Gỡ đăng ký";
            ToggleInstallButton.Style = (Style)FindResource("SecondaryButtonStyle");
            DefaultAppsButton.Style = (Style)FindResource("AccentButtonStyle");
        }
        else
        {
            StatusDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "WarningTextBrush");
            StatusTitle.Text = "Chưa đăng ký";
            StatusDetail.Text = "Bấm Đăng ký để QuickExtract xuất hiện trong Cài đặt Mặc định Windows.";
            ToggleInstallButton.Content = "Đăng ký";
            ToggleInstallButton.Style = (Style)FindResource("AccentButtonStyle");
            DefaultAppsButton.Style = (Style)FindResource("SecondaryButtonStyle");
        }

        var engines = new List<string>();
        if (ArchiveService.FindNanaZipC() is not null) engines.Add("NanaZip 7.0");
        if (ArchiveService.FindUnRar() is not null) engines.Add("UnRAR 7.23");
        if (ArchiveService.Find7Zip() is not null) engines.Add("7-Zip");
        EngineStatusText.Text = engines.Count > 0
            ? $"Engine giải nén: {string.Join("  ·  ", engines)}"
            : "Cảnh báo: Chưa tìm thấy engine giải nén.";
    }

    private void DefaultAppsButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_isInstalled)
        {
            RegistryManager.Install();
            RefreshStatus();
        }
        RegistryManager.OpenDefaultAppsSettings();
    }

    private void ToggleInstallButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_isInstalled)
            {
                RegistryManager.Uninstall();
            }
            else
            {
                RegistryManager.Install();
            }
            RefreshStatus();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "QuickExtract", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void PickArchiveButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Chọn file nén để giải nén",
            Filter = "File nén|*.rar;*.zip;*.7z;*.tar;*.gz;*.bz2;*.xz;*.tgz;*.tbz2;*.txz;*.zipx;*.lzh;*.arj|Tất cả file|*.*"
        };

        if (dialog.ShowDialog(this) == true)
        {
            var win = new ExtractWindow(dialog.FileName);
            Application.Current.MainWindow = win;
            win.Show();
            Close();
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
