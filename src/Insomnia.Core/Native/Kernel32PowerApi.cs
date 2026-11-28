using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Insomnia.Core.Native;

/// <summary>Real Windows implementation using P/Invoke into kernel32.dll.</summary>
[SupportedOSPlatform("windows")]
public sealed class Kernel32PowerApi : INativePowerApi
{
    public uint SetThreadExecutionState(uint flags) => NativeMethods.SetThreadExecutionState(flags);

    public int GetLastError() => Marshal.GetLastPInvokeError();

    private static class NativeMethods
    {
        [DllImport("kernel32.dll", SetLastError = true, ExactSpelling = true)]
        internal static extern uint SetThreadExecutionState(uint esFlags);
    }
}
