using Insomnia.Core.Models;

namespace Insomnia.Core.Services;

public enum SettingsLoadOutcome
{
    LoadedFromFile,
    CreatedDefaults,
    RecoveredFromCorruption,
}

public interface ISettingsService
{
    AppSettings Current { get; }

    SettingsLoadOutcome LastLoadOutcome { get; }

    string SettingsFilePath { get; }

    event EventHandler<AppSettings>? Changed;

    AppSettings Load();

    void Save(AppSettings settings);

    void Update(Func<AppSettings, AppSettings> change);
}
