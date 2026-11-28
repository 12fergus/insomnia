using System.Text.Json;
using System.Text.Json.Serialization;
using Insomnia.Core.Models;

namespace Insomnia.Core.Services;

/// <summary>JSON settings in the user's roaming application data folder, written atomically.</summary>
public sealed class SettingsService : ISettingsService
{
    public const string FileName = "settings.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private readonly object _gate = new();
    private AppSettings _current = new();

    public SettingsService(string directory)
    {
        if (string.IsNullOrWhiteSpace(directory))
        {
            throw new ArgumentException("Settings directory is required.", nameof(directory));
        }

        Directory = directory;
        SettingsFilePath = Path.Combine(directory, FileName);
    }

    public static string DefaultDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Insomnia");

    public string Directory { get; }

    public string SettingsFilePath { get; }

    public SettingsLoadOutcome LastLoadOutcome { get; private set; } = SettingsLoadOutcome.CreatedDefaults;

    public AppSettings Current { get { lock (_gate) { return _current; } } }

    public event EventHandler<AppSettings>? Changed;

    public AppSettings Load()
    {
        lock (_gate)
        {
            if (!File.Exists(SettingsFilePath))
            {
                _current = new AppSettings();
                LastLoadOutcome = SettingsLoadOutcome.CreatedDefaults;
                return _current;
            }

            try
            {
                var json = File.ReadAllText(SettingsFilePath);
                var loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions)
                    ?? throw new JsonException("Settings file contained null.");
                _current = loaded.Normalize();
                LastLoadOutcome = SettingsLoadOutcome.LoadedFromFile;
            }
            catch (Exception ex) when (ex is JsonException or NotSupportedException or ArgumentException)
            {
                BackUpCorruptFile();
                _current = new AppSettings();
                LastLoadOutcome = SettingsLoadOutcome.RecoveredFromCorruption;
                TryWrite(_current);
            }

            return _current;
        }
    }

    public void Save(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var normalized = settings.Normalize();
        lock (_gate)
        {
            Write(normalized);
            _current = normalized;
        }

        Changed?.Invoke(this, normalized);
    }

    public void Update(Func<AppSettings, AppSettings> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        Save(change(Current));
    }

    private void Write(AppSettings settings)
    {
        System.IO.Directory.CreateDirectory(Directory);
        var tempPath = SettingsFilePath + ".tmp";
        File.WriteAllText(tempPath, JsonSerializer.Serialize(settings, JsonOptions));
        File.Move(tempPath, SettingsFilePath, overwrite: true);
    }

    private void TryWrite(AppSettings settings)
    {
        try { Write(settings); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private void BackUpCorruptFile()
    {
        try
        {
            var backup = Path.Combine(Directory, $"settings.corrupt-{DateTime.UtcNow:yyyyMMddHHmmss}.json");
            File.Copy(SettingsFilePath, backup, overwrite: true);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
