using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>Panel wall around an attraction's footprint. It rises when shown and sinks when removed.</summary>
public partial class RideHoarding : Node3D
{
	// Game.exe: panels 10 high, every second one 8 (004AA740); progress per second when
	// raised (004AA970) and lowered (004AAC90).
	private const float Height = 10f, RiseSpeed = 0.2f, SinkSpeed = 0.3f;

	// Ground ends, left then right seen from outside, ordered round the centre.
	private readonly List<(Vector3 Left, Vector3 Right)> _panels = new();
	private readonly ImmediateMesh _mesh = new();
	private static readonly Shader WallShader = GD.Load<Shader>( "res://shaders/hoarding.gdshader" );
	private readonly ShaderMaterial _material = new() { Shader = WallShader };
	private float _progress;
	private bool _raised;

	public void Build( IEnumerable<(Vector3 Middle, Vector3 Left, Vector3 Right)> edges, Vector3 centre )
	{
		// Map rows run toward -Z.
		_panels.AddRange( edges.OrderBy( e => Mathf.Atan2( centre.Z - e.Middle.Z, e.Middle.X - centre.X ) )
			.Select( e => (e.Left, e.Right) ) );
		var wall = new MeshInstance3D { Mesh = _mesh };
		wall.SetMeta( "dbg_ignore_interactor", true );
		AddChild( wall );
	}

	/// <param name="standing">The wall is there already, as in a park just loaded.</param>
	public void Raise( Texture2D? picture, bool standing = false )
	{
		_material.SetShaderParameter( "Color", picture );
		_raised = true;
		if ( standing )
		{
			_progress = 1f;
			Redraw();
		}
		SetProcess( !standing );
	}

	public void Lower()
	{
		_raised = false;
		SetProcess( true );
	}

	public int PanelCount() => _panels.Count;

	/// <summary>How far out of the ground a panel is, as a part of the full height.</summary>
	public float PanelRise( int index )
	{
		float part = Mathf.Clamp( _progress * 4f - 3.2f * index / _panels.Count, 0f, 1f );
		return index % 2 == 0 ? part : part * 0.8f;
	}

	public override void _Process( double delta )
	{
		_progress = Mathf.Clamp( _progress + (float)delta * (_raised ? RiseSpeed : -SinkSpeed), 0f, 1f );
		Redraw();
		if ( _progress >= 1f && _raised || _progress <= 0f && !_raised )
			SetProcess( false );
	}

	// The picture slides up out of the ground: a part-raised panel shows its top.
	private void Redraw()
	{
		_mesh.ClearSurfaces();
		if ( _progress <= 0f || _panels.Count == 0 )
			return;

		_mesh.SurfaceBegin( Mesh.PrimitiveType.Triangles, _material );
		for ( int i = 0; i < _panels.Count; i++ )
		{
			float rise = PanelRise( i );
			if ( rise <= 0f )
				continue;
			var (left, right) = _panels[i];
			var up = Vector3.Up * (rise * Height);
			void Corner( Vector3 at, float u, float v )
			{
				_mesh.SurfaceSetUV( new Vector2( u, v ) );
				_mesh.SurfaceAddVertex( at );
			}
			Corner( left + up, 0, 0 );
			Corner( right + up, 1, 0 );
			Corner( left, 0, rise );
			Corner( right + up, 1, 0 );
			Corner( right, 1, rise );
			Corner( left, 0, rise );
		}
		_mesh.SurfaceEnd();
	}
}
