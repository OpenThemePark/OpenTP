using Godot;

/// <summary>
/// A Control that renders a single 6-state MD2 UI element (button or tab) inside its own
/// SubViewport, and supports runtime state switching by swapping the material on the single
/// quad mesh — no mesh rebuild required.
///
/// State indices (same for all b_ and tab_ MD2s):
///   0  Normal      — default / inactive tab
///   1  Disabled    — greyed out (some buttons reuse normal texture here)
///   2  Hover       — mouse over
///   3  HiDown      — mouse over + pressed
///   4  Active      — held / selected tab
///   5  ActiveHover — selected tab + mouse over
///
/// Usage:
///   var ctrl = Md2StateControl.Create(loader, "b_okay.MD2", new Vector2(32, 32));
///   ctrl.SetState(Md2StateControl.StateHover);
/// </summary>
internal sealed partial class Md2StateControl : Control
{
	// ── State index constants ─────────────────────────────────────────────────

	public const int StateNormal      = 0;
	public const int StateDisabled    = 1;
	public const int StateHover       = 2;
	public const int StateHiDown      = 3;
	public const int StateActive      = 4;
	public const int StateActiveHover = 5;

	// ── Internal fields ───────────────────────────────────────────────────────

	private SubViewport _viewport  = null!;
	private Camera3D    _camera    = null!;
	private Node3D      _backdrop  = null!;
	private MeshInstance3D? _mesh;
	private Material?[] _stateMaterials = System.Array.Empty<Material?>();
	private int         _currentState;

	/// <summary>Natural W/H aspect ratio of the mesh quad (from FrameToMeshBounds).</summary>
	public float LockedAspectRatio { get; private set; }

	// ── Factory ───────────────────────────────────────────────────────────────

	/// <summary>
	/// Creates an Md2StateControl for the given MD2 file (e.g. "b_okay.MD2", "tab_arides.MD2").
	/// Size is the initial pixel size of the control; the aspect ratio is then locked to the
	/// mesh's natural proportions.
	/// </summary>
	public static Md2StateControl Create(
		LevelLoader loader, string md2File, Vector2 size )
	{
		var (node, mats) = loader.BuildUiMd2StateNode( md2File );

		var ctrl = new Md2StateControl();
		ctrl.Size              = size;
		ctrl.CustomMinimumSize = size;
		ctrl.MouseFilter       = MouseFilterEnum.Ignore;
		ctrl._stateMaterials   = mats;
		ctrl._backdrop         = node;

		var (vp, cam) = UiViewportHelper.AddMd2Backdrop( ctrl, node );
		ctrl._viewport = vp;
		ctrl._camera   = cam;

		ctrl.LockedAspectRatio = UiViewportHelper.FrameToMeshBounds( vp, cam, node );

		// Cache the MeshInstance3D for fast material swaps.
		foreach ( var child in node.GetChildren() )
			if ( child is MeshInstance3D mi ) { ctrl._mesh = mi; break; }

		return ctrl;
	}

	// ── Lifecycle ─────────────────────────────────────────────────────────────

	public override void _Ready()
	{
		Callable.From( SyncViewport ).CallDeferred();
		ItemRectChanged += SyncViewport;
	}

	private void SyncViewport()
	{
		if ( GodotObject.IsInstanceValid( this ) && GodotObject.IsInstanceValid( _viewport ) )
			UiViewportHelper.SyncViewportToControl( this, _viewport, _camera, _backdrop );
	}

	// ── State API ─────────────────────────────────────────────────────────────

	/// <summary>
	/// Switches the displayed material to the given state index (0–5).
	/// Does NOT change mouse/interaction logic — that is the responsibility of the parent
	/// widget (IncMd2Button, tab handler, etc.).
	/// </summary>
		public void SetState( int index )
		{
			if ( _mesh == null || _stateMaterials.Length == 0 ) return;
			_currentState = Mathf.Clamp( index, 0, _stateMaterials.Length - 1 );
			_mesh.SetSurfaceOverrideMaterial( 0, _stateMaterials[_currentState] );
			UiViewportHelper.QueueViewportRender( _viewport );
		}

	public int CurrentState => _currentState;
}
