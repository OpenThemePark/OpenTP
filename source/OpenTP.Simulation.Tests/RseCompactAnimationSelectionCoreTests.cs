using OpenTP.Simulation.Animation;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class RseCompactAnimationSelectionCoreTests
{
    [Fact]
    public void Selecting_open_section_replaces_the_active_idle_companion()
    {
        Assert.Equal(
            "gatesm3.MD2",
            RseCompactAnimationSelectionCore.GetReplacedCompanion("gatesm3.MD2", "GatesM2.MD2"));
    }

    [Fact]
    public void Reissuing_the_same_loop_does_not_replace_or_restart_its_companion()
    {
        Assert.Null(
            RseCompactAnimationSelectionCore.GetReplacedCompanion("GatesM4.MD2", "gatesm4.md2"));
    }

    [Fact]
    public void First_section_selection_has_no_previous_companion_to_stop()
    {
        Assert.Null(
            RseCompactAnimationSelectionCore.GetReplacedCompanion(null, "gatesM1.md2"));
    }

    [Fact]
    public void Finds_running_previous_companion_when_selection_cache_is_empty()
    {
        string[] currentlyPlaying = ["gatesm3.MD2", "GatesM2.MD2"];

        Assert.Equal(
            new[] { "gatesm3.MD2" },
            RseCompactAnimationSelectionCore.GetReplacedCompanions(currentlyPlaying, "GatesM2.MD2"));
    }
}
