using System.IO;
using System.Text.Json;
using System.Windows;
using Microsoft.Win32;
using QuickExtract.Services;
using QuickExtract.Views;

namespace QuickExtract;

public partial class App : Application
{
    public const string AppVersion = "1.0.2";

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += (_, exArgs) =>
        {
            try
            {
                Directory.CreateDirectory(Models.AppSettings.AppDataDir);
                File.WriteAllText(
                    Path.Combine(Models.AppSettings.AppDataDir, "last-error.txt"),
                    $"[{DateTime.Now:O}] {exArgs.Exception}");
            }
            catch { }
        };

        ThemeHelper.ApplyFluentResources(Resources);
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;

        string[] args = e.Args;
        if (args.Length > 0)
        {
            string cmd = args[0].Trim();

            if (string.Equals(cmd, "--install", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    string? overrideExe = args.Length > 1 ? args[1] : null;
                    RegistryManager.Install(overrideExe);
                    WriteSilentResult("OK:INSTALLED");
                    Shutdown(0);
                }
                catch (Exception ex)
                {
                    WriteSilentResult("ERROR:" + ex.Message);
                    Shutdown(1);
                }
                return;
            }

            if (string.Equals(cmd, "--uninstall", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    RegistryManager.Uninstall();
                    WriteSilentResult("OK:UNINSTALLED");
                    Shutdown(0);
                }
                catch (Exception ex)
                {
                    WriteSilentResult("ERROR:" + ex.Message);
                    Shutdown(1);
                }
                return;
            }

            if (string.Equals(cmd, "--status", StringComparison.OrdinalIgnoreCase))
            {
                var status = RegistryManager.GetStatus();
                var json = JsonSerializer.Serialize(status, new JsonSerializerOptions { WriteIndented = true });
                WriteSilentResult(json);
                Shutdown(0);
                return;
            }

            // Treat argument(s) as archive file path(s)
            string candidatePath = cmd.Trim('"');
            if (File.Exists(candidatePath))
            {
                var win = new ExtractWindow(candidatePath);
                MainWindow = win;
                win.Show();
                return;
            }
        }

        // No archive passed -> open Control & Status panel
        var controlWin = new ControlWindow();
        MainWindow = controlWin;
        controlWin.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
        base.OnExit(e);
    }

    private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category is UserPreferenceCategory.General or UserPreferenceCategory.Color)
        {
            Dispatcher.BeginInvoke(() => ThemeHelper.ApplyFluentResources(Resources));
        }
    }

    private static void WriteSilentResult(string text)
    {
        try
        {
            Directory.CreateDirectory(Models.AppSettings.AppDataDir);
            File.WriteAllText(Path.Combine(Models.AppSettings.AppDataDir, "last-cli.txt"), text);
        }
        catch { }
    }
}
