using System;
using Godot;
using System.Collections.Generic;
using System.Linq;

public partial class LevelLoader
{
	internal static Vector3 GameToGodot( System.Numerics.Vector3 wp )
		=> new Vector3( wp.X, wp.Y, -wp.Z );

	private bool SpawnModel(
		OpenTP.ModelFile model,
		string fileName,
		Dictionary<string, ImageTexture> texCache,
		Node3D parent,
		out SpawnedModelInfo? spawned )
	{
		spawned = null;

		var verticesByTexture = new Dictionary<string, List<Vector3>>( System.StringComparer.OrdinalIgnoreCase );
		var localVerticesByTexture = new Dictionary<string, List<System.Numerics.Vector3>>( System.StringComparer.OrdinalIgnoreCase );
		var meshIndicesByTexture = new Dictionary<string, List<int>>( System.StringComparer.OrdinalIgnoreCase );
		var uvsByTexture = new Dictionary<string, List<Vector2>>( System.StringComparer.OrdinalIgnoreCase );
		var normalsByTexture = new Dictionary<string, List<Vector3>>( System.StringComparer.OrdinalIgnoreCase );
		var triangleIndicesByTexture = new Dictionary<string, List<int>>( System.StringComparer.OrdinalIgnoreCase );
		var bindingNames = new List<string>();
		var bindingLocalIndices = new List<int>();
		var bindingTransforms = new List<System.Numerics.Matrix4x4>();
		var bindingMeshIndices = new List<int>();
		var bindingLocalPositions = new List<System.Numerics.Vector3>();
		var localMeshTransforms = NormalizeModelLocalTransforms( model.Meshes );
		var playbackLocalMeshTransforms = (System.Numerics.Matrix4x4[])localMeshTransforms.Clone();
		var inheritParentBasis = OpenTP.ModelTransformComposer.ComputeParentBasisInheritance( model.Meshes );
		var sourceMeshNames = OpenTP.ModelTransformComposer.GetMeshNames( model.Meshes );
		var meshParentIndices = model.Meshes.Select( mesh => mesh.ParentIndex ).ToArray();
		LogModelTransformComposition( fileName, sourceMeshNames, inheritParentBasis, meshParentIndices );
		var worldTransforms = ComposeModelMeshTransforms( localMeshTransforms, meshParentIndices, inheritParentBasis, meshes: model.Meshes );
		ApplyTerrainBoundaryMeshCorrections( fileName, model, worldTransforms );
		var sourceMeshTransforms = (System.Numerics.Matrix4x4[])worldTransforms.Clone();

		bool advisorDialogue = parent.HasMeta( "advisor_dialogue" );
		var wrappedTextures = new HashSet<string>( System.StringComparer.OrdinalIgnoreCase );
		for ( int meshIndex = 0; meshIndex < model.Meshes.Count; meshIndex++ )
		{
			var mesh = model.Meshes[meshIndex];
			if ( mesh.Vertices.Length == 0 || mesh.Indices == null || mesh.Indices.Length == 0 )
				continue;

			// Costumes share textures with the head and hands. Keep all vertex
			// bindings for the motion tracks, but batch unused pieces separately.
			int part = advisorDialogue ? AdvisorDialogue.PartId( sourceMeshNames[meshIndex] ) : 0;
			var worldTransform = worldTransforms[meshIndex];

			var vertexTextures = new string[mesh.Vertices.Length];
			var vertexLocalIndices = new int[mesh.Vertices.Length];

			for ( int vertexIndex = 0; vertexIndex < mesh.Vertices.Length; vertexIndex++ )
			{
				int textureIndex = (int)mesh.Vertices[vertexIndex].TextureIndex;
				var textureName = mesh.Materials != null && textureIndex < mesh.Materials.Length
					? mesh.Materials[textureIndex].Name?.TrimEnd( '\0' ) ?? string.Empty
					: string.Empty;
				
				if ( string.IsNullOrWhiteSpace( textureName ) )
				{
					bool noFrame = mesh.Materials != null && textureIndex < mesh.Materials.Length
						&& mesh.Materials[textureIndex].FrameOffset == 0;
					textureName = noFrame ? UntexturedSurface : $"Tex{textureIndex}";
				}

				if ( mesh.Materials != null && textureIndex < mesh.Materials.Length
					&& ( mesh.Materials[textureIndex].Flags & 0x30 ) != 0 )
					wrappedTextures.Add( textureName );

				if ( part != 0 ) textureName += $"#{part}";
				EnsureSurfaceBuffers(
					textureName,
					verticesByTexture,
					localVerticesByTexture,
					meshIndicesByTexture,
					uvsByTexture,
					normalsByTexture,
					triangleIndicesByTexture );

				vertexTextures[vertexIndex] = textureName;
				vertexLocalIndices[vertexIndex] = verticesByTexture[textureName].Count;

				var pos = mesh.Vertices[vertexIndex].Position;
				var local = new System.Numerics.Vector3( pos.X, pos.Y, pos.Z );
				verticesByTexture[textureName].Add( TransformModelPoint( local, worldTransform ) );
				localVerticesByTexture[textureName].Add( local );
				meshIndicesByTexture[textureName].Add( meshIndex );

				var uv = mesh.TexCoords != null && vertexIndex < mesh.TexCoords.Length ? mesh.TexCoords[vertexIndex] : default;
				uvsByTexture[textureName].Add( new Vector2( uv.X, 1.0f - uv.Y ) );

				if ( mesh.Normals != null && vertexIndex < mesh.Normals.Length )
				{
					var normal = mesh.Normals[vertexIndex];
					normalsByTexture[textureName].Add( TransformModelNormal(
						new System.Numerics.Vector3( normal.X, normal.Y, normal.Z ),
						worldTransform ) );
				}
				else
				{
					normalsByTexture[textureName].Add( Vector3.Up );
				}

				bindingNames.Add( textureName );
				bindingLocalIndices.Add( vertexLocalIndices[vertexIndex] );
				bindingMeshIndices.Add( meshIndex );
				bindingLocalPositions.Add( local );
				bindingTransforms.Add( worldTransform );
			}

			for ( int index = 0; index < mesh.Indices.Length; index += 3 )
			{
				int ia = (int)mesh.Indices[index];
				int ib = (int)mesh.Indices[index + 1];
				int ic = (int)mesh.Indices[index + 2];
				var textureName = vertexTextures[ia];
				triangleIndicesByTexture[textureName].Add( vertexLocalIndices[ia] );
				triangleIndicesByTexture[textureName].Add( vertexLocalIndices[ib] );
				triangleIndicesByTexture[textureName].Add( vertexLocalIndices[ic] );
			}
		}

		if ( verticesByTexture.Count == 0 )
			return false;

		var combinedMesh = new ArrayMesh();
		var surfaces = new List<SurfaceAnimationBuffer>();
		var surfaceIndexByName = new Dictionary<string, int>( System.StringComparer.OrdinalIgnoreCase );

		foreach ( var textureName in verticesByTexture.Keys )
		{
			var surface = BuildAnimatedSurface(
				textureName,
				fileName,
				texCache,
				verticesByTexture,
				localVerticesByTexture,
				meshIndicesByTexture,
				uvsByTexture,
				normalsByTexture,
				triangleIndicesByTexture,
				wrappedTextures.Contains( textureName ), advisorDialogue ? textureName.Split( '#' )[0] : textureName );

			if ( advisorDialogue && textureName is "White" or "White#21" )
			{
				surface.UpdateNormals = true;
				var color = surface.Material.GetShaderParameter( "Color" );
				surface.Material.Shader = AdvisorGloveShader.Value;
				surface.Material.SetShaderParameter( "Color", color );
			}

			combinedMesh.AddSurfaceFromArrays(
				Mesh.PrimitiveType.Triangles,
				BuildSurfaceArrays( surface.BaseVertices, surface.Uvs, surface.BaseNormals, surface.Indices ) );
			combinedMesh.SurfaceSetName( surfaces.Count, textureName );

			surfaceIndexByName[textureName] = surfaces.Count;
			surfaces.Add( surface );
		}

		var instance = new MeshInstance3D { Mesh = combinedMesh, Name = fileName };
		for ( int surfaceIndex = 0; surfaceIndex < surfaces.Count; surfaceIndex++ )
			instance.SetSurfaceOverrideMaterial( surfaceIndex, surfaces[surfaceIndex].Material );

		instance.SetMeta( "dbg_model", fileName );
		instance.SetMeta( "dbg_textures", string.Join( ", ", verticesByTexture.Keys ) );
		
		// Store surface names in order as pipe-separated string for texture animation binding
		var surfaceNameList = new System.Text.StringBuilder();
		for ( int i = 0; i < surfaces.Count; i++ )
		{
			if ( i > 0 ) surfaceNameList.Append( "|" );
			// Find the texture name for this surface index
			string name = null;
			foreach ( var (texName, idx) in surfaceIndexByName )
				if ( idx == i ) { name = texName; break; }
			surfaceNameList.Append( name ?? "" );
		}
		instance.SetMeta( "SurfaceNames", surfaceNameList.ToString() );
		if ( advisorDialogue )
			instance.SetMeta( "AdvisorHiddenAtRest", Enumerable.Range( 0, sourceMeshNames.Length )
				.Where( i => AdvisorDialogue.HiddenAtRest( sourceMeshNames[i] ) ).ToArray() );
		
		parent.AddChild( instance );

		var bindings = new CompactVertexBinding[bindingNames.Count];
		for ( int i = 0; i < bindings.Length; i++ )
		{
			if ( !surfaceIndexByName.TryGetValue( bindingNames[i], out var surfaceIndex ) )
				surfaceIndex = -1;

			bindings[i] = new CompactVertexBinding(
				surfaceIndex,
				bindingLocalIndices[i],
				bindingMeshIndices[i],
				bindingLocalPositions[i],
				bindingTransforms[i] );
		}

		spawned = new SpawnedModelInfo
		{
			Instance = instance,
			Mesh = combinedMesh,
			Surfaces = surfaces.ToArray(),
			Hierarchy = model.HierarchyNodes,
			HelperRoutes = model.HelperRoutes,
			SequentialBindings = bindings,
			SourceMeshes = model.Meshes.ToArray(),
			SourceMeshNames = sourceMeshNames,
			LocalMeshTransforms = localMeshTransforms,
			PlaybackLocalMeshTransforms = playbackLocalMeshTransforms,
			InheritParentBasis = inheritParentBasis,
			MeshParentIndices = meshParentIndices,
			SourceMeshTransforms = sourceMeshTransforms,
		};
		foreach ( var (slot, names) in model.TextureSequences )
		{
			if ( !surfaceIndexByName.TryGetValue( names[0], out int surface ) ) continue;
			spawned.Textures[slot] = new TextureSequence( surface,
				names.Select( name => texCache.GetValueOrDefault( name ) ).ToArray() );
		}
		return true;
	}

	private static void LogModelTransformComposition(
		string fileName,
		IReadOnlyList<string> meshNames,
		IReadOnlyList<bool> inheritParentBasis,
		IReadOnlyList<int> meshParentIndices )
	{
		var inheritLinks = new List<string>();
		for ( int meshIndex = 0; meshIndex < inheritParentBasis.Count && meshIndex < meshParentIndices.Count; meshIndex++ )
		{
			if ( !inheritParentBasis[meshIndex] )
				continue;

			int parentIndex = meshParentIndices[meshIndex];
			if ( parentIndex < 0 || parentIndex >= meshNames.Count || meshIndex >= meshNames.Count )
				continue;

			inheritLinks.Add( $"{meshNames[parentIndex]}->{meshNames[meshIndex]}" );
		}
	}

	private static void EnsureSurfaceBuffers(
		string textureName,
		Dictionary<string, List<Vector3>> verticesByTexture,
		Dictionary<string, List<System.Numerics.Vector3>> localVerticesByTexture,
		Dictionary<string, List<int>> meshIndicesByTexture,
		Dictionary<string, List<Vector2>> uvsByTexture,
		Dictionary<string, List<Vector3>> normalsByTexture,
		Dictionary<string, List<int>> triangleIndicesByTexture )
	{
		if ( verticesByTexture.ContainsKey( textureName ) )
			return;

		verticesByTexture[textureName] = new();
		localVerticesByTexture[textureName] = new();
		meshIndicesByTexture[textureName] = new();
		uvsByTexture[textureName] = new();
		normalsByTexture[textureName] = new();
		triangleIndicesByTexture[textureName] = new();
	}

	private SurfaceAnimationBuffer BuildAnimatedSurface(
		string textureName,
		string fileName,
		Dictionary<string, ImageTexture> texCache,
		Dictionary<string, List<Vector3>> verticesByTexture,
		Dictionary<string, List<System.Numerics.Vector3>> localVerticesByTexture,
		Dictionary<string, List<int>> meshIndicesByTexture,
		Dictionary<string, List<Vector2>> uvsByTexture,
		Dictionary<string, List<Vector3>> normalsByTexture,
		Dictionary<string, List<int>> triangleIndicesByTexture,
		bool wrap, string materialName )
	{
		var material = CreateSurfaceMaterial( materialName, fileName, texCache, wrap );
		return new SurfaceAnimationBuffer
		{
			BaseVertices = verticesByTexture[textureName].ToArray(),
			BaseLocalVertices = localVerticesByTexture[textureName].ToArray(),
			SourceMeshIndices = meshIndicesByTexture[textureName].ToArray(),
			Uvs = uvsByTexture[textureName].ToArray(),
			Indices = triangleIndicesByTexture[textureName].ToArray(),
			BaseNormals = normalsByTexture[textureName].ToArray(),
			Material = material,
		};
	}

	private bool IsThemeLakeWiggleSurface( string textureName )
	{
		if ( string.IsNullOrWhiteSpace( textureName ) )
			return false;

		if ( LevelName is not ("jungle" or "hallow" or "fantasy" or "space") )
			return false;

		return textureName.StartsWith( "jri_lak", System.StringComparison.OrdinalIgnoreCase );
	}

	private static void ApplyTerrainBoundaryMeshCorrections(
		string fileName,
		OpenTP.ModelFile model,
		System.Numerics.Matrix4x4[] worldTransforms )
	{
		if ( !System.IO.Path.GetFileName( fileName ).Equals( "base.MD2", System.StringComparison.OrdinalIgnoreCase ) )
			return;

		for ( int meshIndex = 0; meshIndex < model.Meshes.Count && meshIndex < worldTransforms.Length; meshIndex++ )
		{
			var mesh = model.Meshes[meshIndex];
			if ( !IsTerrainBoundaryHoardingMesh( mesh ) )
				continue;

			// Terrain-authored park-boundary meshes already carry their intended world placement.
			// Detached micro-root anchoring can pull them off the perimeter.
			worldTransforms[meshIndex] = mesh.TransformMatrix;
		}
	}

	private static bool IsTerrainBoundaryHoardingMesh( OpenTP.ModelFile.Mesh mesh )
	{
		string meshName = ( mesh.Name ?? string.Empty ).TrimEnd( '\0' );
		if ( meshName.StartsWith( "basic hoard", System.StringComparison.OrdinalIgnoreCase ) )
			return true;

		if ( mesh.Materials == null )
			return false;

		foreach ( var material in mesh.Materials )
		{
			string materialName = ( material.Name ?? string.Empty ).TrimEnd( '\0' );
			if ( materialName.StartsWith( "jho_", System.StringComparison.OrdinalIgnoreCase ) )
				return true;
		}

		return false;
	}

	private const string UntexturedSurface = "<untextured>";
	private ImageTexture? _neutralTexture;

	private ShaderMaterial CreateSurfaceMaterial(
		string textureName,
		string fileName,
		Dictionary<string, ImageTexture> texCache,
		bool wrap )
	{
		if ( IsThemeLakeWiggleSurface( textureName ) )
		{
			var wiggleMaterial = new ShaderMaterial { Shader = LakeWiggleShader };
			wiggleMaterial.SetShaderParameter( "HoverBrightness", 1.0f );
			wiggleMaterial.SetShaderParameter( "TileBrightness", 1.0f );
			if ( texCache.TryGetValue( textureName, out var wiggleTexture ) )
				wiggleMaterial.SetShaderParameter( "Color", wiggleTexture );
			else
				wiggleMaterial.SetShaderParameter( "Color", TpiLoader.LoadMissingTexture() ?? MakeSolidColour( 200, 200, 200 ) );
			return wiggleMaterial;
		}

		ImageTexture? terrainTexture;
		if ( textureName == UntexturedSurface )
			terrainTexture = _neutralTexture ??= MakeSolidColour( 255, 255, 255 );
		else if ( !texCache.TryGetValue( textureName, out terrainTexture ) )
		{
			if ( textureName.Length > 0 && ( OS.IsStdOutVerbose() || _reportedMissingTextures.Add( ( fileName, textureName ) ) ) )
				GD.Print( $"[LevelLoader] MISS '{textureName}' in {fileName}" );
			terrainTexture = TpiLoader.LoadMissingTexture() ?? MakeSolidColour( 200, 200, 200 );
		}

		// The tabletop uses the same lake texture as park terrain, painted on a miniature.
		bool scroll = IsScrollingTexture( textureName ) &&
			!string.Equals( CurrentLevel, "wIntro", StringComparison.OrdinalIgnoreCase );
		var material = SurfaceMaterials.Create( terrainTexture, wrap || scroll );
		material.SetShaderParameter( "HoverBrightness", 1.0f );
		material.SetShaderParameter( "TileBrightness", 1.0f );
		if ( scroll )
		{
			material.SetShaderParameter( "Scroll", textureName.Contains( "water3" )
				? new Vector2( 0.4f, 0f )
				: new Vector2( -2f, 0f ) );
		}

		return material;
	}

	internal static ImageTexture MakeSolidColour( byte r, byte g, byte b )
	{
		var img = Image.CreateFromData( 1, 1, false, Image.Format.Rgba8, new byte[] { r, g, b, 255 } );
		return ImageTexture.CreateFromImage( img );
	}
}
