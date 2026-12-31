using System.Text.Json;

namespace LiteRec;

/// <summary>User preferences persisted as JSON in %LOCALAPPDATA%\LiteRec\settings.json.</summary>
internal sealed class AppSettings
{
    public int Fps { get; set; } = 60;
    public int QualityPreset { get; set; } = 1;
    public bool RecordSystemAudio { get; set; } = true;
    public bool RecordMicrophone { get; set; } = true;
    public string OutputFolder { get; set; } = "";
    public string MonitorDevice { get; set; } = "";
    public bool RegionMode { get; set; }
    public int RegionX { get; set; }
    public int RegionY { get; set; }
    public int RegionWidth { get; set; }
    public int RegionHeight { get; set; }
    public string RegionMonitor { get; set; } = "";
    public string LastFile { get; set; } = "";
}

internal static class SettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static string DataDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LiteRec");

    public static string SettingsPath => Path.Combine(DataDirectory, "settings.json");

    public static string DebugLogPath => Path.Combine(DataDirectory, "lasterun.log");

    public static string DefaultOutputFolder
    {
        get
        {
            string videos = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
            if (string.IsNullOrWhiteSpace(videos))
            {
                videos = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Videos");
            }
            return Path.Combine(videos, "LiteRec");
        }
    }

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                string json = File.ReadAllText(SettingsPath);
                AppSettings? loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                if (loaded != null)
                {
                    if (string.IsNullOrWhiteSpace(loaded.OutputFolder))
                    {
                        loaded.OutputFolder = DefaultOutputFolder;
                    }
                    return loaded;
                }
            }
        }
        catch
        {
            // A damaged settings file must never prevent the app from starting.
        }
        return new AppSettings { OutputFolder = DefaultOutputFolder };
    }

    public static void Save(AppSettings settings)
    {
        try
        {
            Directory.CreateDirectory(DataDirectory);
            string json = JsonSerializer.Serialize(settings, JsonOptions);
            string tmp = SettingsPath + ".tmp";
            File.WriteAllText(tmp, json);
            File.Move(tmp, SettingsPath, overwrite: true);
        }
        catch
        {
            // Preferences are best-effort only.
        }
    }
}
