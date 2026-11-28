namespace Insomnia.Core.Native;

/// <summary>Thin seam over kernel32 SetThreadExecutionState so the power service can be tested.</summary>
public interface INativePowerApi
{
    /// <summary>Calls SetThreadExecutionState. Returns the previous state, or 0 on failure.</summary>
    uint SetThreadExecutionState(uint flags);

    /// <summary>Last Win32 error recorded by the previous call on the current thread.</summary>
    int GetLastError();
}
