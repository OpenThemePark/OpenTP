using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using SNVec3 = System.Numerics.Vector3;

namespace OpenTP.FileTools;

/// <summary>
/// MD2 preview control using a CPU software rasterizer that renders to a WriteableBitmap.
/// This avoids per-triangle Avalonia geometry allocations and the PushGeometryClip overhead
/// (which caused OOM on textured models), while keeping zero per-frame heap allocations in
/// the hot render path.
/// </summary>
public sealed class MeshViewControl : Control
{
	public readonly record struct SceneModel( ModelFile Model, Matrix4x4 InstanceTransform );

	public event Action<string>? FatalError;

	// Placeholder sign textures — omitted from all 3-D previews.
	// ── Model data (set once per SetModel call) ──────────────────────────────
	private PreviewVertex[]? _vertices;
	private PreviewTriangle[]? _triangles;
	private bool _hasMesh;
	private readonly Dictionary<string, TextureRaster> _rasterTextures =
		new( StringComparer.OrdinalIgnoreCase );

	// ── Camera state ─────────────────────────────────────────────────────────
	private const float DefaultYaw = 0.65f;
	private const float DefaultPitch = 0.58f;
	private const float DefaultDistance = 3.0f;
	private const float DefaultPanY = -48f;

	private float _yaw = DefaultYaw;
	private float _pitch = DefaultPitch;
	private float _dist = DefaultDistance;
	private float _panX;
	private float _panY = DefaultPanY;
	private Point? _dragStart;
	private bool _panning;
	private bool _showWireframe;
	private string? _selectedSceneMeshKey;
	private string? _fatalErrorMessage;

	// ── Reusable render buffers (never shrink — only grow when needed) ────────
	private WriteableBitmap? _renderBitmap;
	private PixelSize _renderBitmapSize;
	private float[]? _zBuffer;
	private ProjectedVertex[]? _projBuffer;

	// ── Shared brushes / pens ────────────────────────────────────────────────
	private static readonly IBrush BackgroundBrush =
		new SolidColorBrush( Avalonia.Media.Color.Parse( "#141414" ) );
	private static readonly Pen OutlinePen =
		new( new SolidColorBrush( Avalonia.Media.Color.Parse( "#072633" ) ), 1.0 );
	private static readonly Pen AccentPen =
		new( new SolidColorBrush( Avalonia.Media.Color.Parse( "#a6f0ff" ) ), 1.5 );

	// Background colour in Bgra8888 layout (A=0xFF, R=0x14, G=0x14, B=0x14).
	private const uint BgColor = 0xFF141414u;
	private const float MinCameraDistance = 0.1f;

	public MeshViewControl()
	{
		ClipToBounds = true;
		Focusable = true;
		HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch;
		VerticalAlignment = Avalonia.Layout.VerticalAlignment.Stretch;
	}

	protected override void OnPropertyChanged( AvaloniaPropertyChangedEventArgs change )
	{
		base.OnPropertyChanged( change );
		if ( change.Property == BoundsProperty && Bounds.Width > 1 && Bounds.Height > 1 )
			InvalidateVisual();
	}

	public bool ShowWireframe
	{
		get => _showWireframe;
		set
		{
			if ( _showWireframe == value ) return;
			_showWireframe = value;
			InvalidateVisual();
		}
	}

	public string? SelectedSceneMeshKey
	{
		get => _selectedSceneMeshKey;
		set
		{
			if ( string.Equals( _selectedSceneMeshKey, value, StringComparison.Ordinal ) )
				return;
			_selectedSceneMeshKey = value;
			InvalidateVisual();
		}
	}

	// ── SetModel ─────────────────────────────────────────────────────────────

	public void SetModel( ModelFile model, IReadOnlyDictionary<string, Bitmap>? textures = null )
		=> SetScene( new[] { new SceneModel( model, Matrix4x4.Identity ) }, textures );

	public void SetScene( IReadOnlyList<SceneModel> models, IReadOnlyDictionary<string, Bitmap>? textures = null )
	{
		_fatalErrorMessage = null;
		_hasMesh = false;
		_rasterTextures.Clear();

		// Decode every texture bitmap once into a raw pixel array for fast per-pixel sampling.
		if ( textures != null )
		{
			foreach ( var (name, bitmap) in textures )
			{
				var raster = TextureRaster.TryCreate( bitmap );
				if ( raster.HasValue )
					_rasterTextures[NormalizeTextureName( name )] = raster.Value;
			}
		}

		// Build world-transformed flat vertex/triangle lists.
		var vertices = new List<PreviewVertex>();
		var triangles = new List<PreviewTriangle>();

		for ( int modelIndex = 0; modelIndex < models.Count; modelIndex++ )
		{
			var sceneModel = models[modelIndex];
			var model = sceneModel.Model;
			var localTransforms = ModelTransformComposer.NormalizeLocalTransforms( model.Meshes );
			var parentIndices = model.Meshes.Select( mesh => mesh.ParentIndex ).ToArray();
			var inheritParentBasis = ModelTransformComposer.ComputeParentBasisInheritance( model.Meshes );
			var worldTransforms = ModelTransformComposer.ComposeMeshTransforms( localTransforms, parentIndices, inheritParentBasis, meshes: model.Meshes );

			for ( int meshIdx = 0; meshIdx < model.Meshes.Count; meshIdx++ )
			{
				var mesh = model.Meshes[meshIdx];
				if ( mesh.Vertices == null || mesh.Vertices.Length == 0 || mesh.Indices == null || mesh.Indices.Length < 3 )
					continue;

				int baseIdx = vertices.Count;
				var tm = worldTransforms[meshIdx] * sceneModel.InstanceTransform;

				for ( int vi = 0; vi < mesh.Vertices.Length; vi++ )
				{
					var v = mesh.Vertices[vi];
					var p = v.Position;
					var wp = SNVec3.Transform( new SNVec3( p.X, p.Y, p.Z ), tm );
					System.Numerics.Vector2 uv = vi < mesh.TexCoords.Length
						? new System.Numerics.Vector2( mesh.TexCoords[vi].X, mesh.TexCoords[vi].Y )
						: System.Numerics.Vector2.Zero;
					string textureName = mesh.Materials.Length > 0 && v.TextureIndex < (uint)mesh.Materials.Length
						? mesh.Materials[v.TextureIndex].Name?.Trim() ?? ""
						: "";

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
					string texName = vertices[a].TextureName;
					if ( string.IsNullOrWhiteSpace( texName ) ) texName = vertices[b].TextureName;
					if ( string.IsNullOrWhiteSpace( texName ) ) texName = vertices[c].TextureName;

					triangles.Add( new PreviewTriangle
					{
						A = a,
						B = b,
						C = c,
						TextureName = texName,
						SceneMeshKey = BuildSceneMeshKey( modelIndex, meshIdx ),
					} );
				}
			}
		}

		if ( vertices.Count == 0 || triangles.Count == 0 )
		{
			ReportFatalError( "Model contains no renderable triangles." );
			InvalidateVisual();
			return;
		}

		// Normalise to a unit cube centred at the origin.
		var min = vertices[0].Position;
		var max = vertices[0].Position;
		foreach ( var v in vertices )
		{
			min = SNVec3.Min( min, v.Position );
			max = SNVec3.Max( max, v.Position );
		}
		var centre = (min + max) * 0.5f;
		float span = Math.Max( max.X - min.X, Math.Max( max.Y - min.Y, max.Z - min.Z ) );
		if ( span < 1e-4f ) span = 1f;

		var normalized = new PreviewVertex[vertices.Count];
		for ( int i = 0; i < vertices.Count; i++ )
		{
			normalized[i] = vertices[i];
			normalized[i].Position = (vertices[i].Position - centre) / span;
		}

		// Compute smoothed per-vertex normals.
		foreach ( var tri in triangles )
		{
			int a = tri.A, b = tri.B, c = tri.C;
			if ( a >= normalized.Length || b >= normalized.Length || c >= normalized.Length ) continue;
			var fn = SNVec3.Cross(
				normalized[b].Position - normalized[a].Position,
				normalized[c].Position - normalized[a].Position );
			normalized[a].Normal += fn;
			normalized[b].Normal += fn;
			normalized[c].Normal += fn;
		}
		for ( int i = 0; i < normalized.Length; i++ )
		{
			normalized[i].Normal = normalized[i].Normal != SNVec3.Zero
				? SNVec3.Normalize( normalized[i].Normal )
				: SNVec3.UnitZ;
		}

		_vertices = normalized;
		_triangles = triangles.ToArray();
		_hasMesh = true;
		_selectedSceneMeshKey = null;
		_panX = 0;
		_panY = DefaultPanY;
		InvalidateVisual();
	}

	// ── Render ───────────────────────────────────────────────────────────────

	public override void Render( DrawingContext context )
	{
		base.Render( context );
		context.FillRectangle( BackgroundBrush, Bounds );

		if ( !_hasMesh || _vertices == null || _triangles == null || Bounds.Width <= 1 || Bounds.Height <= 1 )
			return;

		var pixelSize = new PixelSize(
			Math.Max( 1, (int)Bounds.Width ),
			Math.Max( 1, (int)Bounds.Height ) );

		RenderFrame( pixelSize );
		context.DrawImage( _renderBitmap!, new Rect( Bounds.Size ) );
		if ( _showWireframe )
			DrawWireframe( context, meshKeyFilter: null, OutlinePen );
		if ( !string.IsNullOrWhiteSpace( _selectedSceneMeshKey ) )
			DrawWireframe( context, _selectedSceneMeshKey, AccentPen );
		DrawCrosshair( context );
	}

	/// <summary>Render a static, centred preview; caller owns the returned bitmap.</summary>
	public Bitmap RenderThumbnail( int size = 192 )
	{
		if ( size < 16 || size > 1024 ) throw new ArgumentOutOfRangeException( nameof( size ) );
		if ( !_hasMesh ) throw new InvalidOperationException( "Model contains no renderable triangles." );
		var camera = (_panX, _panY, _dist, _yaw, _pitch);
		try
		{
			_panX = _panY = 0;
			_dist = 2.2f;
			_yaw = DefaultYaw;
			_pitch = DefaultPitch;
			RenderFrame( new PixelSize( size, size ) );
			var result = _renderBitmap!;
			_renderBitmap = null; // transfer ownership, no UI control retained by the cache
			return result;
		}
		finally
		{
			(_panX, _panY, _dist, _yaw, _pitch) = camera;
		}
	}

	private void RenderFrame( PixelSize pixelSize )
	{
		if ( _vertices == null || _triangles == null ) throw new InvalidOperationException( "No model loaded." );
		// Reuse the render bitmap if the viewport size hasn't changed.
		if ( _renderBitmap == null || _renderBitmapSize != pixelSize )
		{
			_renderBitmap?.Dispose();
			_renderBitmap = new WriteableBitmap(
				pixelSize, new Avalonia.Vector( 96, 96 ), PixelFormat.Bgra8888, AlphaFormat.Opaque );
			_renderBitmapSize = pixelSize;
			_zBuffer = null; // force z-buffer realloc below
		}

		int w = pixelSize.Width;
		int h = pixelSize.Height;
		int bufLen = w * h;

		if ( _zBuffer == null || _zBuffer.Length < bufLen )
			_zBuffer = new float[bufLen];

		// ── Project all vertices ──────────────────────────────────────────────
		float aspect = (float)w / h;
		BuildCameraMatrices( aspect, out var modelMat, out var viewMat, out var projMat );
		var viewModel = modelMat * viewMat;
		var mvp = viewModel * projMat;

		int vCount = _vertices.Length;
		if ( _projBuffer == null || _projBuffer.Length < vCount )
			_projBuffer = new ProjectedVertex[vCount];

		for ( int i = 0; i < vCount; i++ )
		{
			var pos = _vertices[i].Position;
			var v4 = new System.Numerics.Vector4( pos, 1f );
			var cam = System.Numerics.Vector4.Transform( v4, viewModel );
			var clip = System.Numerics.Vector4.Transform( v4, mvp );

			if ( Math.Abs( clip.W ) < 1e-5f )
			{
				_projBuffer[i] = default;
				continue;
			}

			float invW = 1f / clip.W;
			float ndcX = clip.X * invW;
			float ndcY = clip.Y * invW;
			float ndcZ = clip.Z * invW;

			_projBuffer[i] = new ProjectedVertex
			{
				ScreenX = (ndcX * 0.5f + 0.5f) * w,
				ScreenY = (-ndcY * 0.5f + 0.5f) * h,
				CamX = cam.X,
				CamY = cam.Y,
				CamZ = cam.Z,
				Depth = ndcZ,
				Valid = ndcZ is > -2.0f and < 2.0f,
			};
		}

		// ── Software rasterise into locked WriteableBitmap ────────────────────
		using ( var locked = _renderBitmap.Lock() )
		{
			unsafe
			{
				var pixels = (uint*)locked.Address;

				// Clear pixel buffer to background colour.
				uint* p = pixels;
				uint* end = pixels + bufLen;
				while ( p < end ) *p++ = BgColor;

				// Clear z-buffer to "infinitely far".
				_zBuffer.AsSpan( 0, bufLen ).Fill( float.MaxValue );

				var lightDir = SNVec3.Normalize( new SNVec3( -0.5f, 1.0f, -0.6f ) );
				const float Ambient = 0.55f;

				fixed ( float* zBuf = _zBuffer )
				fixed ( ProjectedVertex* proj = _projBuffer )
				{
					foreach ( var tri in _triangles )
					{
						int ia = tri.A, ib = tri.B, ic = tri.C;
						if ( (uint)ia >= (uint)vCount || (uint)ib >= (uint)vCount || (uint)ic >= (uint)vCount )
							continue;

						ref readonly var pa = ref proj[ia];
						ref readonly var pb = ref proj[ib];
						ref readonly var pc = ref proj[ic];
						if ( !pa.Valid || !pb.Valid || !pc.Valid ) continue;

						// Back-face cull in camera space.
						float abx = pb.CamX - pa.CamX, aby = pb.CamY - pa.CamY, abz = pb.CamZ - pa.CamZ;
						float acx = pc.CamX - pa.CamX, acy = pc.CamY - pa.CamY, acz = pc.CamZ - pa.CamZ;
						float fnx = aby * acz - abz * acy;
						float fny = abz * acx - abx * acz;
						float fnz = abx * acy - aby * acx;
						float fnLen2 = fnx * fnx + fny * fny + fnz * fnz;
						if ( fnLen2 < 1e-6f ) continue;
						if ( fnz >= 0f ) continue; // facing away

						// Compute lighting shade from face normal.
						float invFnLen = 1f / MathF.Sqrt( fnLen2 );
						fnx *= invFnLen; fny *= invFnLen; fnz *= invFnLen;
						float brightness = MathF.Max( 0f,
							-(fnx * lightDir.X + fny * lightDir.Y + fnz * lightDir.Z) );
						float shade = Ambient + (1f - Ambient) * brightness;
						int shadeQ = Math.Min( 256, (int)(shade * 256f) );

						// Screen-space coordinates.
						float ax = pa.ScreenX, ay = pa.ScreenY;
						float bx = pb.ScreenX, by = pb.ScreenY;
						float cx = pc.ScreenX, cy = pc.ScreenY;

						// Signed area of the screen-space triangle (2×).
						float area2 = (bx - ax) * (cy - ay) - (by - ay) * (cx - ax);
						if ( MathF.Abs( area2 ) < 0.5f ) continue; // sub-pixel degenerate

						// Bounding box, clamped to viewport.
						int minX = Math.Max( 0, (int)MathF.Min( ax, MathF.Min( bx, cx ) ) );
						int maxX = Math.Min( w - 1, (int)MathF.Ceiling( MathF.Max( ax, MathF.Max( bx, cx ) ) ) );
						int minY = Math.Max( 0, (int)MathF.Min( ay, MathF.Min( by, cy ) ) );
						int maxY = Math.Min( h - 1, (int)MathF.Ceiling( MathF.Max( ay, MathF.Max( by, cy ) ) ) );
						if ( minX > maxX || minY > maxY ) continue;

						// Flat-shade colour for untextured faces.
						byte fr = (byte)Math.Clamp( (int)(40f * shade + 12f), 0, 255 );
						byte fg = (byte)Math.Clamp( (int)(125f * shade + 14f), 0, 255 );
						byte fb = (byte)Math.Clamp( (int)(190f * shade + 18f), 0, 255 );
						uint flatColor = 0xFF000000u | ((uint)fr << 16) | ((uint)fg << 8) | fb;

						// Look up texture raster (optional).
						bool hasTexture = false;
						TextureRaster tex = default;
						if ( !string.IsNullOrWhiteSpace( tri.TextureName ) )
						{
							string key = NormalizeTextureName( tri.TextureName );
							if ( _rasterTextures.TryGetValue( key, out var t ) )
							{
								tex = t;
								hasTexture = true;
							}
						}

						// Vertex attributes (copied to locals; _vertices has managed string fields).
						var uvA = _vertices[ia].Uv;
						var uvB = _vertices[ib].Uv;
						var uvC = _vertices[ic].Uv;
						float dA = pa.Depth, dB = pb.Depth, dC = pc.Depth;

						// Incremental barycentric computation.
						// For a pixel P = (pxf, pyf) = (px+0.5, py+0.5), the unnormalised
						// barycentric numerators are:
						//   wA_num = (bx - pxf)(cy - pyf) - (by - pyf)(cx - pxf)
						//   wB_num = (cx - pxf)(ay - pyf) - (cy - pyf)(ax - pxf)
						//   wC_num = (ax - pxf)(by - pyf) - (ay - pyf)(bx - pxf)
						// All are linear in pxf with fixed per-row constants (pyf fixed per row).
						// Per-pixel x-increments (dwX/dpxf):
						float step_wA = by - cy;
						float step_wB = cy - ay;
						float step_wC = ay - by;

						// Same increments apply to depth, UV (linear interpolation).
						float step_d  = step_wA * dA   + step_wB * dB   + step_wC * dC;
						float step_uX = step_wA * uvA.X + step_wB * uvB.X + step_wC * uvC.X;
						float step_uY = step_wA * uvA.Y + step_wB * uvB.Y + step_wC * uvC.Y;

						float invArea2 = 1f / area2;
						// For the inside test: compare each numerator against 0 with the
						// same sign convention as area2 (positive = CCW, negative = CW).
						bool ccw = area2 > 0f;

						for ( int py = minY; py <= maxY; py++ )
						{
							float pyf = py + 0.5f;

							// Row-constant terms of the barycentric numerators.
							// wA_num(pxf) = [bx(cy-pyf) - (by-pyf)cx] + pxf * step_wA
							float row_wA = bx * (cy - pyf) - (by - pyf) * cx;
							float row_wB = cx * (ay - pyf) - (cy - pyf) * ax;
							float row_wC = ax * (by - pyf) - (ay - pyf) * bx;

							float row_d  = row_wA * dA   + row_wB * dB   + row_wC * dC;
							float row_uX = row_wA * uvA.X + row_wB * uvB.X + row_wC * uvC.X;
							float row_uY = row_wA * uvA.Y + row_wB * uvB.Y + row_wC * uvC.Y;

							// Seed incremental values at the left edge of the bounding box.
							float startF = minX + 0.5f;
							float cur_wA = row_wA + startF * step_wA;
							float cur_wB = row_wB + startF * step_wB;
							float cur_wC = row_wC + startF * step_wC;
							float cur_d  = row_d  + startF * step_d;
							float cur_uX = row_uX + startF * step_uX;
							float cur_uY = row_uY + startF * step_uY;

							int rowBase = py * w;

							for ( int px = minX; px <= maxX; px++,
								cur_wA += step_wA,
								cur_wB += step_wB,
								cur_wC += step_wC,
								cur_d  += step_d,
								cur_uX += step_uX,
								cur_uY += step_uY )
							{
								// Inside test: all numerators have same sign as area2.
								if ( ccw
									? cur_wA < 0f || cur_wB < 0f || cur_wC < 0f
									: cur_wA > 0f || cur_wB > 0f || cur_wC > 0f )
									continue;

								uint pixelColor;
								if ( hasTexture )
								{
									float u = cur_uX * invArea2;
									float v = cur_uY * invArea2;
									pixelColor = tex.SampleAndShade( u, v, shadeQ );
									// MD2 foliage and similar cutout surfaces encode holes in
									// the texture alpha. Discard them before touching depth, or
									// the transparent texels become black opaque pixels and hide
									// geometry behind the surface.
									if ( (pixelColor >> 24) < 128u ) continue;
								}
								else
								{
									pixelColor = flatColor;
								}

								float depth = cur_d * invArea2;
								int idx = rowBase + px;
								if ( depth >= zBuf[idx] ) continue;
								zBuf[idx] = depth;
								pixels[idx] = pixelColor;
							}
						}
					}
				}
			}
		}

	}

	// ── Wireframe ─────────────────────────────────────────────────────────────

	private void DrawWireframe( DrawingContext context, string? meshKeyFilter, Pen pen )
	{
		if ( _triangles == null || _projBuffer == null || _vertices == null ) return;

		int vCount = _vertices.Length;
		foreach ( var tri in _triangles )
		{
			if ( !string.IsNullOrWhiteSpace( meshKeyFilter ) &&
				!string.Equals( tri.SceneMeshKey, meshKeyFilter, StringComparison.Ordinal ) )
				continue;

			int ia = tri.A, ib = tri.B, ic = tri.C;
			if ( (uint)ia >= (uint)vCount || (uint)ib >= (uint)vCount || (uint)ic >= (uint)vCount )
				continue;

			ref readonly var pa = ref _projBuffer[ia];
			ref readonly var pb = ref _projBuffer[ib];
			ref readonly var pc = ref _projBuffer[ic];
			if ( !pa.Valid || !pb.Valid || !pc.Valid ) continue;

			var sa = new Point( pa.ScreenX, pa.ScreenY );
			var sb = new Point( pb.ScreenX, pb.ScreenY );
			var sc = new Point( pc.ScreenX, pc.ScreenY );
			context.DrawLine( pen, sa, sb );
			context.DrawLine( pen, sb, sc );
			context.DrawLine( pen, sc, sa );
		}
	}

	public static string BuildSceneMeshKey( int modelIndex, int meshIndex )
		=> $"{modelIndex}:{meshIndex}";

	// ── Helpers ──────────────────────────────────────────────────────────────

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
		var target = right * _panX * 0.004f + up * (-_panY * 0.004f);
		view = Matrix4x4.CreateLookAt( eye + target, target, SNVec3.UnitY );
		proj = Matrix4x4.CreatePerspectiveFieldOfView( 0.7f, aspect, 0.01f, 100f );
		model = Matrix4x4.Identity;
	}

	private void ReportFatalError( string message )
	{
		if ( !string.IsNullOrWhiteSpace( _fatalErrorMessage ) ) return;
		_fatalErrorMessage = message;
		Console.Error.WriteLine( $"[MeshView] {message}" );
		Avalonia.Threading.Dispatcher.UIThread.Post( () => FatalError?.Invoke( message ) );
	}

	private static string NormalizeTextureName( string? name )
	{
		if ( string.IsNullOrWhiteSpace( name ) ) return string.Empty;
		return System.IO.Path.GetFileNameWithoutExtension( name.Trim() );
	}

	// ── Input ─────────────────────────────────────────────────────────────────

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
		// Dolly with a proportional step: consistent sensitivity near and far, fixed FOV.
		_dist = (float)Math.Clamp( _dist * Math.Exp( -e.Delta.Y * 0.1 ), MinCameraDistance, 50.0 );
		InvalidateVisual();
		e.Handled = true;
	}

	// ── Inner types ───────────────────────────────────────────────────────────

	private struct ProjectedVertex
	{
		public float ScreenX;
		public float ScreenY;
		public float CamX;
		public float CamY;
		public float CamZ;
		public float Depth;
		public bool Valid;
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
		public string SceneMeshKey;
	}

	/// <summary>
	/// Decoded pixel data of a single texture, stored in Bgra8888 layout for direct
	/// blitting into the render buffer without format conversion per pixel.
	/// Created once at <see cref="SetModel"/> time; no allocations during rendering.
	/// </summary>
	private readonly struct TextureRaster
	{
		public readonly int Width;
		public readonly int Height;
		private readonly uint[] _pixels; // Bgra8888

		private TextureRaster( int w, int h, uint[] pixels )
		{
			Width = w;
			Height = h;
			_pixels = pixels;
		}

		/// <summary>
		/// Creates a <see cref="TextureRaster"/> from an Avalonia Bitmap.
		/// Returns null if the bitmap cannot be locked (i.e. is not a WriteableBitmap).
		/// </summary>
		public static TextureRaster? TryCreate( Bitmap bitmap )
		{
			if ( bitmap is not WriteableBitmap wb ) return null;

			int w = wb.PixelSize.Width;
			int h = wb.PixelSize.Height;
			if ( w <= 0 || h <= 0 ) return null;

			var pixels = new uint[w * h];
			using var locked = wb.Lock();

			// Source is Rgba8888 (as created by CreateBitmapFromRgba).
			// Convert to Bgra8888: swap R (bits 0-7) and B (bits 16-23); G and A stay.
			unsafe
			{
				var src = (uint*)locked.Address;
				fixed ( uint* dst = pixels )
				{
					uint* s = src;
					uint* d = dst;
					uint* dEnd = dst + w * h;
					while ( d < dEnd )
					{
						uint rgba = *s++;
						// rgba:  R=bits 0-7, G=bits 8-15, B=bits 16-23, A=bits 24-31
						// bgra:  B=bits 0-7, G=bits 8-15, R=bits 16-23, A=bits 24-31
						*d++ = (rgba & 0xFF00FF00u)
							 | ((rgba & 0x000000FFu) << 16)
							 | ((rgba & 0x00FF0000u) >> 16);
					}
				}
			}

			return new TextureRaster( w, h, pixels );
		}

		/// <summary>
		/// Nearest-neighbour sample at UV <paramref name="u"/>, <paramref name="v"/> (both
		/// in [0,1] with wrapping), multiply each RGB channel by <paramref name="shadeQ"/>
		/// (fixed-point 0-256 where 256 = full brightness) and return a Bgra8888 pixel.
		/// </summary>
		[MethodImpl( MethodImplOptions.AggressiveInlining )]
		public uint SampleAndShade( float u, float v, int shadeQ )
		{
			// Wrap to [0, 1).
			u -= MathF.Floor( u );
			v -= MathF.Floor( v );

			int tx = (int)(u * Width);
			int ty = (int)((1f - v) * Height); // flip V (texture origin is top-left)
			tx = Math.Clamp( tx, 0, Width - 1 );
			ty = Math.Clamp( ty, 0, Height - 1 );

			uint bgra = _pixels[ty * Width + tx];

			// Modulate RGB while preserving source alpha for the cutout test.
			int b = (int)(bgra & 0xFFu) * shadeQ >> 8;
			int g = (int)((bgra >> 8) & 0xFFu) * shadeQ >> 8;
			int r = (int)((bgra >> 16) & 0xFFu) * shadeQ >> 8;
			uint a = bgra & 0xFF000000u;
			return a | ((uint)r << 16) | ((uint)g << 8) | (uint)b;
		}
	}
}
