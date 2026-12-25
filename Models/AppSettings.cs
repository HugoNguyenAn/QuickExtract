using System.IO;
using System.Text.Json;

namespace QuickExtract.Models;

public sealed class AppSettings
{
    public bool OpenFolderAfterExtract { get; set; } = true;
    public bool SmartFlattenSingleRootFolder { get; set; } = true;
    public bool CreateSubfolderByDefault { get; set; } = true;
    public bool AutoAvoidExistingFolderCollision { get; set; } = true;

    public static string AppDataDir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "QuickExtract");

    public static string SettingsPath => Path.Combine(AppDataDir, "settings.json");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                var json = File.ReadAllText(SettingsPath);
                var loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                if (loaded is not null)
                {
                    return loaded;
                }
            }
        }
        catch
        {
            // Ignore malformed settings and fall back to defaults.
        }

        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(AppDataDir);
            var tmpPath = SettingsPath + ".tmp";
            var json = JsonSerializer.Serialize(this, JsonOptions);
            File.WriteAllText(tmpPath, json);
            File.Move(tmpPath, SettingsPath, overwrite: true);
        }
        catch
        {
            // Best-effort persistence.
        }
    }
}
