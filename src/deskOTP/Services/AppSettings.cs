using System.Text.Json;
using System.Text.Json.Serialization;

namespace deskOTP.Services;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ThemeMode { System, Dark, Light }

public sealed class AppSettings
{
    private static readonly string SettingsPath =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "deskOTP", "settings.json");

    private static readonly JsonSerializerOptions SerializerOptions = new() { WriteIndented = true };

    public static AppSettings Instance { get; } = Load();

    public bool CloseAfterCopy { get; set; }
    public bool FetchFavicons { get; set; }
    public ThemeMode Theme { get; set; } = ThemeMode.System;

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
            var json = JsonSerializer.Serialize(this, SerializerOptions);
            File.WriteAllText(SettingsPath, json);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"AppSettings: Save failed: {ex.GetType().Name}: {ex.Message}");
        }
    }

    private static AppSettings Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                var json = File.ReadAllText(SettingsPath);
                return JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"AppSettings: Load failed: {ex.GetType().Name}: {ex.Message}");
        }

        return new AppSettings();
    }
}
