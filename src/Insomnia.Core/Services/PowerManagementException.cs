namespace Insomnia.Core.Services;

public sealed class PowerManagementException : Exception
{
    public PowerManagementException(string message, int win32Error = 0, Exception? inner = null)
        : base(win32Error == 0 ? message : $"{message} (Win32 error {win32Error})", inner)
    {
        Win32Error = win32Error;
    }

    public int Win32Error { get; }
}
