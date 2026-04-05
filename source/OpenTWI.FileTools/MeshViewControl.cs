using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using OpenTPW;
using SNVec3 = System.Numerics.Vector3;

namespace OpenTWI.FileTools;

/// <summary>
/// MD2 preview control rendered through Avalonia's normal drawing pipeline.
/// This avoids relying on OpenGlControlBase, which may never initialize on
/// Linux when Avalonia is using a Vulkan-backed composition path.
/// </summary>
public sealed class MeshViewControl : Control
{
	public event Action<string>? FatalError;

	// Placeholder sign textures — omitted from all 3-D previews.
	private static readonly System.Collections.Generic.HashSet<string> HiddenTextures =
		new( StringComparer.OrdinalIgnoreCase ) { "sign1", "sign2" };

	private PreviewVertex[]? _vertices;
	private PreviewTriangle[]? _triangles;
	private bool _hasMesh;
	private IReadOnlyDictionary<string, Bitmap> _textures = new Dictionary<string, Bitmap>( StringComparer.OrdinalIgnoreCase );

	private float _yaw = 0.4f;
	private float _pitch = -0.25f;
	private float _dist = 3.0f;
	private float _panX;
	private float _panY;
	private Point? _dragStart;
	private bool _panning;
	private bool _showWireframe;
	private string? _fatalErrorMessage;
	private bool _loggedFirstRender;

	private static readonly IBrush BackgroundBrush = new SolidColorBrush( Avalonia.Media.Color.Parse( "#141414" ) );
	private static readonly Pen OutlinePen = new( new SolidColorBrush( Avalonia.Media.Color.Parse( "#072633" ) ), 1.0 );
	private static readonly Pen AccentPen = new( new SolidColorBrush( Avalonia.Media.Color.Parse( "#a6f0ff" ) ), 1.5 );

	public MeshViewControl()
	{
		ClipToBounds = true;
		Focusable = true;
		HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch;
		VerticalAlignment = Avalonia.Layout.VerticalAlignment.Stretch;
		AttachedToVisualTree += (_, __) => Log( $"AttachedToVisualTree bounds={Bounds.Width:F0}x{Bounds.Height:F0}" );
		DetachedFromVisualTree += (_, __) => Log( "DetachedFromVisualTree" );
	}

	protected override void OnPropertyChanged( AvaloniaPropertyChangedEventArgs change )
	{
		base.OnPropertyChanged( change );
		if ( change.Property == BoundsProperty )
		{
			Log( $"Bounds changed to {Bounds.Width:F0}x{Bounds.Height:F0}" );
			if ( Bounds.Width > 1 && Bounds.Height > 1 )
				InvalidateVisual();
		}
	}

	public bool ShowWireframe
	{
		get => _showWireframe;
		set
		{
			if ( _showWireframe == value )
				return;

			_showWireframe = value;
			InvalidateVisual();
		}
	}

	public void SetModel( ModelFile model, IReadOnlyDictionary<string, Bitmap>? textures = null )
	{
		_fatalErrorMessage = null;
		_loggedFirstRender = false;
		_hasMesh = false;
		_textures = textures ?? new Dictionary<string, Bitmap>( StringComparer.OrdinalIgnoreCase );
		Log( $"SetModel start: meshes={model.Meshes.Count}" );

		var vertices = new List<PreviewVertex>();
		var triangles = new List<PreviewTriangle>();

		foreach ( var mesh in model.Meshes )
		{
			if ( mesh.Vertices == null || mesh.Vertices.Length == 0 || mesh.Indices == null || mesh.Indices.Length < 3 )
				continue;

			int baseIdx = vertices.Count;
			var tm = mesh.TransformMatrix;

			for ( int vertexIndex = 0; vertexIndex < mesh.Vertices.Length; vertexIndex++ )
			{
				var v = mesh.Vertices[vertexIndex];
				var p = v.Position;
				var wp = SNVec3.Transform( new SNVec3( p.X, p.Y, p.Z ), tm );
				System.Numerics.Vector2 uv;
				if ( vertexIndex < mesh.TexCoords.Length )
				{
					var meshUv = mesh.TexCoords[vertexIndex];
					uv = new System.Numerics.Vector2( meshUv.X, meshUv.Y );
				}
				else
				{
					uv = System.Numerics.Vector2.Zero;
				}
				string textureName = "";
				if ( mesh.Materials.Length > 0 && v.TextureIndex < mesh.Materials.Length )
					textureName = mesh.Materials[v.TextureIndex].Name?.Trim() ?? "";

				vertices.Add( new PreviewVertex
				{
					Position = new SNVec3( wp.X, wp.Y, -wp.Z ),
					Uv = uv,
					TextureName = textureName,
				} );
			}

			for ( int i = 0; i + 2 < mesh.Indices.Length; i += 3 )
			{
				int a = baseIdx + (int)mesh.Indices[i];
				int b = baseIdx + (int)mesh.Indices[i + 1];
				int c = baseIdx + (int)mesh.Indices[i + 2];
				string textureName = vertices[a].TextureName;
				if ( string.IsNullOrWhiteSpace( textureName ) )
					textureName = vertices[b].TextureName;
				if ( string.IsNullOrWhiteSpace( textureName ) )
					textureName = vertices[c].TextureName;

				if ( HiddenTextures.Contains( textureName ) )
					continue;

				triangles.Add( new PreviewTriangle
				{
					A = a,
					B = b,
					C = c,
					TextureName = textureName,
				} );
			}
		}

		if ( vertices.Count == 0 || triangles.Count == 0 )
		{
			Log( "SetModel found no renderable geometry" );
			ReportFatalError( "Model contains no renderable triangles." );
			InvalidateVisual();
			return;
		}

		var min = vertices[0].Position;
		var max = vertices[0].Position;
		foreach ( var v in vertices )
		{
			min = SNVec3.Min( min, v.Position );
			max = SNVec3.Max( max, v.Position );
		}

		var centre = ( min + max ) * 0.5f;
		float span = Math.Max( max.X - min.X, Math.Max( max.Y - min.Y, max.Z - min.Z ) );
		if ( span < 1e-4f )
			span = 1f;

		var normalized = new PreviewVertex[vertices.Count];
		for ( int i = 0; i < vertices.Count; i++ )
		{
			normalized[i] = vertices[i];
			normalized[i].Position = ( vertices[i].Position - centre ) / span;
		}

		foreach ( var tri in triangles )
		{
			int a = tri.A;
			int b = tri.B;
			int c = tri.C;
			if ( a >= normalized.Length || b >= normalized.Length || c >= normalized.Length )
				continue;
			var fn = SNVec3.Cross( normalized[b].Position - normalized[a].Position, normalized[c].Position - normalized[a].Position );
			normalized[a].Normal += fn;
			normalized[b].Normal += fn;
			normalized[c].Normal += fn;
		}

		for ( int i = 0; i < normalized.Length; i++ )
		{
			if ( normalized[i].Normal != SNVec3.Zero )
				normalized[i].Normal = SNVec3.Normalize( normalized[i].Normal );
			else
				normalized[i].Normal = SNVec3.UnitZ;
		}

		_vertices = normalized;
		_triangles = triangles.ToArray();
		_hasMesh = true;
		_panX = _panY = 0;

		Log( $"SetModel ready: vertices={normalized.Length}, triangles={triangles.Count}, indices={triangles.Count * 3}, textures={_textures.Count}" );
		InvalidateVisual();
	}

	public override void Render( DrawingContext context )
	{
		base.Render( context );

		context.FillRectangle( BackgroundBrush, Bounds );

		if ( !_hasMesh || Bounds.Width <= 1 || Bounds.Height <= 1 )
			return;

		if ( !_loggedFirstRender )
		{
			Log( $"Render first frame: bounds={Bounds.Width:F1}x{Bounds.Height:F1}" );
			_loggedFirstRender = true;
		}

		DrawMesh( context );
		DrawCrosshair( context );
	}

	private void DrawMesh( DrawingContext context )
	{
		if ( _vertices == null || _triangles == null )
			return;

		float width = (float)Math.Max( 1.0, Bounds.Width );
		float height = (float)Math.Max( 1.0, Bounds.Height );
		float aspect = width / height;
		BuildCameraMatrices( aspect, out var model, out var view, out var proj );
		var viewModel = model * view;
		var mvp = viewModel * proj;

		var projected = new ProjectedVertex[_vertices.Length];
		for ( int i = 0; i < _vertices.Length; i++ )
		{
			var position = _vertices[i].Position;
			var camera = System.Numerics.Vector4.Transform( new System.Numerics.Vector4( position, 1f ), viewModel );
			var clip = System.Numerics.Vector4.Transform( new System.Numerics.Vector4( position, 1f ), mvp );

			if ( Math.Abs( clip.W ) < 1e-5f )
			{
				projected[i] = default;
				continue;
			}

			float invW = 1f / clip.W;
			float ndcX = clip.X * invW;
			float ndcY = clip.Y * invW;
			float ndcZ = clip.Z * invW;
			double sx = ( ndcX * 0.5 + 0.5 ) * width;
			double sy = ( -ndcY * 0.5 + 0.5 ) * height;

			projected[i] = new ProjectedVertex
			{
				Screen = new Point( sx, sy ),
				Camera = new SNVec3( camera.X, camera.Y, camera.Z ),
				Depth = ndcZ,
				Valid = ndcZ is > -2.0f and < 2.0f,
			};
		}

		var lightDir = SNVec3.Normalize( new SNVec3( 0.6f, 1.0f, 0.8f ) );
		var drawList = new List<FaceDrawData>( _triangles.Length );
		foreach ( var tri in _triangles )
		{
			int a = tri.A;
			int b = tri.B;
			int c = tri.C;
			if ( a < 0 || b < 0 || c < 0 || a >= projected.Length || b >= projected.Length || c >= projected.Length )
				continue;

			var pa = projected[a];
			var pb = projected[b];
			var pc = projected[c];
			if ( !pa.Valid || !pb.Valid || !pc.Valid )
				continue;

			var ab = pb.Camera - pa.Camera;
			var ac = pc.Camera - pa.Camera;
			var faceNormal = SNVec3.Cross( ab, ac );
			if ( faceNormal.LengthSquared() < 1e-6f )
				continue;
			faceNormal = SNVec3.Normalize( faceNormal );

			// Cull triangles facing away from the camera.
			if ( faceNormal.Z >= 0f )
				continue;

			float brightness = MathF.Max( 0f, SNVec3.Dot( -faceNormal, lightDir ) );
			float ambient = 0.28f;
			float shade = ambient + ( 1f - ambient ) * brightness;
			byte r = (byte)Math.Clamp( (int)Math.Round( 40 * shade + 12 ), 0, 255 );
			byte g = (byte)Math.Clamp( (int)Math.Round( 125 * shade + 14 ), 0, 255 );
			byte bCol = (byte)Math.Clamp( (int)Math.Round( 190 * shade + 18 ), 0, 255 );
			Bitmap? texture = null;
			if ( !string.IsNullOrWhiteSpace( tri.TextureName ) )
				_textures.TryGetValue( tri.TextureName, out texture );

			drawList.Add( new FaceDrawData
			{
				Depth = ( pa.Depth + pb.Depth + pc.Depth ) / 3f,
				A = pa.Screen,
				B = pb.Screen,
				C = pc.Screen,
				Au = _vertices[a].Uv,
				Bu = _vertices[b].Uv,
				Cu = _vertices[c].Uv,
				Texture = texture,
				Shade = shade,
				Fill = new SolidColorBrush( Avalonia.Media.Color.FromRgb( r, g, bCol ) ),
			} );
		}

		foreach ( var face in drawList.OrderByDescending( f => f.Depth ) )
		{
			var geometry = new StreamGeometry();
			using ( var geo = geometry.Open() )
			{
				geo.BeginFigure( face.A, true );
				geo.LineTo( face.B );
				geo.LineTo( face.C );
				geo.EndFigure( true );
			}

			if ( face.Texture != null )
				DrawTexturedTriangle( context, geometry, face );
			else
				context.DrawGeometry( face.Fill, _showWireframe ? OutlinePen : null, geometry );
		}
	}

	private void DrawTexturedTriangle( DrawingContext context, StreamGeometry geometry, FaceDrawData face )
	{
		if ( face.Texture == null )
		{
			context.DrawGeometry( face.Fill, _showWireframe ? OutlinePen : null, geometry );
			return;
		}

		double texWidth = face.Texture.Size.Width;
		double texHeight = face.Texture.Size.Height;
		if ( texWidth <= 1 || texHeight <= 1 )
		{
			context.DrawGeometry( face.Fill, _showWireframe ? OutlinePen : null, geometry );
			return;
		}

		var s1 = ToTexturePoint( face.Au, texWidth, texHeight );
		var s2 = ToTexturePoint( face.Bu, texWidth, texHeight );
		var s3 = ToTexturePoint( face.Cu, texWidth, texHeight );
		if ( !TryBuildAffineMap( s1, s2, s3, face.A, face.B, face.C, out var matrix ) )
		{
			context.DrawGeometry( face.Fill, _showWireframe ? OutlinePen : null, geometry );
			return;
		}

		using ( context.PushGeometryClip( geometry ) )
		using ( context.PushTransform( matrix ) )
		{
			context.DrawImage(
				face.Texture,
				new Rect( 0, 0, texWidth, texHeight ),
				new Rect( 0, 0, texWidth, texHeight ) );
		}

		byte shadeByte = (byte)Math.Clamp( (int)Math.Round( 255 * ( 1f - face.Shade ) ), 0, 180 );
		var shadeBrush = new SolidColorBrush( Avalonia.Media.Color.FromArgb( shadeByte, 0, 12, 24 ) );
		context.DrawGeometry( shadeBrush, _showWireframe ? OutlinePen : null, geometry );
	}

	private void DrawCrosshair( DrawingContext context )
	{
		var center = new Point( Bounds.Width * 0.5, Bounds.Height * 0.5 );
		context.DrawLine( AccentPen, new Point( center.X - 8, center.Y ), new Point( center.X + 8, center.Y ) );
		context.DrawLine( AccentPen, new Point( center.X, center.Y - 8 ), new Point( center.X, center.Y + 8 ) );
	}

	private void BuildCameraMatrices( float aspect, out Matrix4x4 model, out Matrix4x4 view, out Matrix4x4 proj )
	{
		float cosP = MathF.Cos( _pitch );
		float sinP = MathF.Sin( _pitch );
		float cosY = MathF.Cos( _yaw );
		float sinY = MathF.Sin( _yaw );
		var eye = new SNVec3( sinY * cosP, sinP, cosY * cosP ) * _dist;
		var fwd = SNVec3.Normalize( -eye );
		var right = SNVec3.Normalize( SNVec3.Cross( SNVec3.UnitY, fwd ) );
		var up = SNVec3.Cross( fwd, right );
		var target = right * _panX * 0.004f + up * ( -_panY * 0.004f );
		view = Matrix4x4.CreateLookAt( eye + target, target, SNVec3.UnitY );
		proj = Matrix4x4.CreatePerspectiveFieldOfView( 0.7f, aspect, 0.01f, 100f );
		model = Matrix4x4.Identity;
	}

	private void ReportFatalError( string message )
	{
		if ( !string.IsNullOrWhiteSpace( _fatalErrorMessage ) )
			return;

		_fatalErrorMessage = message;
		Console.Error.WriteLine( $"[MeshView] {message}" );
		Avalonia.Threading.Dispatcher.UIThread.Post( () => FatalError?.Invoke( message ) );
	}

	private static void Log( string message )
	{
		Console.WriteLine( $"[MeshView] {message}" );
	}

	private static Point ToTexturePoint( System.Numerics.Vector2 uv, double texWidth, double texHeight )
	{
		double x = uv.X * ( texWidth - 1.0 );
		double y = ( 1.0 - uv.Y ) * ( texHeight - 1.0 );
		return new Point( x, y );
	}

	private static bool TryBuildAffineMap( Point s1, Point s2, Point s3, Point d1, Point d2, Point d3, out Matrix matrix )
	{
		double det = s1.X * ( s2.Y - s3.Y ) + s2.X * ( s3.Y - s1.Y ) + s3.X * ( s1.Y - s2.Y );
		if ( Math.Abs( det ) < 1e-6 )
		{
			matrix = Matrix.Identity;
			return false;
		}

		double m11 = ( d1.X * ( s2.Y - s3.Y ) + d2.X * ( s3.Y - s1.Y ) + d3.X * ( s1.Y - s2.Y ) ) / det;
		double m21 = ( d1.X * ( s3.X - s2.X ) + d2.X * ( s1.X - s3.X ) + d3.X * ( s2.X - s1.X ) ) / det;
		double m31 = ( d1.X * ( s2.X * s3.Y - s3.X * s2.Y ) + d2.X * ( s3.X * s1.Y - s1.X * s3.Y ) + d3.X * ( s1.X * s2.Y - s2.X * s1.Y ) ) / det;

		double m12 = ( d1.Y * ( s2.Y - s3.Y ) + d2.Y * ( s3.Y - s1.Y ) + d3.Y * ( s1.Y - s2.Y ) ) / det;
		double m22 = ( d1.Y * ( s3.X - s2.X ) + d2.Y * ( s1.X - s3.X ) + d3.Y * ( s2.X - s1.X ) ) / det;
		double m32 = ( d1.Y * ( s2.X * s3.Y - s3.X * s2.Y ) + d2.Y * ( s3.X * s1.Y - s1.X * s3.Y ) + d3.Y * ( s1.X * s2.Y - s2.X * s1.Y ) ) / det;

		matrix = new Matrix( m11, m12, m21, m22, m31, m32 );
		return true;
	}

	protected override void OnPointerPressed( PointerPressedEventArgs e )
	{
		_dragStart = e.GetPosition( this );
		var pt = e.GetCurrentPoint( this );
		_panning = pt.Properties.IsRightButtonPressed || pt.Properties.IsMiddleButtonPressed;
		e.Pointer.Capture( this );
		e.Handled = true;
	}

	protected override void OnPointerMoved( PointerEventArgs e )
	{
		if ( _dragStart.HasValue )
		{
			var pos = e.GetPosition( this );
			var delta = pos - _dragStart.Value;
			if ( _panning )
			{
				_panX += (float)delta.X;
				_panY += (float)delta.Y;
			}
			else
			{
				_yaw += (float)delta.X * 0.008f;
				_pitch += (float)delta.Y * 0.008f;
				_pitch = Math.Clamp( _pitch, -MathF.PI * 0.45f, MathF.PI * 0.45f );
			}

			_dragStart = pos;
			InvalidateVisual();
		}

		e.Handled = true;
	}

	protected override void OnPointerReleased( PointerReleasedEventArgs e )
	{
		_dragStart = null;
		_panning = false;
		e.Pointer.Capture( null );
		e.Handled = true;
	}

	protected override void OnPointerWheelChanged( PointerWheelEventArgs e )
	{
		_dist = Math.Max( 0.5f, _dist - (float)e.Delta.Y * 0.25f );
		InvalidateVisual();
		e.Handled = true;
	}

	private struct ProjectedVertex
	{
		public Point Screen;
		public SNVec3 Camera;
		public float Depth;
		public bool Valid;
	}

	private sealed class FaceDrawData
	{
		public float Depth { get; set; }
		public Point A { get; set; }
		public Point B { get; set; }
		public Point C { get; set; }
		public System.Numerics.Vector2 Au { get; set; }
		public System.Numerics.Vector2 Bu { get; set; }
		public System.Numerics.Vector2 Cu { get; set; }
		public Bitmap? Texture { get; set; }
		public float Shade { get; set; }
		public IBrush Fill { get; set; } = Brushes.Cyan;
	}

	private struct PreviewVertex
	{
		public SNVec3 Position;
		public System.Numerics.Vector2 Uv;
		public SNVec3 Normal;
		public string TextureName;
	}

	private struct PreviewTriangle
	{
		public int A;
		public int B;
		public int C;
		public string TextureName;
	}
}
