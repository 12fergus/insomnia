using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32;

namespace Insomnia.App.Helpers;

/// <summary>
/// Windows 11 hides new tray icons under the ^ overflow arrow. Its per-user choice lives in
/// HKCU\Control Panel\NotifyIconSettings\&lt;id&gt; (ExecutablePath, IsPromoted). Setting IsPromoted = 1 for our own
/// entry shows the icon next to the clock, the same as the user toggling it in Settings. The entry only exists
/// after the icon has been shown once. On Windows 10 the key does not exist and this does nothing.
/// </summary>
[SupportedOSPlatform("windows")]
internal static class TrayIconPromoter
{
    private const string RootPath = @"Control Panel\NotifyIconSettings";

    /// <returns>True if an entry for this executable was found (and is now promoted).</returns>
    public static bool TryPromote(string? executablePath)
    {
        if (string.IsNullOrEmpty(executablePath))
        {
            return false;
        }

        try
        {
            using var root = Registry.CurrentUser.OpenSubKey(RootPath);
            if (root is null)
            {
                return false;
            }

            var target = Path.GetFullPath(executablePath);
            var found = false;
            foreach (var name in root.GetSubKeyNames())
            {
                using var entry = root.OpenSubKey(name, writable: true);
                if (entry?.GetValue("ExecutablePath") is not string stored || !PathsMatch(stored, target))
                {
                    continue;
                }

                found = true;
                if (entry.GetValue("IsPromoted") is not int promoted || promoted != 1)
                {
                    entry.SetValue("IsPromoted", 1, RegistryValueKind.DWord);
                }
            }

            return found;
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            ErrorLog.Write("Could not pin the tray icon", ex);
            return false;
        }
    }

    /// <summary>Stored paths may start with a known-folder GUID, e.g. "{F1B32785-…}\Programs\App\App.exe".</summary>
    private static bool PathsMatch(string stored, string target)
    {
        var resolved = stored;
        if (stored.StartsWith('{'))
        {
            var end = stored.IndexOf('}');
            if (end > 0 && Guid.TryParse(stored[..(end + 1)], out var folderId) && TryGetKnownFolder(folderId, out var folder))
            {
                resolved = folder + stored[(end + 1)..];
            }
        }

        try
        {
            return string.Equals(Path.GetFullPath(resolved), target, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }
    }

    private static bool TryGetKnownFolder(Guid folderId, out string path)
    {
        path = string.Empty;
        if (SHGetKnownFolderPath(ref folderId, 0, IntPtr.Zero, out var buffer) != 0 || buffer == IntPtr.Zero)
        {
            return false;
        }

        try
        {
            path = Marshal.PtrToStringUni(buffer) ?? string.Empty;
            return path.Length > 0;
        }
        finally
        {
            Marshal.FreeCoTaskMem(buffer);
        }
    }

    [DllImport("shell32.dll", ExactSpelling = true)]
    private static extern int SHGetKnownFolderPath(ref Guid folderId, uint flags, IntPtr token, out IntPtr path);
}
