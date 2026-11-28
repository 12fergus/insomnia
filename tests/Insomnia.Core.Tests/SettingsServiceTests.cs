using Insomnia.Core.Models;
using Insomnia.Core.Services;

namespace Insomnia.Core.Tests;

public sealed class SettingsServiceTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "insomnia-tests-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public void Load_WithoutFile_ReturnsDefaults()
    {
        var service = new SettingsService(_dir);

        var settings = service.Load();

        Assert.Equal(new AppSettings(), settings);
        Assert.Equal(SettingsLoadOutcome.CreatedDefaults, service.LastLoadOutcome);
    }

    [Fact]
    public void SaveThenLoad_RoundTripsAllValues()
    {
        var expected = new AppSettings
        {
            LaunchWithWindows = true,
            StartMinimized = true,
            RememberLastDuration = false,
            LastDurationKey = DurationPreset.CustomKey,
            LastCustomHours = 7,
            LastCustomMinutes = 45,
            KeepDisplayOnByDefault = true,
            NotificationsEnabled = false,
            Theme = ThemePreference.Dark,
            MinimizeToTrayOnClose = false,
            MinimizeToTrayOnMinimize = false,
        };

        new SettingsService(_dir).Save(expected);
        var reloaded = new SettingsService(_dir);
        var actual = reloaded.Load();

        Assert.Equal(expected, actual);
        Assert.Equal(SettingsLoadOutcome.LoadedFromFile, reloaded.LastLoadOutcome);
    }

    [Fact]
    public void Save_WritesAtomically_WithoutLeavingTempFile()
    {
        var service = new SettingsService(_dir);
        service.Save(new AppSettings { Theme = ThemePreference.Light });

        Assert.True(File.Exists(service.SettingsFilePath));
        Assert.False(File.Exists(service.SettingsFilePath + ".tmp"));
        Assert.Contains("\"theme\": \"Light\"", File.ReadAllText(service.SettingsFilePath));
    }

    [Theory]
    [InlineData("{ this is not json")]
    [InlineData("null")]
    [InlineData("[1,2,3]")]
    [InlineData("{\"theme\": \"Purple\"}")]
    public void Load_CorruptFile_FallsBackToDefaultsAndKeepsBackup(string content)
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(Path.Combine(_dir, SettingsService.FileName), content);
        var service = new SettingsService(_dir);

        var settings = service.Load();

        Assert.Equal(new AppSettings(), settings);
        Assert.Equal(SettingsLoadOutcome.RecoveredFromCorruption, service.LastLoadOutcome);
        Assert.Single(Directory.GetFiles(_dir, "settings.corrupt-*.json"));
        // The damaged file is replaced with a valid one.
        Assert.Equal(SettingsLoadOutcome.LoadedFromFile, LoadFresh().LastLoadOutcome);
    }

    [Fact]
    public void Load_OutOfRangeValues_AreNormalized()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(Path.Combine(_dir, SettingsService.FileName),
            "{\"lastDurationKey\":\"99years\",\"lastCustomHours\":500,\"lastCustomMinutes\":75,\"notificationsEnabled\":false}");

        var settings = new SettingsService(_dir).Load();

        Assert.Equal("1h", settings.LastDurationKey);
        Assert.Equal(1, settings.LastCustomHours);
        Assert.Equal(30, settings.LastCustomMinutes);
        Assert.False(settings.NotificationsEnabled);
    }

    [Fact]
    public void Load_UnknownProperties_AreIgnored()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(Path.Combine(_dir, SettingsService.FileName), "{\"futureOption\":123,\"startMinimized\":true}");

        Assert.True(new SettingsService(_dir).Load().StartMinimized);
    }

    [Fact]
    public void Update_RaisesChangedWithNewValues()
    {
        var service = new SettingsService(_dir);
        service.Load();
        AppSettings? changed = null;
        service.Changed += (_, s) => changed = s;

        service.Update(s => s with { KeepDisplayOnByDefault = true });

        Assert.True(changed?.KeepDisplayOnByDefault);
        Assert.True(service.Current.KeepDisplayOnByDefault);
        Assert.True(LoadFresh().Current.KeepDisplayOnByDefault);
    }

    private SettingsService LoadFresh()
    {
        var service = new SettingsService(_dir);
        service.Load();
        return service;
    }
}
