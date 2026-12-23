using Godot;
using System;
public partial class Acceptance : Node
{
    public static void Require(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    public override void _Ready()
    {
        try { AcceptanceScenario.Run(this); GD.Print("ACCEPTANCE_PASS"); GetTree().Quit(0); }
        catch (Exception e) { GD.PrintErr("ACCEPTANCE_FAIL: " + e); GetTree().Quit(1); }
    }
}
