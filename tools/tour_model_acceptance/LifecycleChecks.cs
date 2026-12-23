using Godot;
using System;
public static class LifecycleChecks
{
    public static void Run(Node root, Node3D template)
    {
        var r = LifecycleExperiment.Run(root, template);
        Acceptance.Require(r.ModelsCreated == 41, "two constructor/population owners plus recycled owner must allocate 41 real models");
        Acceptance.Require(r.ModelsReleased == 41 && r.AllReleasedOnce, "every actual model must be released exactly once");
        Acceptance.Require(r.TailsReleased == 41 && r.ResourcesReleased == 0 && r.DistinctHandles, "model and tail resource services must remain distinct; untouched +c4 stays zero");
        Acceptance.Require(r.FreeBeforeClear == 3 && r.RegistryLive == 0, "all three image free callbacks must see registered image before registry clear");
        Acceptance.Require(r.InitialState1 == 2 && r.InitialState4 == 38, "only reconstructed allocation may generate the 2/38 states");
        Acceptance.Require(r.SharedRngDraws == 205 && r.RngMatches && r.ContextsIsolated, "owners must share one RNG and keep isolated script contexts");
        Acceptance.Require(r.TemplateRetained && r.SurvivorIntact && r.DoubleDestroyStable, "retained template, surviving owner and repeated destroy must be safe");
        GD.Print(System.Text.Json.JsonSerializer.Serialize(r));
    }
}
public sealed record LifecycleReport(int ModelsCreated=0, int ModelsReleased=0, bool AllReleasedOnce=false,
    int TailsReleased=0, int ResourcesReleased=0, bool DistinctHandles=false, int FreeBeforeClear=0, int RegistryLive=0,
    int InitialState1=0, int InitialState4=0, int SharedRngDraws=0, bool RngMatches=false, bool ContextsIsolated=false,
    bool TemplateRetained=false, bool SurvivorIntact=false, bool DoubleDestroyStable=false);
