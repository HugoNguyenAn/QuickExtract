using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using QuickExtract.Models;
using QuickExtract.Services;

namespace QuickExtract.Views;

public partial class ExtractWindow : Window
{
    private readonly ArchiveInfo _archive;
    private readonly AppSettings _settings;
    private readonly CancellationTokenSource _inspectCts = new();
    private CancellationTokenSource? _extractCts;

    private bool _isSettingDestinationProgrammatically;
    private bool _userEditedDestination;
    private bool _isExtracting;
    private bool _isInitializing = true;

    public ExtractWindow(string archivePath)
    {
        InitializeComponent();

        _settings = AppSettings.Load();
        _archive = ArchiveInfo.CreateInitial(archivePath);

        VersionLabel.Text = $"v{App.AppVersion}";
        FormatBadgeText.Text = _archive.FormatBadge;
        FormatBadgeBorder.Background = ThemeHelper.GetFormatBadgeBrush(_archive.FormatBadge);
        ArchiveNameText.Text = _archive.FileName;
        ArchiveNameText.ToolTip = _archive.FilePath;
        ArchiveMetaText.Text = _archive.SummaryText;

        OpenFolderCheck.IsChecked = _settings.OpenFolderAfterExtract;
        if (_settings.CreateSubfolderByDefault)
        {
            ModeSubfolderChip.IsChecked = true;
        }
        else
        {
            ModeHereChip.IsChecked = true;
        }

        if (!ArchiveService.CanOpenExternalViewer())
        {
            OpenExternalButton.Visibility = Visibility.Collapsed;
        }
        else
        {
            OpenExternalText.Text = ArchiveService.ExternalViewerLabel;
        }

        ApplySmartDestination();
        _isInitializing = false;
    }

    private void Window_SourceInitialized(object? sender, EventArgs e)
    {
        bool micaOk = ThemeHelper.TryEnableMica(this);
        if (!micaOk)
        {
            RootBackdrop.SetResourceReference(BackgroundProperty, "WindowFallbackBrush");
        }
        ShellIntegration.CenterWindowOnCursorMonitor(this);
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        ShellIntegration.CenterWindowOnCursorMonitor(this);
        Activate();
        ScrollDestinationToEnd();
        ExtractButton.Focus();
        _ = RunInspectAsync();
    }

    private void Window_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        _inspectCts.Cancel();
        _extractCts?.Cancel();
        _inspectCts.Dispose();
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.O && Keyboard.Modifiers == ModifierKeys.Control && !_isExtracting)
        {
            e.Handled = true;
            BrowseButton_Click(this, new RoutedEventArgs());
        }
        else if (e.Key == Key.W && Keyboard.Modifiers == ModifierKeys.Alt && !_isExtracting)
        {
            e.Handled = true;
            OpenExternalButton_Click(this, new RoutedEventArgs());
        }
        else if (e.Key == Key.H && Keyboard.Modifiers == ModifierKeys.Alt && !_isExtracting)
        {
            e.Handled = true;
            if (ModeSubfolderChip.IsChecked == true) ModeHereChip.IsChecked = true;
            else ModeSubfolderChip.IsChecked = true;
        }
    }

    private async Task RunInspectAsync()
    {
        try
        {
            await Task.Run(() => ArchiveService.InspectAsync(_archive, _inspectCts.Token), _inspectCts.Token);
            if (_inspectCts.IsCancellationRequested) return;

            ArchiveMetaText.Text = _archive.SummaryText;

            if (!string.IsNullOrEmpty(_archive.InspectError))
            {
                ShowNotice("\uE7BA", _archive.InspectError, isError: false);
            }

            if (_archive.IsEncrypted)
            {
                PasswordPanel.Visibility = Visibility.Visible;
                PasswordBox.Focus();
            }

            if (!_userEditedDestination && !_isExtracting)
            {
                ApplySmartDestination();
            }
        }
        catch (OperationCanceledException)
        {
            // Window closed or extraction started before inspect finished.
        }
        catch
        {
            ArchiveMetaText.Text = _archive.FormatFileSize;
        }
    }

    private void ApplySmartDestination()
    {
        bool createSub = ModeSubfolderChip.IsChecked == true;
        string dest = ArchiveService.ComputeSmartDefaultDestination(_archive, _settings, createSub);

        _isSettingDestinationProgrammatically = true;
        DestinationBox.Text = dest;
        DestinationBox.ToolTip = dest;
        DestinationBox.CaretIndex = dest.Length;
        _isSettingDestinationProgrammatically = false;
        ScrollDestinationToEnd();

        UpdateSmartHint(dest, createSub);
    }

    private void ScrollDestinationToEnd()
    {
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, () =>
        {
            try
            {
                DestinationBox.CaretIndex = DestinationBox.Text.Length;
                DestinationBox.ScrollToHorizontalOffset(double.MaxValue);
            }
            catch { }
        });
    }

    private void UpdateSmartHint(string dest, bool createSub)
    {
        if (!createSub)
        {
            SmartHintText.Text = "Các file sẽ được giải nén trực tiếp vào thư mục chứa file nén.";
            SmartHintText.Visibility = Visibility.Visible;
            return;
        }

        var hints = new List<string>();
        if (_settings.SmartFlattenSingleRootFolder && !string.IsNullOrWhiteSpace(_archive.SingleRootFolderName))
        {
            hints.Add($"Tự gọn thư mục gốc \"{_archive.SingleRootFolderName}\" (không bị lồng 2 lớp).");
        }

        string baseFolder = Path.Combine(
            _archive.DirectoryPath,
            !string.IsNullOrWhiteSpace(_archive.SingleRootFolderName) && _settings.SmartFlattenSingleRootFolder
                ? ArchiveInfo.SanitizeFolderName(_archive.SingleRootFolderName)
                : _archive.BaseFolderName);

        if (!string.Equals(dest.TrimEnd('\\'), baseFolder.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)
            && ArchiveService.DirectoryHasContent(baseFolder))
        {
            hints.Add($"Đã có thư mục \"{Path.GetFileName(baseFolder)}\" — tự đổi tên để không ghi đè.");
        }

        if (hints.Count > 0)
        {
            SmartHintText.Text = string.Join("  ", hints);
            SmartHintText.Visibility = Visibility.Visible;
        }
        else
        {
            SmartHintText.Visibility = Visibility.Collapsed;
        }
    }

    private void DestinationBox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        DestinationBox.ToolTip = DestinationBox.Text;
        if (_isSettingDestinationProgrammatically || _isInitializing) return;
        _userEditedDestination = true;
    }

    private void ModeChip_Checked(object sender, RoutedEventArgs e)
    {
        if (_isInitializing || DestinationBox is null) return;
        _userEditedDestination = false;
        _settings.CreateSubfolderByDefault = ModeSubfolderChip.IsChecked == true;
        _settings.Save();
        ApplySmartDestination();
    }

    private void OptionCheck_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        _settings.OpenFolderAfterExtract = OpenFolderCheck.IsChecked == true;
        _settings.Save();
    }

    private void BrowseButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Chọn thư mục giải nén",
            Multiselect = false
        };

        try
        {
            string current = DestinationBox.Text.Trim();
            if (Directory.Exists(current)) dialog.InitialDirectory = current;
            else if (Directory.Exists(_archive.DirectoryPath)) dialog.InitialDirectory = _archive.DirectoryPath;
        }
        catch { }

        if (dialog.ShowDialog(this) == true && !string.IsNullOrWhiteSpace(dialog.FolderName))
        {
            _isSettingDestinationProgrammatically = true;
            DestinationBox.Text = dialog.FolderName;
            DestinationBox.ToolTip = dialog.FolderName;
            DestinationBox.CaretIndex = dialog.FolderName.Length;
            _isSettingDestinationProgrammatically = false;
            ScrollDestinationToEnd();
            _userEditedDestination = true;
            SmartHintText.Visibility = Visibility.Collapsed;
        }
    }

    private void OpenExternalButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            ArchiveService.OpenInExternalViewer(_archive.FilePath);
            Close();
        }
        catch (Exception ex)
        {
            ShowNotice("\uEA39", $"Không mở được trình xem: {ex.Message}", isError: true);
        }
    }

    private async void ExtractButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isExtracting) return;

        string dest = DestinationBox.Text.Trim().Trim('"');
        if (string.IsNullOrWhiteSpace(dest))
        {
            ShowNotice("\uEA39", "Vui lòng nhập hoặc chọn thư mục đích.", isError: true);
            DestinationBox.Focus();
            return;
        }

        string? password = PasswordPanel.Visibility == Visibility.Visible ? PasswordBox.Password : null;
        bool openAfter = OpenFolderCheck.IsChecked == true;
        bool deleteArchive = DeleteArchiveCheck.IsChecked == true;
        bool flatten = _settings.SmartFlattenSingleRootFolder && ModeSubfolderChip.IsChecked == true;

        _inspectCts.Cancel();
        _extractCts = new CancellationTokenSource();
        _isExtracting = true;
        SetExtractingState(true);
        HideNotice();
        ProgressPanel.Visibility = Visibility.Visible;
        ExtractProgressBar.IsIndeterminate = true;
        ProgressStatusText.Text = "Đang chuẩn bị giải nén…";
        ProgressPercentText.Text = string.Empty;

        var progress = new Progress<ExtractProgress>(p =>
        {
            ExtractProgressBar.IsIndeterminate = p.IsIndeterminate;
            if (!p.IsIndeterminate)
            {
                ExtractProgressBar.Value = p.Percent;
                ProgressPercentText.Text = $"{p.Percent}%";
            }
            else
            {
                ProgressPercentText.Text = string.Empty;
            }
            ProgressStatusText.Text = p.StatusText;
        });

        try
        {
            // If inspection hadn't finished yet, quickly wait up to a tiny slice? No, ExtractAsync works cleanly either way.
            var result = await ArchiveService.ExtractAsync(
                _archive, dest, flatten, password, progress, _extractCts.Token);

            if (result.Success)
            {
                if (deleteArchive)
                {
                    await Task.Run(() => ShellIntegration.MoveToRecycleBin(_archive.FilePath));
                }

                if (openAfter)
                {
                    ShellIntegration.OpenFolderInExplorer(result.FinalOutputPath);
                }

                Close();
                return;
            }

            if (result.WasCancelled)
            {
                ShowNotice("\uE7BA", "Đã hủy giải nén.", isError: false);
                return;
            }

            if (result.NeedsPassword)
            {
                PasswordPanel.Visibility = Visibility.Visible;
                ShowNotice("\uE72E", result.ErrorMessage ?? "File này cần mật khẩu để giải nén.", isError: false);
                PasswordBox.SelectAll();
                PasswordBox.Focus();
                return;
            }

            ShowNotice("\uEA39", result.ErrorMessage ?? "Giải nén thất bại.", isError: true);
        }
        catch (Exception ex)
        {
            ShowNotice("\uEA39", $"Lỗi: {ex.Message}", isError: true);
        }
        finally
        {
            _isExtracting = false;
            _extractCts?.Dispose();
            _extractCts = null;
            SetExtractingState(false);
        }
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isExtracting)
        {
            _extractCts?.Cancel();
            ProgressStatusText.Text = "Đang dừng…";
            return;
        }
        Close();
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isExtracting)
        {
            _extractCts?.Cancel();
        }
        Close();
    }

    private void SetExtractingState(bool extracting)
    {
        DestinationBox.IsEnabled = !extracting;
        BrowseButton.IsEnabled = !extracting;
        ModeSubfolderChip.IsEnabled = !extracting;
        ModeHereChip.IsEnabled = !extracting;
        OpenFolderCheck.IsEnabled = !extracting;
        DeleteArchiveCheck.IsEnabled = !extracting;
        PasswordBox.IsEnabled = !extracting;
        OpenExternalButton.IsEnabled = !extracting;
        ExtractButton.IsEnabled = !extracting;
        ExtractButtonText.Text = extracting ? "Đang giải nén…" : "Giải nén (Enter)";
        CancelButton.Content = extracting ? "Dừng" : "Hủy";
        if (!extracting)
        {
            ProgressPanel.Visibility = Visibility.Collapsed;
        }
    }

    private void ShowNotice(string glyph, string message, bool isError)
    {
        NoticeBanner.Visibility = Visibility.Visible;
        NoticeIcon.Text = glyph;
        NoticeText.Text = message;
        NoticeBanner.SetResourceReference(Border.BackgroundProperty, isError ? "ErrorBgBrush" : "WarningBgBrush");
        NoticeIcon.SetResourceReference(System.Windows.Controls.TextBlock.ForegroundProperty, isError ? "ErrorTextBrush" : "WarningTextBrush");
        NoticeText.SetResourceReference(System.Windows.Controls.TextBlock.ForegroundProperty, isError ? "ErrorTextBrush" : "WarningTextBrush");
    }

    private void HideNotice()
    {
        NoticeBanner.Visibility = Visibility.Collapsed;
    }
}
