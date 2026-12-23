using Godot;
using System.Collections.Generic;
using System.Text;

public partial class AnimationDebugWindow : Window
{
	private ILevelAnimationService _animations = null!;
	private Node3D? _targetNode;
	private Label? _targetLabel;
	private Label? _summaryLabel;
	private ItemList? _animationList;
	private RichTextLabel? _detailLabel;
	private Button? _playSelectedButton;
	private Button? _stopSelectedButton;
	private Button? _playAllButton;
	private Button? _stopAllButton;
	private Button? _triggerObstacleButton;
	private HSlider? _seekSlider;
	private Label? _seekLabel;
	private bool _updatingSeekSlider;
	private readonly List<Node> _animationNodes = new();

	public void Init( ILevelAnimationService animations )
	{
		_animations = animations;
		Name = "AnimationDebugWindow";
		Title = "Animation Debug";
		MinSize = new Vector2I( 760, 500 );
		Size = new Vector2I( 900, 620 );
		Visible = false;
		Unresizable = false;
		WrapControls = true;
		Exclusive = false;
		CloseRequested += () => Hide();
		BuildUi();
		SetProcess( true );
	}

	public void OpenForTarget( Node3D target )
	{
		_targetNode = target;
		RefreshAnimations( selectFirst: true );
		Visible = true;
		GrabFocus();
	}

	public override void _Process( double delta )
	{
		if ( !Visible )
			return;

		if ( _targetNode == null || !GodotObject.IsInstanceValid( _targetNode ) )
		{
			if ( _summaryLabel != null )
				_summaryLabel.Text = "Target object is no longer valid.";
			if ( _detailLabel != null )
				_detailLabel.Text = "[color=#cc8866]The selected object was removed or the level reloaded.[/color]";
			UpdateActionState( null );
			return;
		}

		UpdateSelectionDetails();
	}

	private void BuildUi()
	{
		var root = new MarginContainer();
		root.SetAnchorsAndOffsetsPreset( Control.LayoutPreset.FullRect );
		root.AddThemeConstantOverride( "margin_left", 12 );
		root.AddThemeConstantOverride( "margin_right", 12 );
		root.AddThemeConstantOverride( "margin_top", 12 );
		root.AddThemeConstantOverride( "margin_bottom", 12 );
		AddChild( root );

		var vbox = new VBoxContainer();
		root.AddChild( vbox );

		_targetLabel = new Label
		{
			Text = "Target: —",
		};
		_targetLabel.AddThemeColorOverride( "font_color", new Color( 1.0f, 0.92f, 0.52f ) );
		_targetLabel.AddThemeFontSizeOverride( "font_size", 15 );
		vbox.AddChild( _targetLabel );

		_summaryLabel = new Label
		{
			Text = "No object selected.",
		};
		_summaryLabel.AddThemeColorOverride( "font_color", new Color( 0.75f, 0.82f, 0.95f ) );
		_summaryLabel.AddThemeFontSizeOverride( "font_size", 11 );
		vbox.AddChild( _summaryLabel );

		var toolbar = new HBoxContainer();
		toolbar.AddThemeConstantOverride( "separation", 6 );
		vbox.AddChild( toolbar );

		_playAllButton = new Button { Text = "Play All" };
		_playAllButton.Pressed += () =>
		{
			if ( _targetNode != null && GodotObject.IsInstanceValid( _targetNode ) )
			{
				_animations.SetAnimationsPlayingUnder( _targetNode, true );
				UpdateSelectionDetails();
			}
		};
		toolbar.AddChild( _playAllButton );

		_stopAllButton = new Button { Text = "Stop All" };
		_stopAllButton.Pressed += () =>
		{
			if ( _targetNode != null && GodotObject.IsInstanceValid( _targetNode ) )
			{
				_animations.SetAnimationsPlayingUnder( _targetNode, false );
				UpdateSelectionDetails();
			}
		};
		toolbar.AddChild( _stopAllButton );

		_triggerObstacleButton = new Button { Text = "Trigger obstacle" };
		_triggerObstacleButton.Pressed += TriggerObstacleFromWindow;
		toolbar.AddChild( _triggerObstacleButton );

		var refreshButton = new Button { Text = "Refresh" };
		refreshButton.Pressed += () => RefreshAnimations( selectFirst: false );
		toolbar.AddChild( refreshButton );

		var toolbarSpacer = new Control
		{
			SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
		};
		toolbar.AddChild( toolbarSpacer );

		var closeButton = new Button { Text = "Close" };
		closeButton.Pressed += Hide;
		toolbar.AddChild( closeButton );

		var body = new HBoxContainer();
		body.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
		body.AddThemeConstantOverride( "separation", 10 );
		vbox.AddChild( body );

		var listPanel = new VBoxContainer
		{
			CustomMinimumSize = new Vector2( 300, 0 ),
			SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin,
			SizeFlagsVertical = Control.SizeFlags.ExpandFill,
		};
		body.AddChild( listPanel );

		var listHeader = new Label { Text = "Animations" };
		listHeader.AddThemeColorOverride( "font_color", new Color( 0.58f, 0.88f, 1.0f ) );
		listPanel.AddChild( listHeader );

		var listScroll = new ScrollContainer
		{
			SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
			SizeFlagsVertical = Control.SizeFlags.ExpandFill,
			HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
		};
		listPanel.AddChild( listScroll );

		_animationList = new ItemList
		{
			SelectMode = ItemList.SelectModeEnum.Single,
			SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
			SizeFlagsVertical = Control.SizeFlags.ExpandFill,
		};
		_animationList.AddThemeColorOverride( "font_color", new Color( 0.92f, 0.94f, 0.98f ) );
		_animationList.AddThemeColorOverride( "font_hovered_color", new Color( 1.0f, 0.98f, 0.88f ) );
		_animationList.AddThemeColorOverride( "font_selected_color", new Color( 0.14f, 0.16f, 0.20f ) );
		_animationList.AddThemeColorOverride( "font_hovered_selected_color", new Color( 0.08f, 0.1f, 0.14f ) );
		_animationList.AddThemeColorOverride( "guide_color", new Color( 0.34f, 0.38f, 0.45f ) );
		_animationList.AutoHeight = false;
		_animationList.ItemSelected += OnAnimationSelected;
		listScroll.AddChild( _animationList );

		var detailPanel = new VBoxContainer
		{
			SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
			SizeFlagsVertical = Control.SizeFlags.ExpandFill,
		};
		body.AddChild( detailPanel );

		var detailHeader = new Label { Text = "Details" };
		detailHeader.AddThemeColorOverride( "font_color", new Color( 0.58f, 0.88f, 1.0f ) );
		detailPanel.AddChild( detailHeader );

		var selectedToolbar = new HBoxContainer();
		selectedToolbar.AddThemeConstantOverride( "separation", 6 );
		detailPanel.AddChild( selectedToolbar );

		_playSelectedButton = new Button { Text = "Play Selected" };
		_playSelectedButton.Pressed += () =>
		{
			var selected = GetSelectedAnimationNode();
			if ( selected != null )
			{
				_animations.PlayAnimation( selected );
				UpdateSelectionDetails();
			}
		};
		selectedToolbar.AddChild( _playSelectedButton );

		_stopSelectedButton = new Button { Text = "Stop Selected" };
		_stopSelectedButton.Pressed += () =>
		{
			var selected = GetSelectedAnimationNode();
			if ( selected != null )
			{
				_animations.StopAnimation( selected );
				UpdateSelectionDetails();
			}
		};
		selectedToolbar.AddChild( _stopSelectedButton );

		_seekLabel = new Label { Text = "Seek: —" };
		_seekLabel.AddThemeColorOverride( "font_color", new Color( 0.72f, 0.8f, 0.92f ) );
		detailPanel.AddChild( _seekLabel );

		_seekSlider = new HSlider
		{
			MinValue = 0,
			MaxValue = 100,
			Step = 1,
			SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
		};
		_seekSlider.ValueChanged += OnSeekChanged;
		detailPanel.AddChild( _seekSlider );

		var detailScroll = new ScrollContainer
		{
			SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
			SizeFlagsVertical = Control.SizeFlags.ExpandFill,
			HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
		};
		detailPanel.AddChild( detailScroll );

		_detailLabel = new RichTextLabel
		{
			BbcodeEnabled = true,
			FitContent = true,
			SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
		};
		_detailLabel.AddThemeFontSizeOverride( "normal_font_size", 11 );
		detailScroll.AddChild( _detailLabel );
	}

	private void RefreshAnimations( bool selectFirst )
	{
		Node? previouslySelected = GetSelectedAnimationNode();
		_animationNodes.Clear();
		_animationList?.Clear();

		if ( _targetNode == null || !GodotObject.IsInstanceValid( _targetNode ) )
		{
			if ( _targetLabel != null )
				_targetLabel.Text = "Target: —";
			if ( _summaryLabel != null )
				_summaryLabel.Text = "No valid object selected.";
			if ( _detailLabel != null )
				_detailLabel.Text = "[color=#999999]Right-click an object and choose [DEBUG] Animations to inspect it here.[/color]";
			UpdateActionState( null );
			return;
		}

		if ( _targetLabel != null )
			_targetLabel.Text = $"Target: {_targetNode.Name}";

		_animationNodes.AddRange( AnimationDebugInfo.GetAnimationNodes( _targetNode ) );
		if ( _summaryLabel != null )
		{
			bool anyPlaying = _animations.AreAnyAnimationsPlayingUnder( _targetNode );
			int playingCount = _animationNodes.Count( anim => _animations.CanControlAnimation( anim ) && _animations.IsAnimationPlaying( anim ) );
			_summaryLabel.Text = $"{_animationNodes.Count} animation node(s) found  |  playing: {playingCount}";
		}

		if ( _animationList != null )
		{
			foreach ( var anim in _animationNodes )
			{
				bool isPlaying = _animations.CanControlAnimation( anim ) && _animations.IsAnimationPlaying( anim );
				_animationList.AddItem( AnimationDebugInfo.BuildListLabel( anim, isPlaying ) );
			}

			if ( _animationNodes.Count > 0 )
			{
				int selectedIndex = 0;
				if ( !selectFirst && previouslySelected != null )
				{
					int preservedIndex = _animationNodes.IndexOf( previouslySelected );
					if ( preservedIndex >= 0 )
						selectedIndex = preservedIndex;
				}

				if ( selectFirst )
				{
					int playingIndex = _animationNodes.FindIndex( anim => _animations.CanControlAnimation( anim ) && _animations.IsAnimationPlaying( anim ) );
					if ( playingIndex >= 0 )
						selectedIndex = playingIndex;
				}

				selectedIndex = Mathf.Clamp( selectedIndex, 0, _animationNodes.Count - 1 );
				_animationList.Select( selectedIndex );
			}
		}

		UpdateSelectionDetails();
	}

	private void OnAnimationSelected( long index )
	{
		UpdateSelectionDetails();
	}

	private void OnSeekChanged( double value )
	{
		if ( _updatingSeekSlider )
			return;

		var selected = GetSelectedAnimationNode();
		if ( selected == null || !AnimationDebugInfo.IsSeekable( selected ) )
			return;

		_animations.SeekAnimation( selected, (float)( value / 100.0 ) );
		UpdateSelectionDetails();
	}

	private void TriggerObstacleFromWindow()
	{
		if ( _targetNode == null || !GodotObject.IsInstanceValid( _targetNode ) )
			return;

		var controller = _targetNode.GetNodeOrNull<ObstacleController>( "ObstacleController" );
		if ( controller != null )
		{
			controller.Reset();
			controller.ParkOpen = false;
			controller.ParkOpen = true;
		}
		else
		{
			_animations.TriggerObstacleAnimation( _targetNode );
		}

		UpdateSelectionDetails();
	}

	private void UpdateSelectionDetails()
	{
		var selected = GetSelectedAnimationNode();
		RefreshAnimationListState( selected );
		UpdateActionState( selected );

		if ( _detailLabel == null )
			return;

		if ( selected == null )
		{
			_detailLabel.Text = _animationNodes.Count == 0
				? "[color=#999999]This object has no animation metadata under it.[/color]"
				: "[color=#999999]Select an animation on the left to inspect it.[/color]";
			return;
		}

		string file = selected.GetMeta( "dbg_anim_file" ).AsString();
		string kind = AnimationDebugInfo.GetKindLabel( selected );
		string family = AnimationDebugInfo.GetFamilyDisplay( selected );
		string status = AnimationDebugInfo.GetStatus( selected );
		int frames = AnimationDebugInfo.GetFrames( selected );
		int frameMs = AnimationDebugInfo.GetFrameDurationMs( selected );
		int cycleMs = AnimationDebugInfo.GetCycleDurationMs( selected );
		int currentFrame = AnimationDebugInfo.GetCurrentFrame( selected );
		string error = AnimationDebugInfo.GetError( selected );
		string baseRef = AnimationDebugInfo.GetBaseReference( selected );
		string surfaceSummary = AnimationDebugInfo.GetAffectedSurfaceSummary( selected );
		string meshSummary = AnimationDebugInfo.GetAffectedMeshSummary( selected );
		bool canControl = _animations.CanControlAnimation( selected );
		bool isPlaying = canControl && _animations.IsAnimationPlaying( selected );

		var sb = new StringBuilder();
		sb.AppendLine( $"[color=#ffd777][b]{AnimationDebugInfo.GetDisplayName( selected )}[/b][/color]" );
		sb.AppendLine( $"Kind: [color=#88ccff]{kind}[/color]" );
		if ( !string.IsNullOrWhiteSpace( family ) )
			sb.AppendLine( $"Family: [color=#b9d98d]{family}[/color]" );
		sb.AppendLine( $"Status: [color={GetStatusColor( status )}]{status}[/color]" );
		sb.AppendLine( $"Playing: {( isPlaying ? "yes" : "no" )}" );
		sb.AppendLine( $"Controllable: {( canControl ? "yes" : "no" )}" );
		sb.AppendLine( $"Current frame: {currentFrame}" );
		sb.AppendLine( $"Frame count: {frames}" );
		sb.AppendLine( $"Frame time: {( frameMs > 0 ? $"{frameMs} ms" : "?" )}" );
		sb.AppendLine( $"Cycle duration: {( cycleMs > 0 ? $"{cycleMs} ms" : "?" )}" );
		if ( !string.IsNullOrWhiteSpace( baseRef ) )
			sb.AppendLine( $"Base reference: {baseRef}" );
		if ( !string.IsNullOrWhiteSpace( surfaceSummary ) )
			sb.AppendLine( $"Affected surfaces: {surfaceSummary}" );
		if ( !string.IsNullOrWhiteSpace( meshSummary ) )
			sb.AppendLine( $"Affected source meshes: {meshSummary}" );
		sb.AppendLine( $"Metadata node: {selected.Name}" );
		sb.AppendLine( $"File: {file}" );
		if ( !string.IsNullOrWhiteSpace( error ) )
		{
			sb.AppendLine();
			sb.AppendLine( $"[color=#cc8866][b]Error[/b][/color]" );
			sb.AppendLine( error );
		}

		_detailLabel.Text = sb.ToString();
		UpdateSeekState( selected, currentFrame, frames );
	}

	private void RefreshAnimationListState( Node? selected )
	{
		if ( _animationList == null )
			return;

		for ( int i = 0; i < _animationNodes.Count; i++ )
		{
			var anim = _animationNodes[i];
			bool isPlaying = _animations.CanControlAnimation( anim ) && _animations.IsAnimationPlaying( anim );
			_animationList.SetItemText( i, AnimationDebugInfo.BuildListLabel( anim, isPlaying ) );
			if ( anim == selected )
				_animationList.Select( i );
		}
	}

	private void UpdateActionState( Node? selected )
	{
		bool hasTarget = _targetNode != null && GodotObject.IsInstanceValid( _targetNode );
		bool hasAnimations = hasTarget && _animations.HasAnimationsUnder( _targetNode! );
		bool canTriggerObstacle = IsObstacleTarget( _targetNode );
		if ( _playAllButton != null )
			_playAllButton.Disabled = !hasAnimations;
		if ( _stopAllButton != null )
			_stopAllButton.Disabled = !hasAnimations;
		if ( _triggerObstacleButton != null )
			_triggerObstacleButton.Disabled = !canTriggerObstacle;

		bool canControl = selected != null && _animations.CanControlAnimation( selected );
		if ( _playSelectedButton != null )
			_playSelectedButton.Disabled = !canControl;
		if ( _stopSelectedButton != null )
			_stopSelectedButton.Disabled = !canControl;

		if ( selected == null )
		{
			UpdateSeekState( null, -1, -1 );
		}
	}

	private void UpdateSeekState( Node? selected, int currentFrame, int frames )
	{
		bool canSeek = selected != null && AnimationDebugInfo.IsSeekable( selected ) && frames > 1;
		if ( _seekSlider != null )
		{
			_seekSlider.Editable = canSeek;
			_seekSlider.Modulate = canSeek ? Colors.White : new Color( 0.55f, 0.55f, 0.55f );
			_updatingSeekSlider = true;
			_seekSlider.Value = canSeek ? ( currentFrame / (double)( frames - 1 ) ) * 100.0 : 0.0;
			_updatingSeekSlider = false;
		}

		if ( _seekLabel != null )
			_seekLabel.Text = canSeek
				? $"Seek: frame {Mathf.Clamp( currentFrame, 0, frames - 1 ) + 1}/{frames}"
				: "Seek: not available for this animation";
	}

	private Node? GetSelectedAnimationNode()
	{
		if ( _animationList == null )
			return null;

		var selected = _animationList.GetSelectedItems();
		if ( selected.Length == 0 )
			return null;

		int index = selected[0];
		if ( index < 0 || index >= _animationNodes.Count )
			return null;

		return _animationNodes[index];
	}

	private static string GetStatusColor( string status ) => status switch
	{
		"bound" => "#88cc66",
		"disabled" => "#ccaa55",
		"skipped-existing" => "#ffaa55",
		"bind-failed" => "#ff7777",
		"unresolved" => "#ff6666",
		_ => "#aaaaaa",
	};

	private static bool IsObstacleTarget( Node? node )
		=> node != null
		&& node.HasMeta( "dbg_is_obstacle" )
		&& (bool)node.GetMeta( "dbg_is_obstacle" );
}
