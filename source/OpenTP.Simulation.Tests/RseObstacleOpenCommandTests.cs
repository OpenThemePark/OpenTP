using OpenTP.Simulation.Animation;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class RseObstacleOpenCommandTests
{
    [Fact]
    public void Gate_rse_open_command_resets_status_then_sets_command_one()
    {
        var assignments = RseObstacleOpenCommand.BuildAssignments(
            ["VAR_COMMAND", "VAR_STATUS", "VAR_TEMP"]);

        Assert.Equal(
            new[]
            {
                new RseObstacleVariableAssignment("VAR_STATUS", 0),
                new RseObstacleVariableAssignment("VAR_COMMAND", 1),
            },
            assignments);
    }

    [Theory]
    [InlineData("VAR_OBSTACLEFLAG", 0)]
    [InlineData("VAR_STATUS", 0)]
    [InlineData("VAR_COMMAND", 1)]
    [InlineData("VAR_OBSTACLETRIG", 1)]
    public void Open_command_only_writes_supported_named_variables(string name, int expectedValue)
    {
        var assignments = RseObstacleOpenCommand.BuildAssignments([name]);

        Assert.Contains(new RseObstacleVariableAssignment(name, expectedValue), assignments);
        Assert.All(assignments, assignment => Assert.Equal(name, assignment.Name));
    }

    [Fact]
    public void Unknown_script_variables_do_not_produce_named_open_writes()
    {
        Assert.Empty(RseObstacleOpenCommand.BuildAssignments(["VAR_TEMP", "VAR_OTHER"]));
    }
}
