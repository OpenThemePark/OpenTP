using System;
using System.Collections.Generic;

namespace OpenTP.Simulation.Animation;

/// <summary>A named RSE variable assignment used to request the existing obstacle-open protocol.</summary>
public readonly record struct RseObstacleVariableAssignment(string Name, int Value);

/// <summary>
/// Builds the open-command writes already used by the Godot obstacle controller.
/// Variables absent from a script are not synthesized; the caller may use its
/// legacy first-variable fallback when no named open variables are present.
/// </summary>
public static class RseObstacleOpenCommand
{
    private static readonly RseObstacleVariableAssignment[] OpenWrites =
    [
        new("VAR_OBSTACLEFLAG", 0),
        new("VAR_STATUS", 0),
        new("VAR_COMMAND", 1),
        new("VAR_OBSTACLETRIG", 1),
    ];

    public static IReadOnlyList<RseObstacleVariableAssignment> BuildAssignments(
        IReadOnlyCollection<string> variableNames)
    {
        ArgumentNullException.ThrowIfNull(variableNames);
        var names = new HashSet<string>(variableNames, StringComparer.OrdinalIgnoreCase);
        var assignments = new List<RseObstacleVariableAssignment>(OpenWrites.Length);
        foreach (var write in OpenWrites)
        {
            if (names.Contains(write.Name))
                assignments.Add(write);
        }

        return assignments;
    }
}
