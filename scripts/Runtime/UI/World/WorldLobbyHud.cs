using Godot;
using Vector3 = Godot.Vector3;
using Vector2 = Godot.Vector2;
using Color = Godot.Color;
using OpenTP;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// Theme Park World (tp.exe), island lobby definition 00757f60, handlers
// 004b8b70, 004b8cb0 and 004b9340. The rectangles use a 2048 x 1536 canvas.
internal sealed partial class WorldLobbyHud : Control
{
	private Node3D _models = null!;
	private SubViewport _viewport = null!;
	private Camera3D _camera = null!;
	private readonly List<(Node3D Mesh, Vector3 Origin, int Anchor)> _parts = new();
	private readonly List<(Button Button, float Y)> _buttons = new();
	private Node3D _icon = null!;
	private Node3D[] _key = null!, _price = null!;
	private Label _name = null!, _balance = null!;
	private string?[]? _titles;
	private int _lastCost = -1, _lastKeys = -1;
	private bool _orbit, _flash;
	private MeshInstance3D _spendingKey = null!;
	private WorldKeyParticles? _particles;
	private float _elapsed;
	private const float TurnSeconds = 15 * .033f;

	public static WorldLobbyHud? Create( LevelLoader loader, LobbyController controller )
	{
		// Inc's ui.wad is pinned in the shared VFS. Never change that pin or
		// let an Inc replacement with the same filename enter World's UI cache.
		if ( GameData.DataDirectory( GameTitle.World ) is not string root ) return null;
		string path = GameFolders.Resolve( root, "ui.wad" );
		if ( !File.Exists( path ) ) return null;
		var hud = new WorldLobbyHud { Name = "WorldLobbyHud", MouseFilter = MouseFilterEnum.Ignore, Size = new Vector2( 2048, 1536 ) };
		try
		{
			using var wad = new WadArchive( path );
			if ( !wad.GetFiles( "" ).Contains( "islandlobby.MD2", StringComparer.OrdinalIgnoreCase ) )
			{
				hud.Free();
				return null;
			}
			hud.Build( loader, controller, wad );
			var particles = new WorldKeyParticles();
			try
			{
				particles.LoadBank( root );
				hud.AddChild( particles );
				hud._particles = particles;
			}
			catch ( Exception ex )
			{
				particles.Free();
				GD.PushWarning( $"[WorldLobby] Key particles unavailable: {ex.Message}" );
			}
			return hud;
		}
		catch ( Exception ex )
		{
			GD.PushWarning( $"[WorldLobby] {ex.Message}" );
			hud.Free();
			return null;
		}
	}

	private void Build( LevelLoader loader, LobbyController controller, WadArchive wad )
	{
		_models = new Node3D { Name = "IslandLobby" };
		(_viewport, _camera) = UiViewportHelper.AddMd2Backdrop( this, _models );
		_camera.Projection = Camera3D.ProjectionType.Orthogonal;
		_camera.Far = 4000;
		var textures = new Dictionary<string, ImageTexture>( StringComparer.OrdinalIgnoreCase );
		var help = UiText.ReadTable( GameTitle.World, GameOptions.Language, "UIHELPTEXT" );
		_titles = UiText.ReadTable( GameTitle.World, GameOptions.Language, "THEMENAMES" );

		Node3D[] Model( string asset, int x, int y, int right, int bottom, int anchor, int layer, params int[] states )
		{
			using var stream = wad.OpenFile( asset + ".MD2" );
			var model = new ModelFile( stream );
			var result = new List<Node3D>();
			foreach ( int state in states )
			{
				foreach ( var mat in model.Meshes[state].Materials )
				{
					string stem = mat.Name.TrimEnd( '\0' );
					if ( textures.ContainsKey( stem ) ) continue;
					using var source = wad.OpenFile( $"textures/{stem}.wct" );
					var pixels = new TextureFile( source ).Data;
					if ( stem.Equals( "b_worldview", StringComparison.OrdinalIgnoreCase ) )
					{
						var data = pixels.Data;
						for ( int i = 0; i < data.Length; i += 4 )
							data[i] = data[i+1] = data[i+2] = (byte)((54 * data[i] + 183 * data[i+1] + 19 * data[i+2]) >> 8);
					}
					// ipan has no alpha channel. Its two arrow wells use black
					// as the transparent colour, with compression around the rim.
					if ( stem.Equals( "ipan", StringComparison.OrdinalIgnoreCase ) )
					{
						var data = pixels.Data;
						for ( int i = 0; i < data.Length; i += 4 )
						{
							int brightness = Math.Max( data[i], Math.Max( data[i+1], data[i+2] ) );
							data[i+3] = (byte)Math.Min( 255, brightness * 4 );
						}
					}
					using var image = Image.CreateFromData( pixels.Width, pixels.Height, false, Image.Format.Rgba8, pixels.Data );
					textures[stem] = ImageTexture.CreateFromImage( image );
				}
				var mesh = loader.BuildUiSingleStateMesh( model, state, textures, out var materials )
					?? throw new InvalidDataException( $"Missing {asset} state {state}" );
				var part = new MeshInstance3D { Mesh = mesh, Name = $"{asset}_{state}", Visible = result.Count == 0 };
				_models.AddChild( part );
				bool solid = asset is "s_key" or "s_X1" or "islandlobby";
				for ( int i = 0; i < materials.Count; i++ )
				{
					if ( materials[i] is not StandardMaterial3D material ) continue;
					if ( solid ) material.Transparency = BaseMaterial3D.TransparencyEnum.Disabled;
					material.RenderPriority = layer;
					material.TextureFilter = BaseMaterial3D.TextureFilterEnum.Linear;
					part.SetSurfaceOverrideMaterial( i, material );
				}
				var box = mesh.GetAabb();
				// Each digit has its own width in s_X1. Preserve the actual geometry.
				if ( !solid ) part.Scale = new Vector3( (right - x) / box.Size.X, (bottom - y) / box.Size.Y, 1 );
				part.Position = new Vector3( (x + right) / 2f, -(y + bottom) / 2f, layer * 100 ) - box.GetCenter() * part.Scale;
				_parts.Add( (part, part.Position, anchor) );
				result.Add( part );
			}
			return result.ToArray();
		}

		void ButtonAt( string asset, int x, int y, int right, int bottom, int hint, Action? action )
		{
			var states = Model( asset, x, y, right, bottom, -1, 3, 0, 1, 2, 3 );
			var button = new Button
			{
				Name = asset, Position = new Vector2( x, y ), Size = new Vector2( right - x, bottom - y ),
				FocusMode = FocusModeEnum.None, Flat = true, Disabled = action == null,
				TooltipText = help != null && hint < help.Length ? help[hint]?.Replace( '\n', ' ' ) ?? "" : "",
				MouseDefaultCursorShape = action == null ? CursorShape.Arrow : CursorShape.PointingHand,
			};
			foreach ( string style in new[] { "normal", "hover", "pressed", "disabled", "focus" } )
				button.AddThemeStyleboxOverride( style, new StyleBoxEmpty() );
			AddChild( button );
			void Display( int state )
			{
				for ( int i = 0; i < states.Length; i++ ) states[i].Visible = i == state;
				UiViewportHelper.QueueViewportRender( _viewport );
			}
			_buttons.Add( (button, y) );
			if ( action != null ) button.Pressed += action;
			button.Draw += () => Display( button.Disabled ? 1 : button.ButtonPressed ? 3 : button.IsHovered() ? 2 : 0 );
			Display( button.Disabled ? 1 : 0 );
		}

		Model( "islandlobby", 28, 855, 476, 1521, -1, 1, 0 );
		Model( "f_lobbutbg", 67, 1273, 438, 1484, -1, 2, 0 );
		ButtonAt( "b_entpark", 68, 1114, 221, 1267, 345, controller.Enter );
		ButtonAt( "b_worldview", 68, 946, 221, 1099, 346, null );
		ButtonAt( "b_lobleft", 97, 1299, 250, 1453, 343, () => controller.Step( -1 ) );
		ButtonAt( "b_lobright", 260, 1299, 413, 1453, 344, () => controller.Step( 1 ) );
		_key = Model( "s_key", 554, 170, 990, 437, 0, 2, 0, 1 );
		_spendingKey = (MeshInstance3D)_key[0].Duplicate();
		_spendingKey.Name = "SpendingKey";
		_spendingKey.Hide();
		_models.GetParent().AddChild( _spendingKey );
		_price = Model( "s_X1", 1045, 191, 1405, 416, 0, 2, 0, 1, 2, 3, 4, 5, 6, 7, 8, 9 );
		_icon = Model( "gkey", 1853, 76, 1955, 178, 1, 2, 3 )[0];

		Label Caption( string name, Rect2 rect, int size, Color color )
		{
			var label = new Label
			{
				Name = name, Position = rect.Position, Size = rect.Size, MouseFilter = MouseFilterEnum.Ignore,
				HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
				TextureFilter = TextureFilterEnum.Linear,
			};
			if ( loader.GetFontPath( "BIGLA___" ) is string path )
				label.AddThemeFontOverride( "font", ResourceLoader.Load<FontFile>( path ) );
			label.AddThemeFontSizeOverride( "font_size", size );
			label.AddThemeColorOverride( "font_color", color );
			label.AddThemeColorOverride( "font_outline_color", Colors.Black );
			label.AddThemeConstantOverride( "outline_size", 8 );
			AddChild( label );
			return label;
		}
		_name = Caption( "ParkName", new Rect2( 477, 1303, 1094, 134 ), 92, new Color( "fce807" ) );
		_balance = Caption( "KeysOwned", new Rect2( 1688, 82, 141, 90 ), 62, Colors.White );
	}

	public override void _Ready()
	{
		var parent = GetParent<Control>();
		parent.Resized += Layout;
		TreeExiting += () => parent.Resized -= Layout;
		Layout();
	}

	private void Layout()
	{
		var size = GetParent<Control>().Size;
		if ( size.X <= 0 || size.Y <= 0 ) return;
		float scale = Mathf.Min( size.X / 2048, size.Y / 1536 );
		Scale = Vector2.One * scale;
		Size = (size / scale).Round();
		_camera.Size = Size.Y;
		_camera.Position = new Vector3( Size.X / 2, -Size.Y / 2, 2000 );
		if ( _particles != null ) _particles.Position = new Vector2( Size.X / 2, 303.5f );
		float extra = Size.X - 2048;
		foreach ( var (mesh, origin, anchor) in _parts )
			mesh.Position = origin + new Vector3( extra * (anchor + 1) / 2, anchor == -1 ? 1536 - Size.Y : 0, 0 );
		foreach ( var (button, y) in _buttons )
			button.Position = new Vector2( button.Position.X, Size.Y - 1536 + y );
		_name.Position = new Vector2( 477 + extra / 2, Size.Y - 233 );
		_balance.Position = new Vector2( 1688 + extra, 82 );
		UiViewportHelper.QueueViewportRender( _viewport );
	}

	public void Select( LobbyController.Island island )
	{
		int index = island.Park switch { "jungle" => 0, "hallow" => 1, "fantasy" => 2, "space" => 3, _ => -1 };
		_name.Text = index >= 0 && _titles != null && index < _titles.Length && !string.IsNullOrEmpty( _titles[index] )
			? _titles[index]!.Replace( '\n', ' ' ) : island.Name;
	}

	public void UpdateKeys( int cost, int keys, bool orbit, bool flash )
	{
		if ( flash != _flash )
		{
			_flash = flash;
			_balance.AddThemeColorOverride( "font_color", flash ? Colors.Red : Colors.White );
		}
		if ( cost == _lastCost && keys == _lastKeys && orbit == _orbit ) return;
		_lastCost = cost;
		_lastKeys = keys;
		bool entering = _orbit && !orbit;
		_orbit = orbit;
		_models.Visible = _name.Visible = orbit;
		Visible = orbit || entering;
		_spendingKey.Visible = entering && cost > 0;
		_elapsed = 0;
		if ( _spendingKey.Visible ) TurnKey();
		if ( cost > 0 && keys >= cost && Visible ) _particles?.Play( entering );
		else _particles?.Hide();
		_balance.Text = $"{keys} x";
		_balance.Visible = orbit && keys > 0;
		_icon.Visible = keys > 0;
		// tp.exe 004b9206..004b92dd: grey key and price states 5..9 when locked.
		int state = cost - 1 + (keys < cost ? 5 : 0);
		for ( int i = 0; i < _key.Length; i++ ) _key[i].Visible = orbit && cost > 0 && i == (keys < cost ? 1 : 0);
		for ( int i = 0; i < _price.Length; i++ ) _price[i].Visible = orbit && cost is >= 1 and <= 5 && i == state;
		foreach ( var (button, _) in _buttons )
		{
			button.Visible = orbit;
			button.Disabled = !orbit || button.Name == "b_worldview";
		}
		UiViewportHelper.QueueViewportRender( _viewport );
	}

	public override void _Process( double delta )
	{
		if ( _orbit || !Visible ) return;
		_elapsed += (float)delta;
		if ( _elapsed < TurnSeconds ) TurnKey();
		else if ( _spendingKey.Visible )
		{
			_spendingKey.Hide();
			UiViewportHelper.QueueViewportRender( _viewport );
		}
		if ( !_spendingKey.Visible && (_particles == null || !_particles.Visible || _particles.Finished) ) Hide();
	}

	private void TurnKey()
	{
		float t = _elapsed / TurnSeconds;
		var basis = new Basis( Vector3.Up, Mathf.Tau * t ).Scaled( Vector3.One * (1 - t * t) );
		var center = new Vector3( Size.X / 2 - 252 * (1 - t), -303.5f, 200 );
		_spendingKey.Transform = new Transform3D( basis, center - basis * _spendingKey.Mesh.GetAabb().GetCenter() );
		UiViewportHelper.QueueViewportRender( _viewport );
	}
}
