using QuickPalette.Core.Catalog;
using QuickPalette.Core.Settings;

namespace QuickPalette.Core.Discovery;

/// <summary>Treats Start Menu / packaged app names that are obviously uninstallers or help pages as noise.</summary>
internal static class DiscoveryNoise
{
    private static readonly string[] Fragments =
    [
        "uninstall",
        "unins0",
        "readme",
        "help",
        "довідк",
        "видал",
        "деінстал",
    ];

    public static bool IsNoiseName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return true;
        }

        foreach (var fragment in Fragments)
        {
            if (name.Contains(fragment, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
