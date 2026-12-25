using System.IO;
using QuickPalette.Core;

namespace QuickPalette.App;

/// <summary>Tiny rolling file log at %LOCALAPPDATA%\QuickPalette\logs\app.log. Logging never throws.</summary>
public static class AppLog
{
    private const long MaxBytes = 1_000_000;
    private static readonly object Gate = new();

    public static string FilePath => Path.Combine(AppPaths.LogDirectory, "app.log");

    public static void Info(string message) => Write("INFO", message);

    public static void Error(string message, Exception? exception = null) =>
        Write("ERROR", exception is null ? message : $"{message}: {exception}");

    private static void Write(string level, string message)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(AppPaths.LogDirectory);
                var path = FilePath;
                var info = new FileInfo(path);
                if (info.Exists && info.Length > MaxBytes)
                {
                    var previous = path + ".old";
                    File.Copy(path, previous, overwrite: true);
                    File.WriteAllText(path, string.Empty);
                }

                File.AppendAllText(
                    path,
                    $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss.fff} [{level}] {message}{Environment.NewLine}");
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            // Logging must never take the launcher down.
        }
    }
}
