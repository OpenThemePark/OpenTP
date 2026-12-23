using System;
using System.Collections.Generic;

namespace OpenTP.Simulation.Animation;

/// <summary>Returns the previous compact-animation companions when an RSE channel changes sections.</summary>
public static class RseCompactAnimationSelectionCore
{
    public static string? GetReplacedCompanion(string? activeCompanion, string requestedCompanion)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(requestedCompanion);

        if (string.IsNullOrWhiteSpace(activeCompanion)
            || string.Equals(activeCompanion, requestedCompanion, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return activeCompanion;
    }

    public static IReadOnlyList<string> GetReplacedCompanions(
        IEnumerable<string> activeCompanions,
        string requestedCompanion)
    {
        ArgumentNullException.ThrowIfNull(activeCompanions);
        ArgumentException.ThrowIfNullOrWhiteSpace(requestedCompanion);

        var replaced = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string active in activeCompanions)
        {
            if (string.IsNullOrWhiteSpace(active)
                || string.Equals(active, requestedCompanion, StringComparison.OrdinalIgnoreCase)
                || !seen.Add(active))
            {
                continue;
            }

            replaced.Add(active);
        }

        return replaced;
    }
}
