using Godot;
using System;

/// <summary>
/// Research Lab dialog — 1:1 reconstruction from Game.exe.
///
/// Layout source: binary blob DAT_009c2c24 decoded via Ghidra read_memory.
/// Virtual coordinate space: 2048×1536. Design pixels = virtual ÷ 2.
///
/// Widget positions (virtual → design pixels):
///   0x4650  !window   (203,68)→(2021,1288)  panel: Left=102, Top=34, Right=-14, Bottom=-124
///   0x4651  help btn  (1880,73)→(1963,156)
///   0x4663  close btn (1786,73)→(1870,156)
///   0x4658  title     (300,78)→(1372,157)
///   0x4653  slot0 container  (263,203)→(1656,641)   — left 76% of window width
///   0x4655  slot0 header     (285,231)→(1585,311)
///   0x4654  slot0 !frame     (279,324)→(1177,624)
///   0x4657  slot0 "Start New Project" btn  (1191,374)→(1633,457) — right of frame
///   0x4656  slot0 "Edit Project" btn       (1191,482)→(1633,565) — right of frame
///   0x465b  slot1 container  (263,666)→(1656,1104)  — same x, below slot0
///   0x465d  slot1 header     (292,694)→(1579,774)
///   0x465c  slot1 !frame     (279,787)→(1177,1087)
///   0x465f  slot1 "Cancel Project" btn (1191,837)→(1633,920)  — right of frame
///   0x465e  slot1 "Edit Project" btn   (1191,944)→(1633,1028) — right of frame
///   0x4659  work-rate slider (1779,201)→(1881,817) — right column, VERTICAL, spans both slots
///   0x465a  work-rate bar    (1727,817)→(1932,1022)
///   0x4660  optional btn     (1684,1022)→(1975,1107)
///   0x4661  bottom action container (722,1128)→(1197,1242)
///   0x4662  bottom action btn       (739,1143)→(1181,1227)
///
/// Entry:   ResearchScreen_Open  0x00575570
/// Handler: FUN_00575ca0 / FUN_005725a0
/// Update:  thunk_FUN_00576220 (called on open + slider events)
///
/// UIText assignments confirmed from ResearchScreen_Open disassembly:
///   0x11d=285 → 0x4658 title          "Research Lab"
///   0x122=290 → 0x4657 + 0x4662 btns  "Start New Project"
///   0x11e=286 → 0x4656 edit slot0     "Edit Project"
///   0x120=288 → 0x465f cancel slot1   "Cancel Project"
///   0x11f=287 → 0x465e edit slot1     "Edit Project"
///   0x126=294 → 0x4660 optional btn   "Work rate"
///
/// Slot 0 has no dedicated Cancel button in the layout blob.
/// The bottom action area (0x4661/0x4662) is a secondary "Start New Project".
/// </summary>
public sealed partial class IncResearchLabDialog : Control
{
	private const int SlotCount = 2;

	// ── Root panel ────────────────────────────────────────────────────────────────
	private Control     _panel                = null!;
	private SubViewport _windowViewport       = null!;
	private Camera3D    _windowBackdropCamera = null!;
	private Node3D      _windowBackdropNode   = null!;

	// ── Per-slot controls ─────────────────────────────────────────────────────────
	private Label[]         _slotNoProjectLabel = new Label[SlotCount];
	private Label[]         _slotNameLabel      = new Label[SlotCount];
	private Label[]         _progressLabel      = new Label[SlotCount];
	private Label[]         _workRateInfoLabel  = new Label[SlotCount];
	private IncMd2Button[] _editBtn            = new IncMd2Button[SlotCount];
	private IncMd2Button?  _startNewShortcut;   // 0x4657: shown in slot 0 when empty
	private IncMd2Button?  _cancelBtn1;         // 0x465f: shown in slot 1 when active
	private Control[]       _frameControl       = new Control[SlotCount];
	private SubViewport[]   _frameViewport      = new SubViewport[SlotCount];
	private Camera3D[]      _frameCamera        = new Camera3D[SlotCount];
	private Node3D[]        _frameNode          = new Node3D[SlotCount];

	// ── Right column (work-rate, widgets 0x4659/0x465a/0x4660) ───────────────────
	private VSlider        _workRateSlider     = null!;
	private Label          _workRateValueLabel = null!;
	private IncMd2Button? _workRateBtn;

	// ── Bottom action (widgets 0x4661/0x4662) ─────────────────────────────────────
	private IncMd2Button _startNewBtn = null!;

	// ── Wiring ────────────────────────────────────────────────────────────────────
	private LevelLoader _loader      = null!;
	private GameUiScale _scale;
	private Action      _closeAction = null!;

	// ── Stub data model ───────────────────────────────────────────────────────────
	public Func<int, string>? GetProjectName;
	public Func<int, int>?    GetProjectProgress;
	public Func<int, string>? GetProjectStatus;
	public Func<int>?         GetWorkRate;
	public Action<int>?       OnEditProject;
	public Action<int>?       OnCancelProject;
	public Action?            OnStartNewProject;

	// ─────────────────────────────────────────────────────────────────────────────
	// Init
	// ─────────────────────────────────────────────────────────────────────────────

	public void Init( LevelLoader loader, GameUiScale scale )
	{
		_loader      = loader;
		_scale       = scale;
		_closeAction = CloseDialog;

		MouseFilter = MouseFilterEnum.Ignore;
		SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );
		Build();
	}

	// ─────────────────────────────────────────────────────────────────────────────
	// Open / Close
	// ─────────────────────────────────────────────────────────────────────────────

	public void Open()
	{
		if ( !_panel.Visible )
			UiWindowStack.Push( _closeAction );

		_panel.Visible = true;
		RefreshState();
	}

	public void CloseDialog()
	{
		UiWindowStack.Remove( _closeAction );
		_panel.Visible = false;
	}

	public override void _Process( double delta )
	{
		if ( _panel.Visible )
			RefreshState();
	}

	// ─────────────────────────────────────────────────────────────────────────────
	// Build
	// ─────────────────────────────────────────────────────────────────────────────

	private void Build()
	{
		// Widget 0x4650 — !window panel.
		// Virtual (203,68)→(2021,1288); ÷2 → design Left=102, Top=34, Right=-14, Bottom=-124.
		_panel = new Control { Visible = false, ClipContents = true };
		_panel.SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );
		_panel.OffsetLeft   =  _scale.I( 102 );
		_panel.OffsetTop    =  _scale.I(  34 );
		_panel.OffsetRight  = -_scale.I(  14 );
		_panel.OffsetBottom = -_scale.I( 124 );
		AddChild( _panel );

		// Fallback solid background (transparent MD2 is invisible before framing).
		var bg = new Panel();
		bg.SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );
		bg.AddThemeStyleboxOverride( "panel", new StyleBoxFlat
		{
			BgColor                 = new Color( 0.22f, 0.36f, 0.58f ),
			CornerRadiusTopLeft     = _scale.I( 8 ),
			CornerRadiusTopRight    = _scale.I( 8 ),
			CornerRadiusBottomLeft  = _scale.I( 8 ),
			CornerRadiusBottomRight = _scale.I( 8 ),
		} );
		_panel.AddChild( bg );

		// !window.MD2 backdrop.
		var windowNode = _loader.BuildUiWindowPreviewNode();
		( _windowViewport, _windowBackdropCamera ) =
			UiViewportHelper.AddMd2Backdrop( _panel, windowNode );
		_windowBackdropNode = windowNode;
		CallDeferred( nameof( SyncWindowViewport ) );

		// Content padding.
		var padding = new MarginContainer();
		padding.SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );
		padding.AddThemeConstantOverride( "margin_left",   _scale.I( 12 ) );
		padding.AddThemeConstantOverride( "margin_top",    _scale.I(  8 ) );
		padding.AddThemeConstantOverride( "margin_right",  _scale.I( 12 ) );
		padding.AddThemeConstantOverride( "margin_bottom", _scale.I(  8 ) );
		_panel.AddChild( padding );

		var outer = new VBoxContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical   = SizeFlags.ExpandFill,
		};
		outer.AddThemeConstantOverride( "separation", _scale.I( 6 ) );
		padding.AddChild( outer );

		BuildTitleRow( outer );
		BuildBody( outer );
	}

	// ── Title row (0x4658 label, 0x4651 help, 0x4663 close) ──────────────────────

	private void BuildTitleRow( VBoxContainer outer )
	{
		var row = new HBoxContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			CustomMinimumSize   = new Vector2( 0, _scale.I( 40 ) ),
		};
		row.AddThemeConstantOverride( "separation", _scale.I( 8 ) );
		outer.AddChild( row );

		var title = new Label
		{
			Text                = UiText.Get( UiString.ResearchLab ).Replace( '\n', ' ' ),
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			VerticalAlignment   = VerticalAlignment.Center,
		};
		title.AddThemeFontSizeOverride( "font_size", _scale.I( 20 ) );
		title.AddThemeColorOverride( "font_color", Colors.White );
		row.AddChild( title );

		var helpBtn = IncButton.Create( _loader, "help", _scale.V( 32, 32 ), "Help" );
		helpBtn.Disabled = true;
		row.AddChild( helpBtn );

		var closeBtn = IncButton.Create( _loader, "close", _scale.V( 32, 32 ), "Close" );
		closeBtn.Pressed += CloseDialog;
		row.AddChild( closeBtn );
	}

	// ── Body: left content (76%) + right column (24%) ────────────────────────────

	private void BuildBody( VBoxContainer outer )
	{
		var body = new HBoxContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical   = SizeFlags.ExpandFill,
		};
		body.AddThemeConstantOverride( "separation", _scale.I( 8 ) );
		outer.AddChild( body );

		BuildLeftContent( body );
		BuildRightColumn( body );
	}

	// ── Left content: slot 0, slot 1, bottom action ───────────────────────────────

	private void BuildLeftContent( HBoxContainer body )
	{
		var left = new VBoxContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical   = SizeFlags.ExpandFill,
		};
		left.AddThemeConstantOverride( "separation", _scale.I( 6 ) );
		body.AddChild( left );

		left.AddChild( BuildProjectSlot( 0 ) );
		left.AddChild( BuildProjectSlot( 1 ) );
		left.AddChild( BuildBottomAction() );
	}

	// ── Right column: work-rate slider (0x4659) + value (0x465a) + opt btn (0x4660) ──

	private void BuildRightColumn( HBoxContainer body )
	{
		// Width derived from virtual: 2021-1656=365 → design 183px.
		var col = new VBoxContainer
		{
			SizeFlagsHorizontal = SizeFlags.ShrinkEnd,
			SizeFlagsVertical   = SizeFlags.ExpandFill,
			CustomMinimumSize   = new Vector2( _scale.F( 92 ), 0 ),
		};
		col.AddThemeConstantOverride( "separation", _scale.I( 4 ) );
		body.AddChild( col );

		var workLbl = new Label
		{
			Text                = UiText.Get( UiString.ResearchWorkRate ).Replace( '\n', ' ' ),
			HorizontalAlignment = HorizontalAlignment.Center,
		};
		workLbl.AddThemeColorOverride( "font_color", Colors.White );
		workLbl.AddThemeFontSizeOverride( "font_size", _scale.I( 12 ) );
		col.AddChild( workLbl );

		// Widget 0x4659 — vertical slider, spans full height of both project slots.
		// Virtual height: 817-201=616 → design 308px.
		_workRateSlider = new VSlider
		{
			MinValue            = 0,
			MaxValue            = 100,
			Step                = 1,
			Value               = 50,
			SizeFlagsVertical   = SizeFlags.ExpandFill,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			CustomMinimumSize   = new Vector2( 0, _scale.I( 80 ) ),
		};
		_workRateSlider.ValueChanged += OnWorkRateChanged;
		col.AddChild( _workRateSlider );

		// Widget 0x465a — work-rate value label.
		_workRateValueLabel = new Label
		{
			Text                = "50%",
			HorizontalAlignment = HorizontalAlignment.Center,
		};
		_workRateValueLabel.AddThemeColorOverride( "font_color", Colors.White );
		_workRateValueLabel.AddThemeFontSizeOverride( "font_size", _scale.I( 12 ) );
		col.AddChild( _workRateValueLabel );

		// Widget 0x4660 — optional "Work rate" button; hidden until a project is active.
		_workRateBtn = IncButton.Create( _loader, "okay", _scale.V( 32, 32 ),
			UiText.Get( UiString.ResearchWorkRate ).Replace( '\n', ' ' ) );
		_workRateBtn.Visible = false;
		col.AddChild( _workRateBtn );
	}

	// ── Project slot (0x4653 / 0x465b) ───────────────────────────────────────────

	/// <summary>
	/// Each slot: header strip (0x4655/0x465d) + HBox of !frame (64%) + button col (36%).
	///
	/// Slot 0 buttons (0x4657 Start-New, 0x4656 Edit):
	///   Virtual: Start (1191,374)→(1633,457) — top of button column
	///            Edit  (1191,482)→(1633,565) — below Start
	///
	/// Slot 1 buttons (0x465f Cancel, 0x465e Edit):
	///   Virtual: Cancel (1191,837)→(1633,920)
	///            Edit   (1191,944)→(1633,1028)
	/// </summary>
	private Control BuildProjectSlot( int slot )
	{
		var outer = new VBoxContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical   = SizeFlags.ExpandFill,
		};
		outer.AddThemeConstantOverride( "separation", _scale.I( 4 ) );

		// Header strip (0x4655 / 0x465d) — project name or "No Project".
		var header = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		outer.AddChild( header );

		var noProjectLbl = new Label
		{
			Text                = UiText.Get( UiString.ResearchNoProject ).Replace( '\n', ' ' ),
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			HorizontalAlignment = HorizontalAlignment.Center,
		};
		noProjectLbl.AddThemeColorOverride( "font_color", Colors.White );
		noProjectLbl.AddThemeFontSizeOverride( "font_size", _scale.I( 13 ) );
		header.AddChild( noProjectLbl );
		_slotNoProjectLabel[slot] = noProjectLbl;

		var nameLbl = new Label
		{
			Text                = "",
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			HorizontalAlignment = HorizontalAlignment.Center,
			Visible             = false,
		};
		nameLbl.AddThemeColorOverride( "font_color", Colors.White );
		nameLbl.AddThemeFontSizeOverride( "font_size", _scale.I( 13 ) );
		header.AddChild( nameLbl );
		_slotNameLabel[slot] = nameLbl;

		// Slot body: !frame (64%) + button column (36%).
		// Frame width ratio derived from virtual: frame 898px / slot 1393px ≈ 0.645.
		var body = new HBoxContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical   = SizeFlags.ExpandFill,
		};
		body.AddThemeConstantOverride( "separation", _scale.I( 6 ) );
		outer.AddChild( body );

		// Widget 0x4654 / 0x465c — !frame backdrop with project status content.
		var frameCtrl = new Control
		{
			SizeFlagsHorizontal   = SizeFlags.ExpandFill,
			SizeFlagsVertical     = SizeFlags.ExpandFill,
			SizeFlagsStretchRatio = 0.645f,
			CustomMinimumSize     = new Vector2( 0, _scale.I( 100 ) ),
		};
		body.AddChild( frameCtrl );
		_frameControl[slot] = frameCtrl;

		var frameNode = _loader.BuildUiFramePreviewNode();
		var ( fvp, fcam ) = UiViewportHelper.AddMd2Backdrop( frameCtrl, frameNode );
		_frameViewport[slot] = fvp;
		_frameCamera[slot]   = fcam;
		_frameNode[slot]     = frameNode;
		int capturedSlot = slot;
		CallDeferred( nameof( SyncFrameViewport ), capturedSlot );

		var frameMargin = new MarginContainer();
		frameMargin.SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );
		frameMargin.AddThemeConstantOverride( "margin_left",   _scale.I( 8 ) );
		frameMargin.AddThemeConstantOverride( "margin_top",    _scale.I( 8 ) );
		frameMargin.AddThemeConstantOverride( "margin_right",  _scale.I( 8 ) );
		frameMargin.AddThemeConstantOverride( "margin_bottom", _scale.I( 8 ) );
		frameCtrl.AddChild( frameMargin );

		var frameContent = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		frameContent.AddThemeConstantOverride( "separation", _scale.I( 4 ) );
		frameMargin.AddChild( frameContent );

		var progressLbl = new Label { Text = "", SizeFlagsHorizontal = SizeFlags.ExpandFill };
		progressLbl.AddThemeColorOverride( "font_color", Colors.White );
		progressLbl.AddThemeFontSizeOverride( "font_size", _scale.I( 12 ) );
		frameContent.AddChild( progressLbl );
		_progressLabel[slot] = progressLbl;

		var workInfoLbl = new Label { Text = "", SizeFlagsHorizontal = SizeFlags.ExpandFill };
		workInfoLbl.AddThemeColorOverride( "font_color", Colors.White );
		workInfoLbl.AddThemeFontSizeOverride( "font_size", _scale.I( 12 ) );
		frameContent.AddChild( workInfoLbl );
		_workRateInfoLabel[slot] = workInfoLbl;

		// Button column (right ~35.5%).
		// Virtual button width 442px / slot 1393px ≈ 0.317; gap 7px leaves 0.355.
		var btnCol = new VBoxContainer
		{
			SizeFlagsHorizontal   = SizeFlags.ExpandFill,
			SizeFlagsVertical     = SizeFlags.ExpandFill,
			SizeFlagsStretchRatio = 0.355f,
		};
		btnCol.AddThemeConstantOverride( "separation", _scale.I( 6 ) );
		body.AddChild( btnCol );

		// Top button of each slot.
		// Slot 0 — 0x4657 "Start New Project" (UIText 290), shown when slot is empty.
		// Slot 1 — 0x465f "Cancel Project"    (UIText 288), shown when slot has project.
		if ( slot == 0 )
		{
			var startShortcut = IncButton.Create( _loader, "okay", _scale.V( 32, 32 ),
				UiText.Get( UiString.ResearchStartProject ).Replace( '\n', ' ' ) );
			startShortcut.Pressed += () => OnStartNewProject?.Invoke();
			btnCol.AddChild( startShortcut );
			_startNewShortcut = startShortcut;
		}
		else
		{
			int cs = slot;
			var cancelBtn = IncButton.Create( _loader, "cancel", _scale.V( 32, 32 ),
				UiText.Get( UiString.ResearchCancelProject ).Replace( '\n', ' ' ) );
			cancelBtn.Pressed  += () => OnCancelProject?.Invoke( cs );
			cancelBtn.Visible   = false;
			btnCol.AddChild( cancelBtn );
			_cancelBtn1 = cancelBtn;
		}

		// Bottom button of each slot — 0x4656 / 0x465e "Edit Project" (UIText 286/287).
		int editIdx = slot == 0 ? UiString.ResearchEditProject : UiString.ResearchEditProject2;
		var editBtn = IncButton.Create( _loader, "okay", _scale.V( 32, 32 ),
			UiText.Get( editIdx ).Replace( '\n', ' ' ) );
		editBtn.Visible = false;
		int ce = slot;
		editBtn.Pressed += () => OnEditProject?.Invoke( ce );
		btnCol.AddChild( editBtn );
		_editBtn[slot] = editBtn;

		return outer;
	}

	// ── Bottom action area (0x4661 container, 0x4662 "Start New Project" button) ──

	private Control BuildBottomAction()
	{
		// Virtual: container (722,1128)→(1197,1242); centred in the left content column.
		var row = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		row.AddThemeConstantOverride( "separation", _scale.I( 6 ) );

		var spacer = new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		row.AddChild( spacer );

		// Widget 0x4662 — "Start New Project" (UIText 290).
		_startNewBtn = IncButton.Create( _loader, "okay", _scale.V( 32, 32 ),
			UiText.Get( UiString.ResearchStartProject ).Replace( '\n', ' ' ) );
		_startNewBtn.Pressed += () => OnStartNewProject?.Invoke();
		row.AddChild( _startNewBtn );

		return row;
	}

	// ─────────────────────────────────────────────────────────────────────────────
	// State refresh — mirrors thunk_FUN_00576220
	// ─────────────────────────────────────────────────────────────────────────────

	private void RefreshState()
	{
		bool anyActive = false;

		for ( int i = 0; i < SlotCount; i++ )
		{
			string name    = GetProjectName?.Invoke( i ) ?? "";
			bool   hasProj = !string.IsNullOrEmpty( name );
			int    pct     = GetProjectProgress?.Invoke( i ) ?? 0;
			string status  = GetProjectStatus?.Invoke( i ) ?? "";

			_slotNameLabel[i].Text         = name;
			_slotNameLabel[i].Visible      = hasProj;
			_slotNoProjectLabel[i].Visible = !hasProj;
			_editBtn[i].Visible            = hasProj;

			if ( hasProj )
			{
				_progressLabel[i].Text    = UiText.Get( UiString.ResearchProgress ).Replace( '\n', ' ' )
				                          + $" {pct}%";
				_workRateInfoLabel[i].Text = string.IsNullOrEmpty( status )
					? UiText.Get( UiString.ResearchNoWorkDone ).Replace( '\n', ' ' )
					: status;
				anyActive = true;
			}
			else
			{
				_progressLabel[i].Text     = "";
				_workRateInfoLabel[i].Text = "";
			}
		}

		// Slot 0: shortcut "Start New" visible when that slot is empty.
		if ( _startNewShortcut != null )
			_startNewShortcut.Visible = string.IsNullOrEmpty( GetProjectName?.Invoke( 0 ) ?? "" );

		// Slot 1: Cancel visible when slot 1 has a project.
		if ( _cancelBtn1 != null )
			_cancelBtn1.Visible = !string.IsNullOrEmpty( GetProjectName?.Invoke( 1 ) ?? "" );

		// Work-rate slider sync.
		int rate = GetWorkRate?.Invoke() ?? (int)_workRateSlider.Value;
		_workRateSlider.SetValueNoSignal( rate );
		_workRateValueLabel.Text = $"{rate}%";

		// Optional work-rate button: shown when any project is active.
		// Mirrors FUN_0084b8e6(0x4660) conditional check in ResearchScreen_Open.
		if ( _workRateBtn != null )
			_workRateBtn.Visible = anyActive;
	}

	// ─────────────────────────────────────────────────────────────────────────────
	// Event callbacks
	// ─────────────────────────────────────────────────────────────────────────────

	/// <summary>
	/// Mirrors case 0x800 for widget 0x4659:
	///   iVar4 = (param_4 * 8) / 100  — maps 0-100% to 0-8 bar units
	///   thunk_FUN_0061d310(param_4)   — notifies game engine
	/// </summary>
	private void OnWorkRateChanged( double value )
	{
		_workRateValueLabel.Text = $"{(int)value}%";
		// TODO: ResearchManager.SetWorkRate((int)value)
	}

	// ─────────────────────────────────────────────────────────────────────────────
	// Backdrop sync
	// ─────────────────────────────────────────────────────────────────────────────

	private void SyncWindowViewport()
		=> UiViewportHelper.SyncViewportToControl(
			_panel, _windowViewport, _windowBackdropCamera, _windowBackdropNode );

	private void SyncFrameViewport( int slot )
	{
		if ( (uint)slot >= (uint)SlotCount ) return;
		UiViewportHelper.SyncViewportToControl(
			_frameControl[slot], _frameViewport[slot],
			_frameCamera[slot], _frameNode[slot] );
	}

	public override void _Notification( int what )
	{
		if ( what != NotificationResized || _panel == null || !_panel.Visible ) return;
		CallDeferred( nameof( SyncWindowViewport ) );
		CallDeferred( nameof( SyncFrameViewport ), 0 );
		CallDeferred( nameof( SyncFrameViewport ), 1 );
	}
}
