using System.Text.Json;
using WannMic.Audio;

namespace WannMic;

public static class SettingsStore
{
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public static string GetProfileDir(bool smokeMode) =>
        smokeMode
            ? Path.Combine(Path.GetTempPath(), "WannMic-Smoke")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WannMic");

    public static AppSettings Load(string profileDir)
    {
        try
        {
            string path = Path.Combine(profileDir, "settings.json");
            if (File.Exists(path))
            {
                string json = File.ReadAllText(path);
                var loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                if (loaded != null)
                {
                    loaded.Dsp ??= DspSettings.CreateBroadcast();
                    loaded.CustomPresets ??= new List<VoicePreset>();
                    return loaded;
                }
            }
        }
        catch
        {
        }

        return new AppSettings();
    }

    public static void Save(string profileDir, AppSettings settings)
    {
        try
        {
            Directory.CreateDirectory(profileDir);
            string path = Path.Combine(profileDir, "settings.json");
            string tmp = path + ".tmp";
            string json = JsonSerializer.Serialize(settings, JsonOptions);
            File.WriteAllText(tmp, json);
            File.Move(tmp, path, overwrite: true);
        }
        catch
        {
        }
    }
}
