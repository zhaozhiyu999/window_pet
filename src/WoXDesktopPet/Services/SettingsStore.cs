using System.IO;
using System.Text.Json;
using WoXDesktopPet.Models;

namespace WoXDesktopPet.Services;

public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private readonly string _appDirectory;
    private readonly string _settingsPath;

    public SettingsStore()
    {
        _appDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "WoXDesktopPet");
        _settingsPath = Path.Combine(_appDirectory, "settings.json");
    }

    public AppSettings Load()
    {
        try
        {
            if (!File.Exists(_settingsPath))
            {
                return new AppSettings();
            }

            var json = File.ReadAllText(_settingsPath);
            return JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
        }
        catch
        {
            return new AppSettings();
        }
    }

    public void Save(AppSettings settings)
    {
        Directory.CreateDirectory(_appDirectory);
        var json = JsonSerializer.Serialize(settings, JsonOptions);
        File.WriteAllText(_settingsPath, json);
    }

    public string ImportPhoto(string sourcePath)
    {
        Directory.CreateDirectory(_appDirectory);
        var extension = Path.GetExtension(sourcePath);
        var targetPath = Path.Combine(_appDirectory, $"pet-photo{extension}");
        if (string.Equals(Path.GetFullPath(sourcePath), Path.GetFullPath(targetPath), StringComparison.OrdinalIgnoreCase))
        {
            return targetPath;
        }

        File.Copy(sourcePath, targetPath, overwrite: true);
        return targetPath;
    }
}
