namespace QuickPalette.Core.Launching;

/// <summary>Fully resolved process launch parameters. Kept separate from Process.Start so it can be tested and logged.</summary>
public sealed record LaunchSpec(
    string FileName,
    string Arguments = "",
    string? WorkingDirectory = null,
    bool UseShellExecute = true,
    bool CreateNoWindow = false);

/// <summary>A user-facing launch problem (invalid template, unsupported script, empty target).</summary>
public sealed class LaunchException : Exception
{
    public LaunchException(string message) : base(message)
    {
    }
}
