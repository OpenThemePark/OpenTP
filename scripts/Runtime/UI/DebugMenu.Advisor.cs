using Godot;
using System.Collections.Generic;
using System.Linq;
using System.Text;

public partial class DebugMenu
{
	private RichTextLabel? _advisorStatusLabel;
	private RichTextLabel? _advisorCostumeLabel;
	private SubViewport? _advisorViewport;
	private Node3D? _advisorPreviewWorldRoot;
	private Node3D? _advisorPreviewPivot;
	private Node3D? _advisorPreviewNode;
	private Camera3D? _advisorPreviewCamera;
	private ItemList? _advisorAnimList;
	private RichTextLabel? _advisorDetailLabel;
	private Button? _advisorPlayAllButton;
	private Button? _advisorStopAllButton;
	private Button? _advisorPlaySelectedButton;
	private Button? _advisorStopSelectedButton;
	private HSlider? _advisorSeekSlider;
	private Label? _advisorSeekLabel;
	private bool _advisorUpdatingSeekSlider;
	private double _advisorRuntimeRefreshTimer;
	private readonly List<Node> _advisorAnimationNodes = new();

	private void BuildAdvisorTab()
	{
		var tab = new VBoxContainer { Name = "Advisor" };
		_tabs.AddChild( tab );

		_advisorStatusLabel = new RichTextLabel
		{
			BbcodeEnabled = true,
			FitContent = true,
		};
		_advisorStatusLabel.AddThemeFontSizeOverride( "normal_font_size", 11 );
		tab.AddChild( _advisorStatusLabel );

		var toolbar = new HBoxContainer();
		toolbar.AddThemeConstantOverride( "separation", 6 );
		tab.AddChild( toolbar );

		var rebuildButton = new Button { Text = "Rebuild Preview" };
		rebuildButton.Pressed += () => RebuildAdvisorPreview( selectFirst: true );
		toolbar.AddChild( rebuildButton );

		_advisorPlayAllButton = new Button { Text = "Play All" };
		_advisorPlayAllButton.Pressed += () =>
		{
			if ( _advisorPreviewNode != null && GodotObject.IsInstanceValid( _advisorPreviewNode ) )
			{
				_loader.SetAnimationsPlayingUnder( _advisorPreviewNode, true );
				UpdateAdvisorSelectionDetails();
			}
		};
		toolbar.AddChild( _advisorPlayAllButton );

		_advisorStopAllButton = new Button { Text = "Stop All" };
		_advisorStopAllButton.Pressed += () =>
		{
			if ( _advisorPreviewNode != null && GodotObject.IsInstanceValid( _advisorPreviewNode ) )
			{
				_loader.SetAnimationsPlayingUnder( _advisorPreviewNode, false );
				UpdateAdvisorSelectionDetails();
			}
		};
		toolbar.AddChild( _advisorStopAllButton );

		var body = new HSplitContainer
		{
			SizeFlagsVertical = Control.SizeFlags.ExpandFill,
		};
		body.SplitOffsets = new[] { 380 };
		tab.AddChild( body );

		var previewPane = new VBoxContainer
		{
			CustomMinimumSize = new Vector2( 360, 0 ),
			SizeFlagsVertical = Control.SizeFlags.ExpandFill,
		};
		body.AddChild( previewPane );

		var previewHeader = new Label { Text = "Preview" };
		previewHeader.AddThemeColorOverride( "font_color", new Color( 0.58f, 0.88f, 1.0f ) );
		previewPane.AddChild( previewHeader );

		var previewBorder = new PanelContainer
		{
			CustomMinimumSize = new Vector2( 0, 320 ),
			SizeFlagsVertical = Control.SizeFlags.ExpandFill,
		};
		previewPane.AddChild( previewBorder );

		var previewContainer = new SubViewportContainer
		{
			Stretch = true,
			MouseFilter = Control.MouseFilterEnum.Ignore,
			SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
			SizeFlagsVertical = Control.SizeFlags.ExpandFill,
		};
		previewBorder.AddChild( previewContainer );

		_advisorViewport = new SubViewport
		{
			Disable3D = false,
			TransparentBg = false,
			HandleInputLocally = false,
			RenderTargetUpdateMode = SubViewport.UpdateMode.Once,
			OwnWorld3D = true,
			Size = new Vector2I( 720, 480 ),
			Msaa3D = Viewport.Msaa.Msaa4X,
		};
		previewContainer.AddChild( _advisorViewport );

		var environment = new Godot.Environment
		{
			BackgroundMode = Godot.Environment.BGMode.Color,
			BackgroundColor = new Color( 0.035f, 0.04f, 0.06f ),
			AmbientLightSource = Godot.Environment.AmbientSource.Color,
			AmbientLightColor = new Color( 0.62f, 0.68f, 0.8f ),
			AmbientLightEnergy = 0.7f,
		};
		var worldEnvironment = new WorldEnvironment
		{
			Environment = environment,
		};
		_advisorViewport.AddChild( worldEnvironment );

		_advisorPreviewWorldRoot = new Node3D { Name = "AdvisorPreviewWorld" };
		_advisorViewport.AddChild( _advisorPreviewWorldRoot );

		_advisorPreviewPivot = new Node3D { Name = "AdvisorPreviewPivot" };
		_advisorPreviewWorldRoot.AddChild( _advisorPreviewPivot );

		var light = new DirectionalLight3D
		{
			Position = new Vector3( 0f, 8f, 6f ),
			RotationDegrees = new Vector3( -40f, 35f, 0f ),
			LightEnergy = 2.3f,
			ShadowEnabled = false,
		};
		_advisorPreviewWorldRoot.AddChild( light );

		_advisorPreviewCamera = new Camera3D
		{
			Name = "AdvisorPreviewCamera",
			Current = true,
			Position = new Vector3( 0f, 3f, 8f ),
			Near = 0.05f,
			Far = 200f,
			Fov = 35f,
		};
		_advisorPreviewWorldRoot.AddChild( _advisorPreviewCamera );

		var costumeHeader = new Label { Text = "ThemeAdvisorCostumes" };
		costumeHeader.AddThemeColorOverride( "font_color", new Color( 0.58f, 0.88f, 1.0f ) );
		previewPane.AddChild( costumeHeader );

		var costumeScroll = new ScrollContainer
		{
			CustomMinimumSize = new Vector2( 0, 170 ),
			HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
		};
		previewPane.AddChild( costumeScroll );

		_advisorCostumeLabel = new RichTextLabel
		{
			BbcodeEnabled = true,
			FitContent = true,
			SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
		};
		_advisorCostumeLabel.AddThemeFontSizeOverride( "normal_font_size", 11 );
		costumeScroll.AddChild( _advisorCostumeLabel );

		var detailPane = new VBoxContainer
		{
			SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
			SizeFlagsVertical = Control.SizeFlags.ExpandFill,
		};
		body.AddChild( detailPane );

		var listHeader = new Label { Text = "Advisor Animations" };
		listHeader.AddThemeColorOverride( "font_color", new Color( 0.58f, 0.88f, 1.0f ) );
		detailPane.AddChild( listHeader );

		_advisorAnimList = new ItemList
		{
			SizeFlagsVertical = Control.SizeFlags.ExpandFill,
			CustomMinimumSize = new Vector2( 0, 220 ),
			SelectMode = ItemList.SelectModeEnum.Single,
		};
		_advisorAnimList.AddThemeFontSizeOverride( "font_size", 11 );
		_advisorAnimList.ItemSelected += OnAdvisorAnimationSelected;
		detailPane.AddChild( _advisorAnimList );

		var selectedToolbar = new HBoxContainer();
		selectedToolbar.AddThemeConstantOverride( "separation", 6 );
		detailPane.AddChild( selectedToolbar );

		_advisorPlaySelectedButton = new Button { Text = "Play Selected" };
		_advisorPlaySelectedButton.Pressed += () =>
		{
			var selected = GetSelectedAdvisorAnimationNode();
			if ( selected != null )
			{
				_loader.PlayAnimation( selected );
				UpdateAdvisorSelectionDetails();
			}
		};
		selectedToolbar.AddChild( _advisorPlaySelectedButton );

		_advisorStopSelectedButton = new Button { Text = "Stop Selected" };
		_advisorStopSelectedButton.Pressed += () =>
		{
			var selected = GetSelectedAdvisorAnimationNode();
			if ( selected != null )
			{
				_loader.StopAnimation( selected );
				UpdateAdvisorSelectionDetails();
			}
		};
		selectedToolbar.AddChild( _advisorStopSelectedButton );

		_advisorSeekLabel = new Label { Text = "Seek: —" };
		_advisorSeekLabel.AddThemeColorOverride( "font_color", new Color( 0.72f, 0.8f, 0.92f ) );
		detailPane.AddChild( _advisorSeekLabel );

		_advisorSeekSlider = new HSlider
		{
			MinValue = 0,
			MaxValue = 100,
			Step = 1,
			SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
		};
		_advisorSeekSlider.ValueChanged += OnAdvisorSeekChanged;
		detailPane.AddChild( _advisorSeekSlider );

		var detailScroll = new ScrollContainer
		{
			SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
			SizeFlagsVertical = Control.SizeFlags.ExpandFill,
			HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
		};
		detailPane.AddChild( detailScroll );

		_advisorDetailLabel = new RichTextLabel
		{
			BbcodeEnabled = true,
			FitContent = true,
			SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
		};
		_advisorDetailLabel.AddThemeFontSizeOverride( "normal_font_size", 11 );
		detailScroll.AddChild( _advisorDetailLabel );
	}

	private void RefreshAdvisorTab()
	{
		RefreshAdvisorCostumeInfo();
		RebuildAdvisorPreview( selectFirst: true );
	}

	private void RefreshAdvisorCostumeInfo()
	{
		if ( _advisorCostumeLabel == null )
			return;

		var sb = new StringBuilder();
		sb.AppendLine( "[color=#88ccff][b]Current level SAM[/b][/color]" );

		if ( _levelSam == null )
		{
			sb.AppendLine( "[color=#999999]Level SAM is not loaded yet.[/color]" );
			_advisorCostumeLabel.Text = sb.ToString();
			return;
		}

		if ( _levelSam.AdvisorCostumes.Length == 0 )
		{
			sb.AppendLine( "[color=#999999]No ThemeAdvisorCostumes entries in this level.[/color]" );
		}
		else
		{
			sb.AppendLine( "[table=3]" );
			sb.Append( "[cell bgcolor=#0d1825 padding=3,2,3,2][color=#8899cc]Idx[/color][/cell]" );
			sb.Append( "[cell bgcolor=#0d1825 padding=3,2,3,2][color=#8899cc]AddOns[/color][/cell]" );
			sb.Append( "[cell bgcolor=#0d1825 padding=3,2,3,2][color=#8899cc]SubOffs[/color][/cell]" );
			for ( int i = 0; i < _levelSam.AdvisorCostumes.Length; i++ )
			{
				var costume = _levelSam.AdvisorCostumes[i];
				sb.Append( $"[cell bgcolor=#090d14 padding=3,2,3,2]{i}[/cell]" );
				sb.Append( $"[cell bgcolor=#090d14 padding=3,2,3,2]{costume.AddOns}[/cell]" );
				sb.Append( $"[cell bgcolor=#090d14 padding=3,2,3,2]{costume.SubOffs}[/cell]" );
			}
			sb.AppendLine( "[/table]" );
		}

		sb.AppendLine();
		sb.AppendLine( "[color=#7799bb]Preview source:[/color] global/Advisor" );
		sb.AppendLine( "[color=#666666]ThemeAdvisorCostumes are shown here as decoded SAM data; the preview currently uses the global advisor asset set and its compact MD2 companions.[/color]" );
		_advisorCostumeLabel.Text = sb.ToString();
	}

	private void RebuildAdvisorPreview( bool selectFirst )
	{
		if ( _advisorPreviewPivot == null )
			return;

		string? preferredSelection = null;
		var selected = GetSelectedAdvisorAnimationNode();
		if ( selected != null && selected.HasMeta( "dbg_anim_file" ) )
			preferredSelection = selected.GetMeta( "dbg_anim_file" ).AsString();

		foreach ( var child in _advisorPreviewPivot.GetChildren() )
		{
			if ( child is Node childNode )
				childNode.Free();
		}

		_advisorPreviewNode = _loader.BuildAdvisorPreviewNode();
		_advisorPreviewPivot.AddChild( _advisorPreviewNode );
		FrameAdvisorPreview();
		RefreshAdvisorAnimationList( selectFirst, preferredSelection );
		UpdateAdvisorStatus();
	}

	private void FrameAdvisorPreview()
	{
		if ( _advisorPreviewNode == null || !GodotObject.IsInstanceValid( _advisorPreviewNode ) || _advisorPreviewCamera == null )
			return;

		if ( !TryGetCombinedBounds( _advisorPreviewNode, out var bounds ) )
		{
			_advisorPreviewNode.Position = Vector3.Zero;
			_advisorPreviewCamera.LookAtFromPosition( new Vector3( 0f, 2.5f, 8f ), Vector3.Zero, Vector3.Up );
			UiViewportHelper.QueueViewportRender( _advisorViewport );
			return;
		}

		Vector3 center = bounds.Position + bounds.Size * 0.5f;
		_advisorPreviewNode.Position = -center;

		float size = Mathf.Max( bounds.Size.X, Mathf.Max( bounds.Size.Y, bounds.Size.Z ) );
		if ( size < 1.0f )
			size = 1.0f;

		_advisorPreviewCamera.LookAtFromPosition(
			new Vector3( size * 0.55f, size * 0.4f, size * 1.9f ),
			new Vector3( 0f, bounds.Size.Y * 0.1f, 0f ),
			Vector3.Up );
		UiViewportHelper.QueueViewportRender( _advisorViewport );
	}

	private void RefreshAdvisorAnimationList( bool selectFirst, string? preferredSelection = null )
	{
		_advisorAnimationNodes.Clear();
		_advisorAnimList?.Clear();

		if ( _advisorPreviewNode == null || !GodotObject.IsInstanceValid( _advisorPreviewNode ) )
		{
			if ( _advisorDetailLabel != null )
				_advisorDetailLabel.Text = "[color=#999999]Advisor preview is not available.[/color]";
			UpdateAdvisorActionState( null );
			return;
		}

		_advisorAnimationNodes.AddRange( AnimationDebugInfo.GetAnimationNodes( _advisorPreviewNode ) );
		if ( _advisorAnimList != null )
		{
			foreach ( var anim in _advisorAnimationNodes )
			{
				string display = AnimationDebugInfo.GetDisplayName( anim );
				string status = AnimationDebugInfo.GetStatus( anim );
				_advisorAnimList.AddItem( $"{display}  [{status}]" );
			}

			if ( _advisorAnimationNodes.Count > 0 )
			{
				int selectionIndex = -1;
				if ( !string.IsNullOrWhiteSpace( preferredSelection ) )
				{
					selectionIndex = _advisorAnimationNodes.FindIndex( node =>
						node.HasMeta( "dbg_anim_file" ) &&
						string.Equals( node.GetMeta( "dbg_anim_file" ).AsString(), preferredSelection, System.StringComparison.OrdinalIgnoreCase ) );
				}

				if ( selectionIndex < 0 && selectFirst )
					selectionIndex = 0;

				if ( selectionIndex >= 0 )
					_advisorAnimList.Select( selectionIndex );
			}
		}

		UpdateAdvisorSelectionDetails();
	}

	private void UpdateAdvisorStatus()
	{
		if ( _advisorStatusLabel == null )
			return;

		int meshCount = _advisorPreviewNode != null && GodotObject.IsInstanceValid( _advisorPreviewNode )
			? CountDescendants<MeshInstance3D>( _advisorPreviewNode )
			: 0;
		bool anyPlaying = _advisorPreviewNode != null &&
			GodotObject.IsInstanceValid( _advisorPreviewNode ) &&
			_loader.AreAnyAnimationsPlayingUnder( _advisorPreviewNode );
		string source = _advisorPreviewNode != null &&
			GodotObject.IsInstanceValid( _advisorPreviewNode ) &&
			_advisorPreviewNode.HasMeta( "dbg_preview_source" )
			? _advisorPreviewNode.GetMeta( "dbg_preview_source" ).AsString()
			: "global/Advisor";

		_advisorStatusLabel.Text =
			"[color=#88ccff][b]Global advisor preview[/b][/color]\n" +
			$"Level: [color=#ffdd88]{_loader.CurrentLevel}[/color]\n" +
			$"Source: [color=#aaddff]{source}[/color]\n" +
			$"Meshes: {meshCount}   Animations: {_advisorAnimationNodes.Count}   Any playing: {( anyPlaying ? "yes" : "no" )}";
	}

	private void UpdateAdvisorTabRuntime( double delta )
	{
		if ( !IsAdvisorTabActive() )
			return;

		if ( _advisorPreviewPivot != null &&
		     GodotObject.IsInstanceValid( _advisorPreviewPivot ) )
		{
			_advisorPreviewPivot.Rotation = new Vector3(
				_advisorPreviewPivot.Rotation.X,
				_advisorPreviewPivot.Rotation.Y + 0.35f * (float)delta,
				_advisorPreviewPivot.Rotation.Z );
		}

		_advisorRuntimeRefreshTimer -= delta;
		if ( _advisorRuntimeRefreshTimer > 0.0 )
			return;

		_advisorRuntimeRefreshTimer = 0.25;
		UpdateAdvisorSelectionDetails();
		UpdateAdvisorStatus();
	}

	private bool IsAdvisorTabActive()
	{
		if ( _tabs == null )
			return false;

		var current = _tabs.GetCurrentTabControl();
		return current != null && string.Equals( current.Name, "Advisor", System.StringComparison.OrdinalIgnoreCase );
	}

	private void OnAdvisorAnimationSelected( long index )
	{
		UpdateAdvisorSelectionDetails();
	}

	private void OnAdvisorSeekChanged( double value )
	{
		if ( _advisorUpdatingSeekSlider )
			return;

		var selected = GetSelectedAdvisorAnimationNode();
		if ( selected == null || !AnimationDebugInfo.IsSeekable( selected ) )
			return;

		_loader.AnimationService.SeekAnimation( selected, (float)( value / 100.0 ) );
		UpdateAdvisorSelectionDetails();
	}

	private void UpdateAdvisorSelectionDetails()
	{
		var selected = GetSelectedAdvisorAnimationNode();
		UpdateAdvisorActionState( selected );

		if ( _advisorDetailLabel == null )
			return;

		if ( selected == null )
		{
			_advisorDetailLabel.Text = _advisorAnimationNodes.Count == 0
				? "[color=#999999]No advisor animation metadata is currently bound.[/color]"
				: "[color=#999999]Select an advisor animation to inspect it here.[/color]";
			UpdateAdvisorSeekState( null, -1, -1 );
			return;
		}

		string file = selected.GetMeta( "dbg_anim_file" ).AsString();
		string kind = AnimationDebugInfo.GetKind( selected );
		string status = AnimationDebugInfo.GetStatus( selected );
		int frames = AnimationDebugInfo.GetFrames( selected );
		int frameMs = AnimationDebugInfo.GetFrameDurationMs( selected );
		int cycleMs = AnimationDebugInfo.GetCycleDurationMs( selected );
		int currentFrame = AnimationDebugInfo.GetCurrentFrame( selected );
		string error = AnimationDebugInfo.GetError( selected );
		string baseRef = AnimationDebugInfo.GetBaseReference( selected );
		string meshSummary = AnimationDebugInfo.GetAffectedMeshSummary( selected );
		bool canControl = _loader.CanControlAnimation( selected );
		bool isPlaying = canControl && _loader.IsAnimationPlaying( selected );

		var sb = new StringBuilder();
		sb.AppendLine( $"[color=#ffd777][b]{AnimationDebugInfo.GetDisplayName( selected )}[/b][/color]" );
		sb.AppendLine( $"Kind: [color=#88ccff]{kind}[/color]" );
		sb.AppendLine( $"Status: [color={GetAnimationStatusColor( status )}]{status}[/color]" );
		sb.AppendLine( $"Playing: {( isPlaying ? "yes" : "no" )}" );
		sb.AppendLine( $"Controllable: {( canControl ? "yes" : "no" )}" );
		sb.AppendLine( $"Current frame: {currentFrame}" );
		sb.AppendLine( $"Frame count: {frames}" );
		sb.AppendLine( $"Frame time: {( frameMs > 0 ? $"{frameMs} ms" : "?" )}" );
		sb.AppendLine( $"Cycle duration: {( cycleMs > 0 ? $"{cycleMs} ms" : "?" )}" );
		if ( !string.IsNullOrWhiteSpace( baseRef ) )
			sb.AppendLine( $"Base reference: {baseRef}" );
		if ( !string.IsNullOrWhiteSpace( meshSummary ) )
			sb.AppendLine( $"Affected source meshes: {meshSummary}" );
		sb.AppendLine( $"File: {file}" );
		if ( !string.IsNullOrWhiteSpace( error ) )
		{
			sb.AppendLine();
			sb.AppendLine( $"[color=#cc8866][b]Error[/b][/color]" );
			sb.AppendLine( error );
		}

		_advisorDetailLabel.Text = sb.ToString();
		UpdateAdvisorSeekState( selected, currentFrame, frames );
	}

	private void UpdateAdvisorActionState( Node? selected )
	{
		bool hasRoot = _advisorPreviewNode != null && GodotObject.IsInstanceValid( _advisorPreviewNode );
		bool hasAnimations = hasRoot && _loader.HasAnimationsUnder( _advisorPreviewNode! );
		if ( _advisorPlayAllButton != null )
			_advisorPlayAllButton.Disabled = !hasAnimations;
		if ( _advisorStopAllButton != null )
			_advisorStopAllButton.Disabled = !hasAnimations;

		bool canControl = selected != null && GodotObject.IsInstanceValid( selected ) && _loader.CanControlAnimation( selected );
		if ( _advisorPlaySelectedButton != null )
			_advisorPlaySelectedButton.Disabled = !canControl;
		if ( _advisorStopSelectedButton != null )
			_advisorStopSelectedButton.Disabled = !canControl;
	}

	private void UpdateAdvisorSeekState( Node? selected, int currentFrame, int frames )
	{
		bool canSeek = selected != null && AnimationDebugInfo.IsSeekable( selected ) && frames > 1;
		if ( _advisorSeekSlider != null )
		{
			_advisorSeekSlider.Editable = canSeek;
			_advisorSeekSlider.Modulate = canSeek ? Colors.White : new Color( 0.55f, 0.55f, 0.55f );
			_advisorUpdatingSeekSlider = true;
			_advisorSeekSlider.Value = canSeek ? ( currentFrame / (double)( frames - 1 ) ) * 100.0 : 0.0;
			_advisorUpdatingSeekSlider = false;
		}

		if ( _advisorSeekLabel != null )
			_advisorSeekLabel.Text = canSeek
				? $"Seek: frame {Mathf.Clamp( currentFrame, 0, frames - 1 ) + 1}/{frames}"
				: "Seek: not available for this animation";
	}

	private Node? GetSelectedAdvisorAnimationNode()
	{
		if ( _advisorAnimList == null )
			return null;

		var selected = _advisorAnimList.GetSelectedItems();
		if ( selected.Length == 0 )
			return null;

		int index = selected[0];
		if ( index < 0 || index >= _advisorAnimationNodes.Count )
			return null;

		var node = _advisorAnimationNodes[index];
		return GodotObject.IsInstanceValid( node ) ? node : null;
	}

	private static int CountDescendants<T>( Node root ) where T : Node
	{
		if ( !GodotObject.IsInstanceValid( root ) )
			return 0;

		int count = 0;
		foreach ( var child in root.GetChildren() )
		{
			if ( child is T )
				count++;
			if ( child is Node childNode )
				count += CountDescendants<T>( childNode );
		}
		return count;
	}

	private static bool TryGetCombinedBounds( Node root, out Aabb bounds )
	{
		bool hasAny = false;
		Vector3 min = default;
		Vector3 max = default;

		void IncludePoint( Vector3 point )
		{
			if ( !hasAny )
			{
				min = point;
				max = point;
				hasAny = true;
				return;
			}

			min = new Vector3(
				Mathf.Min( min.X, point.X ),
				Mathf.Min( min.Y, point.Y ),
				Mathf.Min( min.Z, point.Z ) );
			max = new Vector3(
				Mathf.Max( max.X, point.X ),
				Mathf.Max( max.Y, point.Y ),
				Mathf.Max( max.Z, point.Z ) );
		}

		foreach ( var mesh in EnumerateMeshes( root ) )
		{
			var aabb = mesh.GetAabb();
			if ( aabb.Size.LengthSquared() <= 0.0001f )
				continue;

			foreach ( var point in GetAabbCorners( aabb ) )
				IncludePoint( mesh.GlobalTransform * point );
		}

		if ( !hasAny )
		{
			bounds = default;
			return false;
		}

		bounds = new Aabb( min, max - min );
		return true;
	}

	private static IEnumerable<MeshInstance3D> EnumerateMeshes( Node root )
	{
		foreach ( var child in root.GetChildren() )
		{
			if ( child is MeshInstance3D mesh )
				yield return mesh;

			if ( child is Node childNode )
			{
				foreach ( var nested in EnumerateMeshes( childNode ) )
					yield return nested;
			}
		}
	}

	private static IEnumerable<Vector3> GetAabbCorners( Aabb aabb )
	{
		var p = aabb.Position;
		var s = aabb.Size;
		yield return p;
		yield return p + new Vector3( s.X, 0f, 0f );
		yield return p + new Vector3( 0f, s.Y, 0f );
		yield return p + new Vector3( 0f, 0f, s.Z );
		yield return p + new Vector3( s.X, s.Y, 0f );
		yield return p + new Vector3( s.X, 0f, s.Z );
		yield return p + new Vector3( 0f, s.Y, s.Z );
		yield return p + s;
	}
}
