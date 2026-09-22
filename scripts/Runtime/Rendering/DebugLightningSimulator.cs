using Godot;
using OpenTP.Simulation.Weather;
using System;
using System.Collections.Generic;

/// <summary>
/// Debug-only Godot presentation adapter for the isolated Theme Park Inc lightning cores.
/// It is deliberately driven from DebugMenu and does not participate in gameplay weather.
/// </summary>
public sealed partial class DebugLightningSimulator : Node3D,
	ILightningRenderQueueEnvironment,
	ILightningRenderQueueConsumerEnvironment,
	ILightningRenderDispatcherEnvironment
{
	private const int BoltLifetimeMilliseconds = 420;
	private readonly LightningRenderQueueState _queue = new();
	private readonly List<LightningRibbonVertex> _vertices = new();
	private readonly LightningBranchGeneratorState _branch = new();
	private readonly LightningPrimitiveAccumulatorState _primitive = new();
	private MeshInstance3D? _meshInstance;
	private StandardMaterial3D? _material;
	private WeatherVector3 _lastStart;
	private WeatherVector3 _lastEnd;
	private int _remainingMilliseconds;

	public bool IsActive => _remainingMilliseconds > 0;

	public override void _Ready()
	{
		Name = "DebugLightningSimulator";
		_branch.BaseThresholdAtA180 = 550.0f;
		_branch.RandomAmplitudeAtA184 = 0.0f;
		_branch.MaximumDepthAtA1a0 = 3;
		_branch.PointScaleAt3310 = 0.035f;
		_branch.DirectionsAt3020[0] = new WeatherVector3( 0.0f, 1.0f, 0.0f );
		_primitive.NormalizationDivisorAtA16c = 0.45f;
		_meshInstance = new MeshInstance3D { Name = "DebugLightningMesh", CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
		_material = new StandardMaterial3D
		{
			ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
			Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
			VertexColorUseAsAlbedo = true,
			CullMode = BaseMaterial3D.CullModeEnum.Disabled,
		};
		_meshInstance.MaterialOverride = _material;
		AddChild( _meshInstance );
	}

	public void TriggerNearCamera( Camera3D camera )
	{
		ArgumentNullException.ThrowIfNull( camera );
		Vector3 forward = -camera.GlobalTransform.Basis.Z.Normalized();
		Vector3 screenUp = camera.GlobalTransform.Basis.Y.Normalized();
		Vector3 center = camera.GlobalPosition + forward * 20.0f;
		Vector3 ground = center - screenUp * 7.0f;
		Vector3 upper = center + screenUp * 7.0f;
		var geometry = new WeatherLightningGeometry( ToWeather( ground ), ToWeather( upper ) );

		_queue.CountAt3308 = 0;
		LightningRenderQueueCore.Enqueue( _queue, geometry, BoltLifetimeMilliseconds, 1, this );
		_queue.FrameDeltaMillisecondsAt9d9c = 0;
		LightningRenderQueueConsumerCore.Tick( _queue, this );
		_remainingMilliseconds = BoltLifetimeMilliseconds;
	}

	public override void _Process( double delta )
	{
		if ( _remainingMilliseconds <= 0 )
			return;

		int elapsed = Math.Max( 1, (int)Math.Round( delta * 1000.0 ) );
		_queue.FrameDeltaMillisecondsAt9d9c = elapsed;
		LightningRenderQueueConsumerCore.Tick( _queue, this );
		_remainingMilliseconds -= elapsed;
		if ( _remainingMilliseconds > 0 )
			return;

		_queue.CountAt3308 = 0;
		_meshInstance!.Mesh = null;
	}

	public uint ReadTimestampCounterLow007070a0() => unchecked((uint)Time.GetTicksUsec());
	public bool PrepareRenderer006ec3a0() => true;
	public uint NextCrtRand00870d38() => unchecked((uint)Random.Shared.Next());

	public bool RenderLightningSegment006ec260( WeatherVector3 end, WeatherVector3 start )
	{
		_lastStart = start;
		_lastEnd = end;
		_vertices.Clear();
		_branch.VisualSeedAtA198 = _queue.VisualSeedAtA198;
		_primitive.VisualColorAtA19c = _queue.VisualColorAtA19c;
		int result = LightningRenderDispatcherCore.Render( _branch, _primitive, start, end, this );
		return result != 0;
	}

	public bool Allocate006c1960( int textureHandleAt330c, int parameter2, int parameter3, int parameter4, int mode ) => true;
	public WeatherVector4 TransformPoint006e0ba0( WeatherVector3 value ) => new( value.X, value.Y, value.Z, 1.0f );

	public int Submit006c24d0( LightningRibbonVertex[] vertices, int parameter2, int stride, int parameter4, byte parameter5 )
	{
		_vertices.AddRange( vertices );
		return 1;
	}

	public void Flush006c2960( int parameter ) { }

	public int Finish006c2110( int parameter )
	{
		var mesh = new ImmediateMesh();
		mesh.SurfaceBegin( Mesh.PrimitiveType.Triangles, _material );
		foreach ( var vertex in _vertices )
		{
			byte brightness = unchecked((byte)vertex.ColorAt0010);
			mesh.SurfaceSetColor( new Color( brightness / 255.0f, brightness / 255.0f, 1.0f, 0.96f ) );
			mesh.SurfaceAddVertex( new Vector3( vertex.PositionAt0000.X, vertex.PositionAt0000.Y, vertex.PositionAt0000.Z ) );
		}
		mesh.SurfaceEnd();
		mesh.SurfaceBegin( Mesh.PrimitiveType.Lines, _material );
		mesh.SurfaceSetColor( new Color( 0.78f, 0.90f, 1.0f, 1.0f ) );
		mesh.SurfaceAddVertex( new Vector3( _lastStart.X, _lastStart.Y, _lastStart.Z ) );
		mesh.SurfaceAddVertex( new Vector3( _lastEnd.X, _lastEnd.Y, _lastEnd.Z ) );
		mesh.SurfaceEnd();
		_meshInstance!.Mesh = mesh;
		return 1;
	}

	private static WeatherVector3 ToWeather( Vector3 value ) => new( value.X, value.Y, value.Z );
}
