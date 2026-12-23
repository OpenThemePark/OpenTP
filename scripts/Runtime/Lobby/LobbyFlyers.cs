using Godot;
using System.Collections.Generic;

/// <summary>
/// The butterflies and bats of an island (FLYINGMESH). Each flies to a random point of
/// its box, turning gradually, then picks another (native 00799230 and 00799650).
/// </summary>
public sealed partial class LobbyFlyers : Node
{
	// The native time unit is not known; see docs/decompile/lobby-rendering.md.
	internal const float UnitsPerSecond = 10f;
	private const float ArrivalSquared = 500f; // 0x43fa0000

	private sealed class Flyer
	{
		public required Node3D Body;
		public Node? Clip;
		public Vector3 Centre, Box, Position, Goal, Heading;
		public float Speed;
	}

	private readonly LevelLoader _loader;
	private readonly List<Flyer> _flyers = new();

	public LobbyFlyers( LevelLoader loader )
	{
		_loader = loader;
		Name = "LobbyFlyers";
	}

	public int Count => _flyers.Count;

	public void Add( Node3D body, Node? clip, Vector3 centre, Vector3 box, float speed )
	{
		var flyer = new Flyer { Body = body, Clip = clip, Centre = centre, Box = box, Speed = speed };
		flyer.Position = Pick( flyer );
		flyer.Goal = Pick( flyer );
		flyer.Heading = (flyer.Goal - flyer.Position).Normalized();
		body.Position = flyer.Position;
		_flyers.Add( flyer );
	}

	public override void _Process( double delta )
	{
		float step = Mathf.Min( (float)delta * UnitsPerSecond, 1f );
		foreach ( var flyer in _flyers )
		{
			var wanted = (flyer.Goal - flyer.Position).Normalized();
			flyer.Heading = flyer.Heading.Lerp( wanted, step * 0.1f ).Normalized();
			flyer.Position += flyer.Heading * (step * flyer.Speed);
			if ( flyer.Position.DistanceSquaredTo( flyer.Goal ) < ArrivalSquared )
				flyer.Goal = Pick( flyer );
			flyer.Body.Position = flyer.Position;
			if ( Mathf.Abs( flyer.Heading.Y ) < 0.99f )
				flyer.Body.Basis = Basis.LookingAt( flyer.Heading );
			if ( flyer.Clip != null && !_loader.AnimationService.IsAnimationPlaying( flyer.Clip ) )
				((ILevelLoadInstallerHost)_loader).StartRseCompactAnimation( flyer.Clip );
		}
	}

	private static Vector3 Pick( Flyer flyer )
		=> flyer.Centre + new Vector3( (GD.Randf() - 0.5f) * flyer.Box.X,
			(GD.Randf() - 0.5f) * flyer.Box.Y, (GD.Randf() - 0.5f) * flyer.Box.Z );
}
