using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Collections.Generic;
using OpenTP;

/// <summary>
/// Console tool to inspect Bullfrog MD2 files and WAD scene composition.
/// Prints mesh hierarchy, bounds, authored transforms, composed transforms,
/// and qickload scene placement when a WAD is provided.
///
/// Usage:
///   dotnet run --project tools/InspectMd2Materials.csproj -- path/to/file.MD2
///   dotnet run --project tools/InspectMd2Materials.csproj -- path/to/file.wad
/// </summary>
internal static class Program
{
	private static void Main( string[] args )
	{
		string repoRoot = Path.GetFullPath( Path.Combine( AppContext.BaseDirectory, "..", "..", ".." ) );
		string filePath = args.Length > 0
			? Path.GetFullPath( args[0] )
			: Path.Combine( repoRoot, "extracted", "Data", "levels", "science", "rides", "tvsim", "tvsim.MD2" );

		if ( !File.Exists( filePath ) )
		{
			Console.WriteLine( $"ERROR: File not found: {filePath}" );
			return;
		}

		Console.WriteLine( $"Loading: {filePath}" );
		Console.WriteLine();

		try
		{
			string extension = Path.GetExtension( filePath );
			if ( extension.Equals( ".wad", StringComparison.OrdinalIgnoreCase ) )
				InspectWad( filePath );
			else
				InspectModel( new ModelFile( filePath ), Path.GetFileName( filePath ) );
		}
		catch ( Exception ex )
		{
			Console.WriteLine( $"ERROR: {ex.GetType().Name}: {ex.Message}" );
			if ( ex.InnerException != null )
				Console.WriteLine( $"Inner: {ex.InnerException.Message}" );
			Console.WriteLine();
			Console.WriteLine( ex.StackTrace );
		}
	}

	private static void InspectWad( string wadPath )
	{
		using var wad = new WadArchive( wadPath );
		ProgramState.RootDirectory = wad.Root;
		var files = new List<WadArchiveFile>();
		CollectFiles( wad.Root, files );
		var orderedFiles = files
			.OrderBy( file => GetArchivePath( file ), StringComparer.OrdinalIgnoreCase )
			.ToArray();

		Console.WriteLine( $"WAD file count: {orderedFiles.Length}" );
		foreach ( var file in orderedFiles )
			Console.WriteLine( $"  {GetArchivePath( file )}" );
		Console.WriteLine();

		var qickloadFile = orderedFiles
			.FirstOrDefault( file => string.Equals( file.Name, "qickload.txt", StringComparison.OrdinalIgnoreCase ) );
		if ( qickloadFile == null )
		{
			Console.WriteLine( "No qickload.txt found in archive." );
			return;
		}

		var qickloadText = System.Text.Encoding.ASCII.GetString( qickloadFile.GetData() );
		var entries = qickloadText
			.Split( new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries )
			.Where( entry => entry.EndsWith( ".md2", StringComparison.OrdinalIgnoreCase ) )
			.ToArray();

		Console.WriteLine( "qickload.txt:" );
		foreach ( var entry in entries )
			Console.WriteLine( $"  {entry}" );
		Console.WriteLine();

		var scenePlacements = new List<ModelTransformComposer.ScenePlacement>();
		foreach ( var entry in entries )
		{
			var archiveFile = FindArchiveFile( wad.Root, entry );
			if ( archiveFile == null )
			{
				Console.WriteLine( $"MISSING qickload entry: {entry}" );
				continue;
			}

			using var stream = new MemoryStream( archiveFile.GetData() );
			var model = new ModelFile( stream );
			Console.WriteLine( $"=== MODEL: {entry} ===" );
			InspectModel( model, entry );

			if ( model.Meshes.Count == 0 )
				continue;

			var meshNames = ModelTransformComposer.GetMeshNames( model.Meshes );
			var localTransforms = ModelTransformComposer.NormalizeLocalTransforms( model.Meshes );
			var parentIndices = model.Meshes.Select( mesh => mesh.ParentIndex ).ToArray();
			var inheritParentBasis = ModelTransformComposer.ComputeParentBasisInheritance( model.Meshes );
			var meshTransforms = ModelTransformComposer.ComposeMeshTransforms(
				localTransforms,
				parentIndices,
				inheritParentBasis,
				meshes: model.Meshes );
			scenePlacements.Add( new ModelTransformComposer.ScenePlacement(
				Path.GetFileNameWithoutExtension( entry ),
				meshNames,
				meshTransforms ) );
		}

		if ( scenePlacements.Count <= 1 )
			return;

		Console.WriteLine( "Scene placements:" );
		foreach ( var placement in scenePlacements )
		{
			var meshFile = FindArchiveFile( wad.Root, $"{placement.Stem}.MD2" )
				?? FindArchiveFile( wad.Root, $"{placement.Stem}.md2" );
			if ( meshFile == null )
			{
				Console.WriteLine( $"  {placement.Stem}: base model not found for placement resolution" );
				continue;
			}

			using var stream = new MemoryStream( meshFile.GetData() );
			var model = new ModelFile( stream );
			var parentIndices = model.Meshes.Select( mesh => mesh.ParentIndex ).ToArray();
			if ( ModelTransformComposer.TryResolveSupplementalPlacement(
				scenePlacements,
				placement.Stem,
				placement.MeshNames,
				placement.MeshTransforms,
				parentIndices,
				out var transform,
				out var anchorModelName,
				out var anchorMeshName,
				out var attachmentMeshName ) )
			{
				Console.WriteLine(
					$"  {placement.Stem}: anchored to {anchorModelName}/{anchorMeshName} via {attachmentMeshName} => {FormatMatrix( transform )}" );
			}
			else
			{
				Console.WriteLine( $"  {placement.Stem}: no supplemental scene anchor" );
			}
		}
	}

	private static void InspectModel( ModelFile model, string label )
	{
		var parentIndices = model.Meshes.Select( mesh => mesh.ParentIndex ).ToArray();
		var meshNames = ModelTransformComposer.GetMeshNames( model.Meshes );
		var normalizedLocalTransforms = ModelTransformComposer.NormalizeLocalTransforms( model.Meshes );
		var inheritParentBasis = ModelTransformComposer.ComputeParentBasisInheritance( model.Meshes );
		var worldTransforms = ModelTransformComposer.ComposeMeshTransforms(
			normalizedLocalTransforms,
			parentIndices,
			inheritParentBasis,
			meshes: model.Meshes );

		Console.WriteLine( $"Model: {label}" );
		Console.WriteLine( $"Total meshes: {model.Meshes.Count}" );
		Console.WriteLine();

		for ( int meshIndex = 0; meshIndex < model.Meshes.Count; meshIndex++ )
		{
			var mesh = model.Meshes[meshIndex];
			var localBounds = GetBounds( mesh );
			var worldBounds = GetBounds( mesh, worldTransforms[meshIndex] );
			string parentName = mesh.ParentIndex >= 0 && mesh.ParentIndex < meshNames.Length
				? meshNames[mesh.ParentIndex]
				: "<root>";

			Console.WriteLine( $"=== MESH {meshIndex}: {meshNames[meshIndex]} ===" );
			Console.WriteLine( $"  ParentIndex: {mesh.ParentIndex} ({parentName})" );
			Console.WriteLine( $"  CollapsedHelperParent: {mesh.HasCollapsedHelperParent}" );
			Console.WriteLine( $"  InheritParentBasis: {inheritParentBasis[meshIndex]}" );
			Console.WriteLine( $"  VertexCount: {mesh.Vertices.Length}" );
			Console.WriteLine( $"  MaterialCount: {mesh.Materials.Length}" );
			Console.WriteLine( $"  LocalBounds: {FormatBounds( localBounds )}" );
			Console.WriteLine( $"  AuthoredTransform: {FormatMatrix( mesh.TransformMatrix )}" );
			Console.WriteLine( $"  NormalizedLocal: {FormatMatrix( normalizedLocalTransforms[meshIndex] )}" );
			Console.WriteLine( $"  WorldTransform: {FormatMatrix( worldTransforms[meshIndex] )}" );
			Console.WriteLine( $"  WorldBounds: {FormatBounds( worldBounds )}" );
			Console.WriteLine();
		}
	}

	private static void CollectFiles( ArchiveDirectory directory, List<WadArchiveFile> destination )
	{
		foreach ( var child in directory.Children )
		{
			switch ( child )
			{
				case WadArchiveFile file:
					destination.Add( file );
					break;
				case ArchiveDirectory subdirectory:
					CollectFiles( subdirectory, destination );
					break;
			}
		}
	}

	private static WadArchiveFile? FindArchiveFile( ArchiveDirectory directory, string relativePath )
	{
		var normalized = relativePath.Replace( '\\', '/' ).TrimStart( '/' );
		var segments = normalized.Split( '/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries );
		if ( segments.Length == 0 )
			return null;

		ArchiveDirectory current = directory;
		for ( int i = 0; i < segments.Length - 1; i++ )
		{
			var next = current.Children
				.OfType<ArchiveDirectory>()
				.FirstOrDefault( dir => string.Equals( dir.Name, segments[i], StringComparison.OrdinalIgnoreCase ) );
			if ( next == null )
				return null;
			current = next;
		}

		string fileName = segments[^1];
		return current.Children
			.OfType<WadArchiveFile>()
			.FirstOrDefault( file => string.Equals( file.Name, fileName, StringComparison.OrdinalIgnoreCase ) );
	}

	private static string GetArchivePath( ArchiveItem item )
	{
		var names = new Stack<string>();
		object? current = item;
		while ( current is ArchiveItem archiveItem )
		{
			if ( archiveItem.Name is { Length: > 0 } name && name != "/" )
				names.Push( name );

			current = GetParentArchiveItem( archiveItem );
		}

		return string.Join( '/', names );
	}

	private static ArchiveItem? GetParentArchiveItem( ArchiveItem item )
	{
		return FindParent( ProgramState.RootDirectory, item );
	}

	private static ArchiveItem? FindParent( ArchiveDirectory directory, ArchiveItem target )
	{
		foreach ( var child in directory.Children )
		{
			if ( ReferenceEquals( child, target ) )
				return directory;
			if ( child is ArchiveDirectory subdirectory )
			{
				var result = FindParent( subdirectory, target );
				if ( result != null )
					return result;
			}
		}

		return null;
	}

	private static class ProgramState
	{
		public static ArchiveDirectory RootDirectory { get; set; } = new( "/" );
	}

	private static (float MinX, float MaxX, float MinY, float MaxY, float MinZ, float MaxZ) GetBounds( ModelFile.Mesh mesh )
		=> GetBounds( mesh, Matrix4x4.Identity );

	private static (float MinX, float MaxX, float MinY, float MaxY, float MinZ, float MaxZ) GetBounds( ModelFile.Mesh mesh, Matrix4x4 transform )
	{
		float minX = float.MaxValue;
		float maxX = float.MinValue;
		float minY = float.MaxValue;
		float maxY = float.MinValue;
		float minZ = float.MaxValue;
		float maxZ = float.MinValue;

		foreach ( var vertex in mesh.Vertices )
		{
			var localPosition = new System.Numerics.Vector3( vertex.Position.X, vertex.Position.Y, vertex.Position.Z );
			var position = System.Numerics.Vector3.Transform( localPosition, transform );
			minX = MathF.Min( minX, position.X );
			maxX = MathF.Max( maxX, position.X );
			minY = MathF.Min( minY, position.Y );
			maxY = MathF.Max( maxY, position.Y );
			minZ = MathF.Min( minZ, position.Z );
			maxZ = MathF.Max( maxZ, position.Z );
		}

		return ( minX, maxX, minY, maxY, minZ, maxZ );
	}

	private static string FormatBounds( (float MinX, float MaxX, float MinY, float MaxY, float MinZ, float MaxZ) bounds )
		=> string.Create(
			CultureInfo.InvariantCulture,
			$"x[{bounds.MinX:F2},{bounds.MaxX:F2}] y[{bounds.MinY:F2},{bounds.MaxY:F2}] z[{bounds.MinZ:F2},{bounds.MaxZ:F2}]" );

	private static string FormatMatrix( Matrix4x4 matrix )
		=> string.Create(
			CultureInfo.InvariantCulture,
			$"[{matrix.M11:F2},{matrix.M12:F2},{matrix.M13:F2},{matrix.M14:F2}] " +
			$"[{matrix.M21:F2},{matrix.M22:F2},{matrix.M23:F2},{matrix.M24:F2}] " +
			$"[{matrix.M31:F2},{matrix.M32:F2},{matrix.M33:F2},{matrix.M34:F2}] " +
			$"t[{matrix.M41:F2},{matrix.M42:F2},{matrix.M43:F2}]" );
}
