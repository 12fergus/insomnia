namespace Insomnia.Core.Services;

/// <summary>Registers Insomnia to start when the user signs in to Windows.</summary>
public interface IStartupService
{
    /// <summary>Command-line switch passed when launched at sign-in. Never starts a session by itself.</summary>
    const string StartupArgument = "--startup";

    bool IsEnabled();

    void SetEnabled(bool enabled);
}
