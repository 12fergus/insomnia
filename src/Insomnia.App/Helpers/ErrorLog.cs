using System;
using System.IO;
using Insomnia.Core.Services;

namespace Insomnia.App.Helpers;

/// <summary>Appends diagnostics to %APPDATA%\Insomnia\error.log. Never throws.</summary>
public static class ErrorLog
{
    private const long MaxBytes = 512 * 1024;
    private static readonly object Gate = new();

    public static string FilePath { get; } = Path.Combine(SettingsService.DefaultDirectory, "error.log");

    public static void Write(string context, Exception? exception)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                if (File.Exists(FilePath) && new FileInfo(FilePath).Length > MaxBytes)
                {
                    File.Move(FilePath, FilePath + ".old", overwrite: true);
                }

                File.AppendAllText(FilePath, $"[{DateTimeOffset.Now:O}] {context}: {exception}{Environment.NewLine}");
            }
        }
        catch (Exception)
        {
            // Logging must never take the application down.
        }
    }
}
