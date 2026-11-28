using Insomnia.Core.Models;

namespace Insomnia.Core.Services;

public interface IPowerManagementService : IDisposable
{
    /// <summary>The mode currently requested from Windows, or null when no request is held.</summary>
    PowerRequestMode? ActiveMode { get; }

    bool IsRequestActive { get; }

    /// <summary>Establishes or replaces the request. Throws <see cref="PowerManagementException"/> on failure.</summary>
    void Apply(PowerRequestMode mode);

    /// <summary>Clears the request. Throws <see cref="PowerManagementException"/> if Windows rejects the call.</summary>
    void Release();
}
