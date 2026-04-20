using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;

namespace OpenTP.FileTools;

public partial class MainWindow
{
	private readonly record struct MeshPreviewSceneModel( string Stem, ModelFile Model, Matrix4x4 InstanceTransform );
	private sealed class MeshHierarchyTreeNode
	{
		public required string Label { get; init; }
		public string? SceneMeshKey { get; init; }
		public List<MeshHierarchyTreeNode> Children { get; } = new();
	}

	private sealed class MeshPreviewScene
	{
		public required MeshPreviewSceneModel[] Models { get; init; }
		public required string Description { get; init; }
	}

	private sealed class MeshPreviewRenderData
	{
		public required MeshPreviewScene Scene { get; init; }
		public required ModelFile SelectedModel { get; init; }
		public required string SelectedStem { get; init; }
		public required IReadOnlyDictionary<string, MeshPreviewTextureLookup> TextureLookup { get; init; }
		public required bool DetailPending { get; init; }
	}

	private async Task ShowMeshPreviewAsync( TreeNodeVM node, int requestId )
	{
		byte[]? selectedData = null;
		long byteCount;
		try
		{
			if ( node.Kind == NodeKind.WadFile )
			{
				using var wad = new WadArchive( node.WadDiskPath! );
				var file = TreeNodeVM.FindWadFile( wad.Root, node.InternalPath! );
				if ( file == null )
				{
					if ( IsPreviewRequestCurrent( requestId, node ) )
						SetTextPreview( "[File not found inside WAD]" );
					return;
				}

				selectedData = file.GetData();
				byteCount = selectedData.Length;
			}
			else
			{
				if ( string.IsNullOrEmpty( node.FullPath ) )
					throw new InvalidOperationException( "MD2 preview path is missing." );

				byteCount = new FileInfo( node.FullPath ).Length;
			}
		}
		catch ( Exception ex )
		{
			if ( IsPreviewRequestCurrent( requestId, node ) )
				SetTextPreview( $"[Read error: {ex.Message}]" );
			return;
		}

		if ( !IsPreviewRequestCurrent( requestId, node ) )
			return;

		PreviewHeader.Text = node.Name;
		PreviewArea.Content = BuildMeshLoadingPanel(
			"Preparing MD2 preview",
			"Rendering the selected mesh first, then resolving textures and qickload placement in the background." );
		StatusBar.Text = $"{node.Name}  ({byteCount:N0} bytes)  building fast preview...";

		MeshPreviewRenderData quickPreview;
		try
		{
			quickPreview = await Task.Run( () => BuildMeshPreviewRenderData(
				node,
				selectedData,
				includeSiblingScene: false,
				includeTextures: false,
				detailPending: true ) );
		}
		catch ( Exception ex )
		{
			if ( IsPreviewRequestCurrent( requestId, node ) )
				SetTextPreview( $"[MD2 preview error: {ex.Message}]" );
			return;
		}

		if ( !IsPreviewRequestCurrent( requestId, node ) )
			return;

		ApplyMeshPreview( quickPreview );
		PreviewHeader.Text = node.Name;
		StatusBar.Text = $"{node.Name}  ({byteCount:N0} bytes)  fast preview ready";

		_ = LoadDetailedMeshPreviewAsync( node, selectedData, byteCount, requestId, quickPreview.SelectedModel );
	}

	private async Task LoadDetailedMeshPreviewAsync(
		TreeNodeVM node,
		byte[]? selectedData,
		long byteCount,
		int requestId,
		ModelFile selectedModel )
	{
		try
		{
			var detailedPreview = await Task.Run( () => BuildMeshPreviewRenderData(
				node,
				selectedData,
				includeSiblingScene: true,
				includeTextures: true,
				detailPending: false,
				selectedModelOverride: selectedModel ) );

			if ( !IsPreviewRequestCurrent( requestId, node ) )
				return;

			ApplyMeshPreview( detailedPreview );
			PreviewHeader.Text = node.Name;
			StatusBar.Text = $"{node.Name}  ({byteCount:N0} bytes)";
		}
		catch ( Exception ex )
		{
			if ( IsPreviewRequestCurrent( requestId, node ) )
				StatusBar.Text = $"{node.Name}  ({byteCount:N0} bytes)  fast preview ready  [detail pass skipped: {ex.Message}]";
		}
	}

	private MeshPreviewRenderData BuildMeshPreviewRenderData(
		TreeNodeVM node,
		byte[]? selectedData,
		bool includeSiblingScene,
		bool includeTextures,
		bool detailPending,
		ModelFile? selectedModelOverride = null )
	{
		var selectedModel = selectedModelOverride ?? LoadSelectedMeshPreviewModel( node, selectedData );
		var scene = BuildMeshPreviewScene( selectedModel, node, includeSiblingScene );
		IReadOnlyDictionary<string, MeshPreviewTextureLookup> lookup =
			new Dictionary<string, MeshPreviewTextureLookup>( StringComparer.OrdinalIgnoreCase );

		if ( includeTextures )
		{
			WadArchive? wad = null;
			try
			{
				if ( node.Kind == NodeKind.WadFile && !string.IsNullOrEmpty( node.WadDiskPath ) )
					wad = new WadArchive( node.WadDiskPath );
				lookup = BuildMeshPreviewTextureCache( scene.Models.Select( entry => entry.Model ), node, wad );
			}
			finally
			{
				wad?.Dispose();
			}
		}

		return new MeshPreviewRenderData
		{
			Scene = scene,
			SelectedModel = selectedModel,
			SelectedStem = Path.GetFileNameWithoutExtension( node.Name ) ?? string.Empty,
			TextureLookup = lookup,
			DetailPending = detailPending,
		};
	}

	private ModelFile LoadSelectedMeshPreviewModel( TreeNodeVM node, byte[]? selectedData )
	{
		if ( selectedData != null )
		{
			using var stream = new MemoryStream( selectedData, writable: false );
			return new ModelFile( stream );
		}

		if ( string.IsNullOrEmpty( node.FullPath ) )
			throw new InvalidOperationException( "MD2 preview path is missing." );

		using var fileStream = File.OpenRead( node.FullPath );
		return new ModelFile( fileStream );
	}

	private void ApplyMeshPreview( MeshPreviewRenderData renderData )
	{
		var scene = renderData.Scene;
		var selectedModel = renderData.SelectedModel;
		var lookup = renderData.TextureLookup;
		var textureBitmaps = lookup
			.Where( pair => pair.Value.Bitmap != null )
			.ToDictionary( pair => pair.Key, pair => pair.Value.Bitmap!, StringComparer.OrdinalIgnoreCase );

		var meshView = new MeshViewControl
		{
			HorizontalAlignment = HorizontalAlignment.Stretch,
			VerticalAlignment = VerticalAlignment.Stretch,
			MinHeight = 260,
			ShowWireframe = false,
		};
		meshView.SetScene(
			scene.Models.Select( entry => new MeshViewControl.SceneModel( entry.Model, entry.InstanceTransform ) ).ToArray(),
			textureBitmaps );
		var hierarchyPanel = BuildMeshHierarchyPanel( scene.Models, meshView );

		var wireframeToggle = new CheckBox
		{
			Content = "Show wireframe",
			IsChecked = false,
			Margin = new Thickness( 0, 0, 12, 0 ),
			VerticalAlignment = VerticalAlignment.Center,
		};
		wireframeToggle.IsCheckedChanged += (_, __) =>
		{
			meshView.ShowWireframe = wireframeToggle.IsChecked == true;
		};

		var topBar = new DockPanel
		{
			LastChildFill = false,
			Margin = new Thickness( 10, 10, 10, 6 ),
		};
		DockPanel.SetDock( wireframeToggle, Dock.Right );
		topBar.Children.Add( wireframeToggle );
		topBar.Children.Add( BuildMeshInfoPanel(
			scene.Models.Select( entry => entry.Model ),
			lookup.Count,
			scene.Description ) );

		var textureHeader = new TextBlock
		{
			Text = renderData.DetailPending ? "Texture References (loading...)" : "Texture References",
			FontFamily = "Monospace",
			FontSize = 13,
			Foreground = Brushes.LightGray,
			Margin = new Thickness( 10, 8, 10, 6 ),
		};

		var textureScroll = new ScrollViewer
		{
			HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			Content = renderData.DetailPending
				? BuildMeshPendingPanel( "Resolving local/shared textures and full object placement..." )
				: BuildMeshTextureReferencePanel( scene.Models.Select( entry => entry.Model ), lookup ),
			MinHeight = 120,
		};

		var previewGrid = new Grid();
		previewGrid.ColumnDefinitions.Add( new ColumnDefinition( new GridLength( 1, GridUnitType.Star ) ) );
		previewGrid.ColumnDefinitions.Add( new ColumnDefinition( GridLength.Auto ) );
		previewGrid.Children.Add( meshView );
		Grid.SetColumn( hierarchyPanel, 1 );
		previewGrid.Children.Add( hierarchyPanel );

		var layout = new Grid();
		layout.RowDefinitions.Add( new RowDefinition( GridLength.Auto ) );
		layout.RowDefinitions.Add( new RowDefinition( new GridLength( 1, GridUnitType.Star ) ) );
		layout.RowDefinitions.Add( new RowDefinition( GridLength.Auto ) );
		layout.RowDefinitions.Add( new RowDefinition( GridLength.Auto ) );
		layout.RowDefinitions.Add( new RowDefinition( new GridLength( 4 ) ) );
		layout.RowDefinitions.Add( new RowDefinition( new GridLength( 180 ) ) );

		layout.Children.Add( topBar );
		Grid.SetRow( previewGrid, 1 );
		layout.Children.Add( previewGrid );
		Grid.SetRow( textureHeader, 2 );
		layout.Children.Add( textureHeader );

		var animInfo = BuildAnimationInfoControl( selectedModel, renderData.SelectedStem );
		if ( animInfo != null )
		{
			Grid.SetRow( animInfo, 3 );
			layout.Children.Add( animInfo );
		}

		var splitter = new GridSplitter
		{
			Height = 4,
			HorizontalAlignment = HorizontalAlignment.Stretch,
			Background = new SolidColorBrush( Avalonia.Media.Color.Parse( "#2a2a2a" ) ),
		};
		Grid.SetRow( splitter, 4 );
		layout.Children.Add( splitter );

		Grid.SetRow( textureScroll, 5 );
		layout.Children.Add( textureScroll );

		PreviewArea.Content = layout;
	}

	private Control BuildMeshLoadingPanel( string title, string message )
	{
		return new Border
		{
			Margin = new Thickness( 12 ),
			Padding = new Thickness( 18 ),
			Background = new SolidColorBrush( Avalonia.Media.Color.Parse( "#11161a" ) ),
			BorderBrush = new SolidColorBrush( Avalonia.Media.Color.Parse( "#2d4650" ) ),
			BorderThickness = new Thickness( 1 ),
			Child = new StackPanel
			{
				Spacing = 8,
				Children =
				{
					new TextBlock
					{
						Text = title,
						FontFamily = "Monospace",
						FontSize = 14,
						Foreground = Brushes.Gainsboro,
					},
					new TextBlock
					{
						Text = message,
						Foreground = Brushes.Gray,
						TextWrapping = TextWrapping.Wrap,
					},
				},
			},
		};
	}

	private Control BuildMeshPendingPanel( string message )
	{
		return new Border
		{
			Margin = new Thickness( 8 ),
			Padding = new Thickness( 12 ),
			Background = new SolidColorBrush( Avalonia.Media.Color.Parse( "#171717" ) ),
			BorderBrush = new SolidColorBrush( Avalonia.Media.Color.Parse( "#303030" ) ),
			BorderThickness = new Thickness( 1 ),
			Child = new TextBlock
			{
				Text = message,
				FontFamily = "Monospace",
				Foreground = Brushes.Gray,
				TextWrapping = TextWrapping.Wrap,
			},
		};
	}

	private MeshPreviewScene BuildMeshPreviewScene( ModelFile selectedModel, TreeNodeVM node, bool includeSiblingScene )
	{
		var singleModelScene = new MeshPreviewScene
		{
			Models = new[] { new MeshPreviewSceneModel( Path.GetFileNameWithoutExtension( node.Name ), selectedModel, Matrix4x4.Identity ) },
			Description = includeSiblingScene ? "Single-model preview" : "Fast preview (selected mesh only)",
		};

		if ( !includeSiblingScene || node.Kind == NodeKind.WadFile || string.IsNullOrEmpty( node.FullPath ) )
			return singleModelScene;

		var directory = Path.GetDirectoryName( node.FullPath );
		if ( string.IsNullOrEmpty( directory ) )
			return singleModelScene;

		var selectedFullPath = Path.GetFullPath( node.FullPath );
		var qickloadPath = Path.Combine( directory, "qickload.txt" );
		if ( !File.Exists( qickloadPath ) )
			return singleModelScene;

		var entries = File.ReadAllLines( qickloadPath )
			.Select( line => line.Trim() )
			.Where( line => !string.IsNullOrWhiteSpace( line ) )
			.Where( line => line.EndsWith( ".md2", StringComparison.OrdinalIgnoreCase ) )
			.ToArray();

		var loaded = new List<(MeshPreviewSceneModel Model, string[] MeshNames, Matrix4x4[] MeshTransforms)>();
		foreach ( var entry in entries )
		{
			var fullPath = Path.GetFullPath( Path.Combine( directory, entry ) );
			if ( !File.Exists( fullPath ) )
				continue;

			ModelFile model;
			if ( string.Equals( fullPath, selectedFullPath, StringComparison.OrdinalIgnoreCase ) )
			{
				model = selectedModel;
			}
			else
			{
				using var modelStream = File.OpenRead( fullPath );
				model = new ModelFile( modelStream );
			}

			if ( model.Meshes.Count == 0 )
				continue;

			var localTransforms = ModelTransformComposer.NormalizeLocalTransforms( model.Meshes );
			var parentIndices = model.Meshes.Select( mesh => mesh.ParentIndex ).ToArray();
			var inheritParentBasis = ModelTransformComposer.ComputeParentBasisInheritance( model.Meshes );
			var meshTransforms = ModelTransformComposer.ComposeMeshTransforms( localTransforms, parentIndices, inheritParentBasis, meshes: model.Meshes );

			loaded.Add( (
				new MeshPreviewSceneModel( Path.GetFileNameWithoutExtension( entry ), model, Matrix4x4.Identity ),
				ModelTransformComposer.GetMeshNames( model.Meshes ),
				meshTransforms ) );
		}

		if ( loaded.Count == 0 )
			return singleModelScene;

		var placements = loaded
			.Select( item => new ModelTransformComposer.ScenePlacement( item.Model.Stem, item.MeshNames, item.MeshTransforms ) )
			.ToArray();
		var sceneModels = new MeshPreviewSceneModel[loaded.Count];
		for ( int i = 0; i < loaded.Count; i++ )
		{
			var item = loaded[i];
			var instanceTransform = item.Model.InstanceTransform;
			var parentIndices = item.Model.Model.Meshes.Select( mesh => mesh.ParentIndex ).ToArray();
			if ( ModelTransformComposer.TryResolveSupplementalPlacement(
				placements,
				item.Model.Stem,
				item.MeshNames,
				item.MeshTransforms,
				parentIndices,
				out var placementTransform,
				out _,
				out _,
				out _ ) )
			{
				instanceTransform = placementTransform;
			}

			sceneModels[i] = item.Model with { InstanceTransform = instanceTransform };
		}

		return new MeshPreviewScene
		{
			Models = sceneModels,
			Description = loaded.Count > 1
				? $"Object preview from qickload.txt ({loaded.Count} geometry file(s))"
				: "Single-model preview",
		};
	}

	private Control BuildMeshInfoPanel( IEnumerable<ModelFile> models, int resolvedTextureCount, string description )
	{
		var materialized = models.ToArray();
		int meshCount = materialized.Sum( model => model.Meshes.Count );
		int vertexCount = materialized.Sum( model => model.Meshes.Sum( mesh => mesh.Vertices?.Length ?? 0 ) );
		int triangleCount = materialized.Sum( model => model.Meshes.Sum( mesh => (mesh.Indices?.Length ?? 0) / 3 ) );

		return new TextBlock
		{
			Text = $"{description}   Meshes: {meshCount}   Vertices: {vertexCount:N0}   Triangles: {triangleCount:N0}   Textures: {resolvedTextureCount}",
			FontFamily = "Monospace",
			Foreground = Brushes.Gainsboro,
			VerticalAlignment = VerticalAlignment.Center,
		};
	}

	private Control BuildMeshHierarchyPanel( IReadOnlyList<MeshPreviewSceneModel> sceneModels, MeshViewControl meshView )
	{
		var roots = sceneModels
			.Select( (sceneModel, modelIndex) => BuildMeshHierarchyTree( sceneModel, modelIndex ) )
			.Select( BuildHierarchyTreeItem )
			.ToArray();

		var tree = new TreeView
		{
			ItemsSource = roots,
			Margin = new Thickness( 0 ),
		};
		tree.SelectionChanged += (_, __) =>
		{
			meshView.SelectedSceneMeshKey =
				tree.SelectedItem is TreeViewItem item && item.Tag is MeshHierarchyTreeNode node
					? node.SceneMeshKey
					: null;
		};

		var header = new TextBlock
		{
			Text = "Mesh Hierarchy",
			FontFamily = "Monospace",
			FontSize = 13,
			Foreground = Brushes.LightGray,
			Margin = new Thickness( 10, 8, 10, 6 ),
		};

		var scroll = new ScrollViewer
		{
			Content = tree,
			HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			Margin = new Thickness( 6, 0, 6, 6 ),
		};

		var content = new Grid();
		content.RowDefinitions.Add( new RowDefinition( GridLength.Auto ) );
		content.RowDefinitions.Add( new RowDefinition( new GridLength( 1, GridUnitType.Star ) ) );
		content.Children.Add( header );
		Grid.SetRow( scroll, 1 );
		content.Children.Add( scroll );

		return new Border
		{
			Width = 320,
			Margin = new Thickness( 8, 0, 10, 0 ),
			Padding = new Thickness( 0 ),
			Background = new SolidColorBrush( Avalonia.Media.Color.Parse( "#121212" ) ),
			BorderBrush = new SolidColorBrush( Avalonia.Media.Color.Parse( "#2b2b2b" ) ),
			BorderThickness = new Thickness( 1 ),
			Child = content,
		};
	}

	private MeshHierarchyTreeNode BuildMeshHierarchyTree( MeshPreviewSceneModel sceneModel, int modelIndex )
	{
		var model = sceneModel.Model;
		if ( model.HierarchyNodes.Count == 0 )
		{
			var meshRoot = new MeshHierarchyTreeNode
			{
				Label = $"{sceneModel.Stem} ({model.Meshes.Count} mesh{(model.Meshes.Count == 1 ? string.Empty : "es")})",
			};

			var meshNodes = model.Meshes
				.Select( (mesh, index) => new MeshHierarchyTreeNode
				{
					Label = $"{mesh.Name.TrimEnd( '\0' )} [mesh {index}]",
					SceneMeshKey = MeshViewControl.BuildSceneMeshKey( modelIndex, index ),
				} )
				.ToArray();

			for ( int i = 0; i < model.Meshes.Count; i++ )
			{
				int parentIndex = model.Meshes[i].ParentIndex;
				if ( parentIndex >= 0 && parentIndex < meshNodes.Length )
					meshNodes[parentIndex].Children.Add( meshNodes[i] );
				else
					meshRoot.Children.Add( meshNodes[i] );
			}

			return meshRoot;
		}

		int renderableCount = model.HierarchyNodes.Count( node => node.IsRenderable );
		int helperCount = model.HierarchyNodes.Count - renderableCount;
		var root = new MeshHierarchyTreeNode
		{
			Label = $"{sceneModel.Stem} ({renderableCount} mesh{(renderableCount == 1 ? string.Empty : "es")}, {helperCount} helper{(helperCount == 1 ? string.Empty : "s")})",
		};

		var nodes = model.HierarchyNodes
			.Select( node => new MeshHierarchyTreeNode
			{
				Label = node.IsRenderable
					? $"{node.Name} [mesh {node.VisibleMeshIndex}]"
					: $"{node.Name} [helper]",
				SceneMeshKey = node.IsRenderable
					? MeshViewControl.BuildSceneMeshKey( modelIndex, node.VisibleMeshIndex )
					: null,
			} )
			.ToArray();

		for ( int i = 0; i < model.HierarchyNodes.Count; i++ )
		{
			int parentIndex = model.HierarchyNodes[i].ParentIndex;
			if ( parentIndex >= 0 && parentIndex < nodes.Length )
				nodes[parentIndex].Children.Add( nodes[i] );
			else
				root.Children.Add( nodes[i] );
		}

		return root;
	}

	private TreeViewItem BuildHierarchyTreeItem( MeshHierarchyTreeNode node )
	{
		var item = new TreeViewItem
		{
			Header = new TextBlock
			{
				Text = node.Label,
				FontFamily = "Monospace",
				Foreground = Brushes.Gainsboro,
			},
			Tag = node,
			IsExpanded = true,
		};

		if ( node.Children.Count > 0 )
			item.ItemsSource = node.Children.Select( BuildHierarchyTreeItem ).ToArray();

		return item;
	}

	private Control? BuildAnimationInfoControl( ModelFile model, string stem )
	{
		if ( model.CompactAnimation != null )
			return ShowCompactAnimPreview( model.CompactAnimation, stem );

		if ( model.TextureAnimationTiming != null )
			return ShowTextureSwapAnimPreview( model.TextureAnimationTiming );

		return null;
	}

	private Control ShowCompactAnimPreview( ModelFile.CompactAnimationData anim, string stem )
	{
		string? compactRole = TryGetCompactAnimationRoleLabel( stem );
		string label = anim.TransformPlayback != null
			? $"Compact transform animation: {anim.TransformPlayback.Tracks.Length} track(s), {anim.FrameCount} frame(s), {anim.FrameDurationMs} ms/frame"
			: $"Compact morph animation: {anim.SegmentCount} segment(s), {anim.TotalAffectedVertices} affected verts, {anim.FrameCount} frame(s), {anim.FrameDurationMs} ms/frame";

		var content = new StackPanel
		{
			Spacing = 6,
		};

		if ( !string.IsNullOrWhiteSpace( compactRole ) )
		{
			content.Children.Add( new Border
			{
				HorizontalAlignment = HorizontalAlignment.Left,
				Background = new SolidColorBrush( compactRole == "Construct"
					? Avalonia.Media.Color.Parse( "#3f2412" )
					: Avalonia.Media.Color.Parse( "#183030" ) ),
				BorderBrush = new SolidColorBrush( compactRole == "Construct"
					? Avalonia.Media.Color.Parse( "#b66d2e" )
					: Avalonia.Media.Color.Parse( "#4ca3a3" ) ),
				BorderThickness = new Thickness( 1 ),
				CornerRadius = new CornerRadius( 4 ),
				Padding = new Thickness( 6, 2 ),
				Child = new TextBlock
				{
					Text = compactRole,
					FontFamily = "Monospace",
					FontWeight = FontWeight.SemiBold,
					Foreground = compactRole == "Construct" ? Brushes.PeachPuff : Brushes.Aquamarine,
				},
			} );
		}

		content.Children.Add( new TextBlock
		{
			Text = label,
			FontFamily = "Monospace",
			Foreground = Brushes.LightSteelBlue,
			TextWrapping = TextWrapping.Wrap,
		} );

		return new Border
		{
			Background = new SolidColorBrush( Avalonia.Media.Color.Parse( "#171f21" ) ),
			BorderBrush = new SolidColorBrush( Avalonia.Media.Color.Parse( "#2a5f63" ) ),
			BorderThickness = new Thickness( 1 ),
			Margin = new Thickness( 10, 0, 10, 6 ),
			Padding = new Thickness( 8, 6 ),
			Child = content,
		};
	}

	private static string? TryGetCompactAnimationRoleLabel( string stem )
	{
		if ( string.IsNullOrWhiteSpace( stem ) )
			return null;

		int index = stem.Length - 1;
		while ( index >= 0 && char.IsDigit( stem[index] ) )
			index--;

		if ( index <= 0 )
			return null;

		return char.ToLowerInvariant( stem[index] ) switch
		{
			'm' => "Idle",
			'c' => "Construct",
			_ => null,
		};
	}

	private Control ShowTextureSwapAnimPreview( ModelFile.UnknownAnimationTiming timing )
	{
		return new Border
		{
			Background = new SolidColorBrush( Avalonia.Media.Color.Parse( "#201a17" ) ),
			BorderBrush = new SolidColorBrush( Avalonia.Media.Color.Parse( "#6d4b2c" ) ),
			BorderThickness = new Thickness( 1 ),
			Margin = new Thickness( 10, 0, 10, 6 ),
			Padding = new Thickness( 8, 6 ),
			Child = new TextBlock
			{
				Text = $"Texture-swap timing: {timing.FrameCount} frame(s), {timing.FrameDurationMs} ms/frame",
				FontFamily = "Monospace",
				Foreground = Brushes.Bisque,
			},
		};
	}

	private WrapPanel BuildMeshTextureReferencePanel(
		IEnumerable<ModelFile> models,
		IReadOnlyDictionary<string, MeshPreviewTextureLookup> lookup )
	{
		var names = models
			.SelectMany( model => model.Meshes )
			.SelectMany( mesh => mesh.Materials ?? Array.Empty<ModelFile.MaterialData>() )
			.Select( material => material.Name?.Trim() ?? string.Empty )
			.Where( name => !string.IsNullOrWhiteSpace( name ) )
			.Distinct( StringComparer.OrdinalIgnoreCase )
			.OrderBy( name => name, StringComparer.OrdinalIgnoreCase )
			.ToList();

		var panel = new WrapPanel
		{
			Orientation = Orientation.Horizontal,
			Margin = new Thickness( 8 ),
		};

		foreach ( var name in names )
		{
			lookup.TryGetValue( NormalizeTextureLookupKey( name ), out var resolved );
			panel.Children.Add( BuildTextureReferenceCard( name, resolved ) );
		}

		if ( panel.Children.Count == 0 )
		{
			panel.Children.Add( new TextBlock
			{
				Text = "No material references in this preview.",
				FontFamily = "Monospace",
				Foreground = Brushes.Gray,
				Margin = new Thickness( 8 ),
			} );
		}

		return panel;
	}

	private Control BuildTextureReferenceCard( string name, MeshPreviewTextureLookup? resolved )
	{
		Control preview;
		if ( resolved?.Bitmap != null )
		{
			preview = new Image
			{
				Source = resolved.Bitmap,
				Width = 84,
				Height = 84,
				Stretch = Stretch.Uniform,
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center,
			};
		}
		else
		{
			preview = new Border
			{
				Width = 84,
				Height = 84,
				Background = new SolidColorBrush( Avalonia.Media.Color.Parse( "#222" ) ),
				Child = new TextBlock
				{
					Text = "missing",
					FontFamily = "Monospace",
					Foreground = Brushes.Gray,
					HorizontalAlignment = HorizontalAlignment.Center,
					VerticalAlignment = VerticalAlignment.Center,
				},
			};
		}

		var sourceText = resolved == null
			? "unresolved"
			: $"{(resolved.Source == MeshPreviewTextureSource.Local ? "local" : "shared")}: {resolved.DisplaySource}";

		var content = new StackPanel
		{
			Children =
			{
				preview,
				new TextBlock
				{
					Text = name,
					FontFamily = "Monospace",
					Foreground = Brushes.Gainsboro,
					TextAlignment = TextAlignment.Center,
					Margin = new Thickness( 0, 8, 0, 4 ),
				},
				new TextBlock
				{
					Text = sourceText,
					FontSize = 11,
					Foreground = Brushes.Gray,
					TextWrapping = TextWrapping.Wrap,
				},
			},
		};

		if ( resolved == null || (resolved.DiskPath == null && (resolved.WadDiskPath == null || resolved.InternalPath == null)) )
		{
			return new Border
			{
				Width = 170,
				Margin = new Thickness( 6 ),
				Padding = new Thickness( 8 ),
				Background = new SolidColorBrush( Avalonia.Media.Color.Parse( "#171717" ) ),
				BorderBrush = new SolidColorBrush( Avalonia.Media.Color.Parse( "#303030" ) ),
				BorderThickness = new Thickness( 1 ),
				Child = content,
			};
		}

		var button = new Button
		{
			Width = 170,
			Margin = new Thickness( 6 ),
			Padding = new Thickness( 8 ),
			Background = new SolidColorBrush( Avalonia.Media.Color.Parse( "#171717" ) ),
			BorderBrush = new SolidColorBrush( Avalonia.Media.Color.Parse( "#303030" ) ),
			BorderThickness = new Thickness( 1 ),
			Content = content,
			HorizontalContentAlignment = HorizontalAlignment.Stretch,
		};
		button.Click += async (_, __) => await NavigateToTextureLookupAsync( resolved );
		return button;
	}
}
