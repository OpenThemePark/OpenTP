using Godot;
using System;
using System.Collections.Generic;

/// <summary>
/// Park Awards window — executable-backed reconstruction from Game.exe address 0x00562500.
///
/// Layout source: binary slot table at DAT_009c0140 (2048×1536 virtual coordinate space).
/// Widget IDs, text IDs, and event flow recovered from decompiled constructor + helpers.
///
/// Asset layout (confirmed from blob decode + ui.wad):
///   0x36b0 root panel  → "!window" (hash 0xd16beb4f) — rendered as SubViewport backdrop.
///   0x36b2 content     → "!frame"  (hash 0x9b7c3c40) — rendered as SubViewport backdrop.
///   0x36b3–0x36ba icons → "award"  (hash 0x27201fb1) = award.MD2; per-slot MD2 state
///     (award01–08.fsh). Each slot gets a 256×256 SubViewport showing only the selected mesh.
///   0x36c4 highlight   → "awardglow" (hash 0xd1546b14) = awardglow.MD2 + 3-frame ping-pong
///     (awardglow1–3.fsh) at 60ms/frame, 3000ms timeout. Manual SetSurfaceOverrideMaterial.
///
/// Title: "Park Awards - [park_name]" — suffix from park entity at ParkMap+0x1eab66.
/// Status-bar side-effect: open/close call thunk_FUN_00503b40(0x1b5) = default no-tooltip.
/// </summary>
public sealed partial class IncParkAwardsDialog : Control
{
    // Proven from UITEXT.str decode (text IDs 0x1c5–0x1cc):
    private static readonly string[] AwardNames =
    {
        "Highest Coaster",        // 0x1c5
        "Fastest Coaster",        // 0x1c6
        "Cleanest Park",          // 0x1c7
        "Most Decoration",        // 0x1c8
        "Best Security",          // 0x1c9
        "Best Staff Training",    // 0x1ca
        "Fastest Go-kart Track",  // 0x1cb
        "Longest Water Ride",     // 0x1cc
    };

    // Slot layout from DAT_009c0140 (virtual 2048×1536; design pixels = virt / 2):
    //   0x36B0  !window backdrop  (359,235)→(1979,1121)
    //   0x36B1  close button       (1839,243)→(1922,326)  "b_close"
    //   0x36C5  help button        (1749,243)→(1833,326)  "b_help"
    //   0x36C3  title bar          (458,247)→(1530,327)
    //   0x36B2  !frame backdrop    (418,369)→(1809,1065)
    //   0x36B3–0x36BA  award icons, 4-col×2-row grid       award.MD2
    //   0x36BB–0x36C2  award text labels above each icon
    //   0x36C4  selection highlight (408×410 virt, starts off-screen x=-105)  awardglow.MD2
    //   0xFFFE  close-trigger overlay at bottom-right      "b_cancel"

    private const int AwardCount  = 8;
    private const int GridColumns = 4;  // 4 columns × 2 rows proven from slot positions

    // SubViewport camera for award icon slots — tune once award.MD2 size is confirmed.
    private const float AwardIconCameraZ   = 40f;
    private const float AwardIconCameraFov = 45f;

    // Slot 0x36B0 — !window.MD2 backdrop for the full dialog.
    private Control _panel = null!;
    private SubViewport _windowViewport = null!;
    private Camera3D _windowBackdropCamera = null!;
    private Node3D _windowBackdropNode = null!;

    // Slot 0x36B2 — !frame.MD2 backdrop for the inner content area.
    private Control _contentFrame = null!;
    private SubViewport _frameViewport = null!;
    private Camera3D _frameBackdropCamera = null!;
    private Node3D _frameBackdropNode = null!;

    private Label _titleLabel = null!;
    private Control[] _awardIconSlots = new Control[AwardCount];  // 0x36B3–0x36BA
    private Label[] _awardNameLabels  = new Label[AwardCount];    // 0x36BB–0x36C2

    // Slot 0x36C4 — awardglow.MD2 highlight, absolutely positioned over selected slot.
    private SubViewportContainer? _glowViewport;
    private MeshInstance3D? _glowMesh;
    private int _glowSurfaceIndex;
    private StandardMaterial3D?[] _glowMaterials = Array.Empty<StandardMaterial3D?>();

    // DAT_009c04a4: current selected award index (0–7); -1 = none
    private int _selectedIndex = -1;

    // Glow animation state (case 0x1e in ParkAwards_EventHandler):
    //   3-frame ping-pong at 60ms/frame; after 3000ms at frame 0: hide.
    private int _glowFrame;
    private int _glowDirection;
    private double _glowNextTick;
    private double _glowAtZeroTime;

    // Stub: query whether award i is earned.
    // Executable: FUN_00562260 reads *(award_obj + 0x20 + i) via thunk_FUN_007508a0.
    private Func<int, bool>? _isAwardEarned;

    private Action _closeAction = null!;
    private GameUiScale _scale;
    private string _parkName = "";
    private LevelLoader? _loader;
    private Dictionary<string, ImageTexture>? _uiTexCache;

    public void Init(
        LevelLoader loader,
        GameUiScale scale,
        Func<int, bool>? isAwardEarned = null,
        string parkName = "" )
    {
        _loader       = loader;
        _scale        = scale;
        _isAwardEarned = isAwardEarned;
        _parkName     = parkName;
        _closeAction  = CloseDialog;

        _uiTexCache = loader.GetUiWadTextures();

        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );

        Build();
    }

    public void SetParkName( string parkName ) => _parkName = parkName;

    // ── Open / Close ─────────────────────────────────────────────────────────

    /// <summary>
    /// Open the Park Awards window.
    /// Executable: DAT_00a64bac set non-zero; calls FUN_00562260 then thunk_FUN_00561c10.
    /// </summary>
    public void Open()
    {
        if ( !_panel.Visible )
            UiWindowStack.Push( _closeAction );

        _selectedIndex = 0;
        _panel.Visible = true;
        UpdateTitleLabel();
        RefreshRowVisibility();
        RefreshHighlight();
        ResetGlowAnimation();
    }

    /// <summary>
    /// Close the Park Awards window.
    /// Executable: case 0x14 — sets DAT_00a64bac=0, DAT_009c04a4=0xffffffff.
    /// </summary>
    public void CloseDialog()
    {
        UiWindowStack.Remove( _closeAction );
        _panel.Visible = false;
        _selectedIndex = -1;
        if ( _glowViewport != null ) _glowViewport.Visible = false;
    }

    // ── Per-frame update ──────────────────────────────────────────────────────

    public override void _Process( double delta )
    {
        if ( !_panel.Visible ) return;
        RefreshRowVisibility();
        TickGlowAnimation( delta );
    }

    // ── Construction ─────────────────────────────────────────────────────────

    private void Build()
    {
        // Slot 0x36B0 — window bounds (virtual 359,235 → 1979,1121; ÷2 for design pixels)
        _panel = new Control { Visible = false, ClipContents = true };
        _panel.SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );
        _panel.OffsetLeft   =  _scale.I( 180 );
        _panel.OffsetTop    =  _scale.I( 118 );
        _panel.OffsetRight  = -_scale.I(  35 );
        _panel.OffsetBottom = -_scale.I( 208 );
        AddChild( _panel );

        // !window.MD2 backdrop — first child so it renders behind everything else.
        if ( _loader != null )
        {
            var windowNode = _loader.BuildUiWindowPreviewNode();
            (_windowViewport, _windowBackdropCamera) =
                UiViewportHelper.AddMd2Backdrop( _panel, windowNode );
            _windowBackdropNode = windowNode;
            CallDeferred( nameof( SyncWindowBackdropViewport ) );
        }

        // Content container sits on top of the backdrop.
        var padding = new MarginContainer();
        padding.SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );
        padding.AddThemeConstantOverride( "margin_left",   _scale.I( 12 ) );
        padding.AddThemeConstantOverride( "margin_top",    _scale.I( 8 ) );
        padding.AddThemeConstantOverride( "margin_right",  _scale.I( 12 ) );
        padding.AddThemeConstantOverride( "margin_bottom", _scale.I( 8 ) );
        _panel.AddChild( padding );

        var outer = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical   = SizeFlags.ExpandFill,
        };
        outer.AddThemeConstantOverride( "separation", _scale.I( 4 ) );
        padding.AddChild( outer );

        BuildTitleRow( outer );
        BuildAwardGrid( outer );

        // Slot 0x36C4 — glow highlight, overlaid above the panel.
        BuildGlowSubViewport();
        if ( _glowViewport != null )
            AddChild( _glowViewport );
    }

    // Slot 0x36C3 — title bar (virtual 458,247 → 1530,327).
    // Executable: case 0x15 sets text to "Park Awards - [park name]" (text ID 0x1c4).
    private void BuildTitleRow( VBoxContainer outer )
    {
        var titleRow = new HBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize   = new Vector2( 0, _scale.I( 40 ) ),
        };
        titleRow.AddThemeConstantOverride( "separation", _scale.I( 8 ) );
        outer.AddChild( titleRow );

        _titleLabel = new Label
        {
            Text                = BuildTitleText(),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            VerticalAlignment   = VerticalAlignment.Center,
        };
        _titleLabel.AddThemeFontSizeOverride( "font_size", _scale.I( 20 ) );
        _titleLabel.AddThemeColorOverride( "font_color", Colors.White );
        titleRow.AddChild( _titleLabel );

        // Slot 0x36C5 — help button (b_help)
        var helpBtn = IncButton.Create( _loader!, "help", _scale.V( 32, 32 ), "Help" );
        helpBtn.Disabled = true;
        titleRow.AddChild( helpBtn );

        // Slot 0x36B1 — close button (b_close); case 0x100: closes dialog
        var closeBtn = IncButton.Create( _loader!, "close", _scale.V( 32, 32 ), "Close" );
        closeBtn.Pressed += CloseDialog;
        titleRow.AddChild( closeBtn );
    }

    // Slot 0x36B2 — !frame.MD2 content frame + 4×2 award grid.
    private void BuildAwardGrid( VBoxContainer outer )
    {
        // !frame.MD2 backdrop for the inner content area.
        _contentFrame = new Control
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical   = SizeFlags.ExpandFill,
        };
        outer.AddChild( _contentFrame );

        if ( _loader != null )
        {
            var frameNode = _loader.BuildUiFramePreviewNode();
            (_frameViewport, _frameBackdropCamera) =
                UiViewportHelper.AddMd2Backdrop( _contentFrame, frameNode );
            _frameBackdropNode = frameNode;
            CallDeferred( nameof( SyncFrameBackdropViewport ) );
        }

        var contentMargin = new MarginContainer();
        contentMargin.SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );
        contentMargin.AddThemeConstantOverride( "margin_left",   _scale.I( 8 ) );
        contentMargin.AddThemeConstantOverride( "margin_top",    _scale.I( 8 ) );
        contentMargin.AddThemeConstantOverride( "margin_right",  _scale.I( 8 ) );
        contentMargin.AddThemeConstantOverride( "margin_bottom", _scale.I( 8 ) );
        _contentFrame.AddChild( contentMargin );

        var grid = new GridContainer
        {
            Columns             = GridColumns,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical   = SizeFlags.ExpandFill,
        };
        grid.AddThemeConstantOverride( "h_separation", _scale.I( 12 ) );
        grid.AddThemeConstantOverride( "v_separation", _scale.I( 12 ) );
        contentMargin.AddChild( grid );

        for ( int i = 0; i < AwardCount; i++ )
            grid.AddChild( BuildAwardCell( i ) );
    }

    // One cell: award name label on top, award.MD2 icon SubViewport below.
    private Control BuildAwardCell( int index )
    {
        var cell = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical   = SizeFlags.ExpandFill,
        };
        cell.AddThemeConstantOverride( "separation", _scale.I( 4 ) );

        // Slot 0x36BB–0x36C2 — award name (text IDs 0x1c5–0x1cc).
        var nameLabel = new Label
        {
            Text                = AwardNames[index],
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode        = TextServer.AutowrapMode.WordSmart,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        nameLabel.AddThemeColorOverride( "font_color", Colors.White );
        nameLabel.AddThemeFontSizeOverride( "font_size", _scale.I( 14 ) );
        cell.AddChild( nameLabel );
        _awardNameLabels[index] = nameLabel;

        // Slot 0x36B3–0x36BA — award.MD2 icon, per-slot MD2 state.
        var iconSlot = BuildIconSubViewport( index );
        iconSlot.CustomMinimumSize   = _scale.V( 77, 115 );
        iconSlot.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        iconSlot.SizeFlagsVertical   = SizeFlags.ExpandFill;
        cell.AddChild( iconSlot );
        _awardIconSlots[index] = iconSlot;

        return cell;
    }

    // ── SubViewport builders ──────────────────────────────────────────────────

    private SubViewportContainer BuildIconSubViewport( int awardIndex )
    {
        var container = new SubViewportContainer
        {
            Stretch     = true,
            MouseFilter = MouseFilterEnum.Ignore,
        };

        var viewport = new SubViewport
        {
            Size                   = new Vector2I( 256, 256 ),
            TransparentBg          = true,
            HandleInputLocally     = false,
            Disable3D              = false,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Once,
            OwnWorld3D             = true,
        };
        container.AddChild( viewport );

        var sceneRoot = new Node3D();
        viewport.AddChild( sceneRoot );
        sceneRoot.AddChild( BuildAwardEnvironment() );
        sceneRoot.AddChild( new Camera3D
        {
            Current  = true,
            Position = new Vector3( 0f, 0f, AwardIconCameraZ ),
            Fov      = AwardIconCameraFov,
        } );

        if ( _loader != null && _uiTexCache != null )
            sceneRoot.AddChild( _loader.BuildUiMd2DefaultPreviewNode( "award.MD2", awardIndex ) );

        return container;
    }

    private void BuildGlowSubViewport()
    {
        var container = new SubViewportContainer
        {
            Stretch     = true,
            MouseFilter = MouseFilterEnum.Ignore,
            Visible     = false,
        };

        var viewport = new SubViewport
        {
            Size                   = new Vector2I( 256, 256 ),
            TransparentBg          = true,
            HandleInputLocally     = false,
            Disable3D              = false,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Once,
            OwnWorld3D             = true,
        };
        container.AddChild( viewport );

        var sceneRoot = new Node3D();
        viewport.AddChild( sceneRoot );
        sceneRoot.AddChild( BuildAwardEnvironment() );
        sceneRoot.AddChild( new Camera3D
        {
            Current  = true,
            Position = new Vector3( 0f, 0f, AwardIconCameraZ ),
            Fov      = AwardIconCameraFov,
        } );

        if ( _loader != null && _uiTexCache != null )
        {
            var (glowRoot, mesh, frames) = _loader.BuildAwardGlowNode( _uiTexCache );
            sceneRoot.AddChild( glowRoot );
            _glowMesh         = mesh;
            _glowSurfaceIndex = 0;

            _glowMaterials = new StandardMaterial3D?[frames.Length];
            for ( int i = 0; i < frames.Length; i++ )
            {
                if ( frames[i] == null ) continue;
                _glowMaterials[i] = new StandardMaterial3D
                {
                    AlbedoTexture = frames[i],
                    Transparency  = BaseMaterial3D.TransparencyEnum.Alpha,
                    ShadingMode   = BaseMaterial3D.ShadingModeEnum.Unshaded,
                };
            }
        }

        _glowViewport = container;
    }

    private static WorldEnvironment BuildAwardEnvironment()
        => new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode     = Godot.Environment.BGMode.Color,
                BackgroundColor    = new Color( 0f, 0f, 0f, 0f ),
                AmbientLightSource = Godot.Environment.AmbientSource.Color,
                AmbientLightColor  = new Color( 1f, 1f, 1f ),
                AmbientLightEnergy = 1.0f,
            }
        };

    // ── Backdrop sync ─────────────────────────────────────────────────────────

    private void SyncWindowBackdropViewport()
        => UiViewportHelper.SyncViewportToControl(
            _panel, _windowViewport, _windowBackdropCamera, _windowBackdropNode );

    private void SyncFrameBackdropViewport()
        => UiViewportHelper.SyncViewportToControl(
            _contentFrame, _frameViewport, _frameBackdropCamera, _frameBackdropNode );

    // ── State updates ─────────────────────────────────────────────────────────

    /// <summary>
    /// Mirrors FUN_00562260: reads earned state via thunk_FUN_007508a0(i), sets slot visibility.
    /// </summary>
    private void RefreshRowVisibility()
    {
        for ( int i = 0; i < AwardCount; i++ )
        {
            bool earned = _isAwardEarned?.Invoke( i ) ?? false;
            _awardIconSlots[i].Visible  = earned;
            _awardNameLabels[i].Visible = earned;
        }
    }

    /// <summary>
    /// Mirrors thunk_FUN_00561c10: positions highlight viewport over the selected slot.
    /// </summary>
    private void RefreshHighlight()
    {
        if ( _glowViewport == null ) return;

        if ( _selectedIndex < 0 || _selectedIndex >= AwardCount )
        {
            _glowViewport.Visible = false;
            return;
        }

        var slot = _awardIconSlots[_selectedIndex];
        if ( !GodotObject.IsInstanceValid( slot ) || slot.Size == Vector2.Zero )
        {
            _glowViewport.Visible = false;
            return;
        }

        var rect = slot.GetGlobalRect();
        _glowViewport.SetAnchorsAndOffsetsPreset( LayoutPreset.TopLeft );
        _glowViewport.Position = rect.Position;
        _glowViewport.Size     = rect.Size;
        _glowViewport.Visible  = true;
    }

    // ── Glow animation ────────────────────────────────────────────────────────

    private void ResetGlowAnimation()
    {
        _glowFrame      = 0;
        _glowDirection  = 0;
        _glowNextTick   = 0.06;
        _glowAtZeroTime = 0;
        ApplyGlowFrame();
    }

    private void TickGlowAnimation( double delta )
    {
        if ( _glowViewport == null || !_glowViewport.Visible ) return;

        _glowNextTick -= delta;
        if ( _glowNextTick > 0 ) return;

        _glowNextTick = 0.06;  // 0x3c ms = 60ms per frame

        if ( _glowDirection == 1 )
        {
            _glowFrame--;
            if ( _glowFrame == 0 ) _glowDirection = 0;
        }
        else
        {
            _glowFrame++;
            if ( _glowFrame == 2 ) _glowDirection = 1;
        }

        ApplyGlowFrame();

        if ( _glowFrame == 0 )
        {
            _glowAtZeroTime += 0.06;
            if ( _glowAtZeroTime > 3.0 )
            {
                _glowViewport.Visible = false;
                return;
            }
        }
        else
        {
            _glowAtZeroTime = 0;
        }
    }

    private void ApplyGlowFrame()
    {
        if ( _glowMesh == null || _glowFrame >= _glowMaterials.Length ) return;
        var mat = _glowMaterials[_glowFrame];
        if ( mat != null )
            _glowMesh.SetSurfaceOverrideMaterial( _glowSurfaceIndex, mat );
        QueueGlowRender();
    }

    private void QueueGlowRender()
    {
        if ( _glowViewport == null || !GodotObject.IsInstanceValid( _glowViewport ) )
            return;

        foreach ( var child in _glowViewport.GetChildren() )
        {
            if ( child is SubViewport viewport )
            {
                UiViewportHelper.QueueViewportRender( viewport );
                return;
            }
        }
    }

    // ── Title ─────────────────────────────────────────────────────────────────

    private string BuildTitleText()
        => string.IsNullOrEmpty( _parkName ) ? "Park Awards" : $"Park Awards - {_parkName}";

    private void UpdateTitleLabel()
        => _titleLabel.Text = BuildTitleText();

    // ── Resize notification ───────────────────────────────────────────────────

    public override void _Notification( int what )
    {
        if ( what != NotificationResized || _panel == null || !_panel.Visible ) return;
        CallDeferred( nameof( SyncWindowBackdropViewport ) );
        CallDeferred( nameof( SyncFrameBackdropViewport ) );
        CallDeferred( nameof( DeferredHighlightRefresh ) );
    }

    private void DeferredHighlightRefresh() => RefreshHighlight();
}
