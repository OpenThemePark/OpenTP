using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

public partial class IncPersonnelFileDialog : Control
{
	private const float VirtualWidth = 1385f;
	private const float VirtualHeight = 994f;

	private readonly List<PlayerProfileSummary> _profiles = new();
	private LevelLoader _loader = null!;
	private Control _canvas = null!;
	private FontFile? _uiFont;
	private int _selectedProfileIndex;
	private readonly Action _closeAction;

	public IncPersonnelFileDialog()
	{
		_closeAction = Close;
	}

	public void Init( LevelLoader loader )
	{
		_loader = loader;
		ProcessMode = ProcessModeEnum.Always;
		MouseFilter = MouseFilterEnum.Stop;
		SetAnchorsPreset( LayoutPreset.FullRect );
		Visible = false;


	}

	public void Open()
	{
		if ( Visible )
			return;

		ReloadProfiles();
		if (_canvas == null)
		{
			_uiFont = LoadFont( "UTAHMRG_" ) ?? LoadFont( "" );
			Build();
			Resized += UpdateCanvasTransform;
		}
		Visible = true;
		RefreshProfileText();
		UpdateCanvasTransform();
		UiWindowStack.Push( _closeAction );
	}

	public void Close()
	{
		if ( !Visible )
			return;

		Visible = false;
		UiWindowStack.Remove( _closeAction );
	}

	private void Build()
	{
		foreach ( var child in GetChildren() )
			child.QueueFree();

		var shade = new ColorRect
		{
			Color = new Color( 0f, 0f, 0f, 0.08f ),
			MouseFilter = MouseFilterEnum.Ignore,
		};
		shade.SetAnchorsPreset( LayoutPreset.FullRect );
		AddChild( shade );

		_canvas = new Control
		{
			Name = "PersonnelFileCanvas",
			Size = new Vector2( VirtualWidth, VirtualHeight ),
			MouseFilter = MouseFilterEnum.Ignore,
		};
		AddChild( _canvas );

		AddMd2( "!window.MD2", -24, -60, 1353, 1136, breakAspect: true );
		AddMd2( "filetab.MD2", 180, 146, 254, 88 );
		AddMd2( "filetab.MD2", 402, 146, 254, 88 );
		AddMd2( "filetab.MD2", 624, 146, 254, 88 );
		AddMd2( "filetab.MD2", 846, 146, 254, 88 );
		AddMd2( "filepage.MD2", 88, 168, 1118, 772 );

		AddMd2Button( "filebut.MD2", 168, 725, 305, 82, Ui( UiString.EnterGame ), null );
		AddMd2Button( "filebut.MD2", 491, 725, 305, 82, Ui( UiString.LoadAGame ), null );
		AddMd2Button( "filebut.MD2", 817, 725, 305, 82, Ui( UiString.DeletePlayer ), null );
		AddMd2Button( "b_ltoggle10.MD2", 136, 890, 385, 72, Ui( UiString.QuitGame ), Close );
		AddMd2Button( "b_ltoggle10.MD2", 776, 890, 385, 72, Ui( UiString.CoasterDesignKit ), null, Colors.White );

		AddLabel( Ui( UiString.PersonnelFile ), 125, 40, 620, 58, 36, Colors.White, HorizontalAlignment.Left );

		for ( int i = 0; i < 4; i++ )
		{
			int tabIndex = i;
			var tabButton = new Button
			{
				Flat = true,
				FocusMode = FocusModeEnum.None,
				MouseDefaultCursorShape = CursorShape.PointingHand,
			};
			ApplyInvisibleButtonStyle( tabButton );
			SetRect( tabButton, 180 + i * 222, 146, 254, 88 );
			tabButton.Pressed += () =>
			{
				if ( tabIndex < _profiles.Count )
				{
					_selectedProfileIndex = tabIndex;
					RefreshProfileText();
				}
			};
			_canvas.AddChild( tabButton );
		}

		AddContentLines();
		AddProfileDynamicLabels();
		UpdateCanvasTransform();
	}

	private readonly List<Label> _tabLabels = new();
	private readonly List<Label> _dynamicLabels = new();

	private void AddProfileDynamicLabels()
	{
		_tabLabels.Clear();
		_dynamicLabels.Clear();

		for ( int i = 0; i < 4; i++ )
			_tabLabels.Add( AddLabel( "", 190 + i * 222, 174, 230, 34, 24, new Color( 0.23f, 0.21f, 0.17f ), HorizontalAlignment.Center ) );

		_dynamicLabels.Add( AddLabel( "", 168, 286, 440, 52, 38, new Color( 0.20f, 0.37f, 0.66f ), HorizontalAlignment.Left ) );
		_dynamicLabels.Add( AddLabel( "", 793, 288, 250, 42, 28, new Color( 0.23f, 0.21f, 0.17f ), HorizontalAlignment.Left ) );
		_dynamicLabels.Add( AddLabel( "", 1062, 288, 120, 42, 30, new Color( 0.20f, 0.37f, 0.66f ), HorizontalAlignment.Left ) );
		_dynamicLabels.Add( AddLabel( "", 472, 382, 180, 42, 30, new Color( 0.20f, 0.37f, 0.66f ), HorizontalAlignment.Left ) );
		_dynamicLabels.Add( AddLabel( "", 472, 430, 180, 42, 30, new Color( 0.20f, 0.37f, 0.66f ), HorizontalAlignment.Left ) );
		_dynamicLabels.Add( AddLabel( "", 1062, 382, 180, 42, 30, new Color( 0.20f, 0.37f, 0.66f ), HorizontalAlignment.Left ) );
		_dynamicLabels.Add( AddLabel( "", 1062, 430, 230, 42, 30, new Color( 0.20f, 0.37f, 0.66f ), HorizontalAlignment.Left ) );
		_dynamicLabels.Add( AddLabel( "", 472, 517, 440, 42, 32, new Color( 0.20f, 0.37f, 0.66f ), HorizontalAlignment.Left ) );
		_dynamicLabels.Add( AddLabel( "", 472, 565, 440, 42, 32, new Color( 0.20f, 0.37f, 0.66f ), HorizontalAlignment.Left ) );
		_dynamicLabels.Add( AddLabel( "", 472, 613, 440, 42, 32, new Color( 0.20f, 0.37f, 0.66f ), HorizontalAlignment.Left ) );
		_dynamicLabels.Add( AddLabel( "", 472, 684, 560, 42, 32, new Color( 0.20f, 0.37f, 0.66f ), HorizontalAlignment.Left ) );

		RefreshProfileText();
	}

	private void RefreshProfileText()
	{
		while ( _profiles.Count < 4 )
			_profiles.Add( PlayerProfileSummary.CreatePlaceholder( _profiles.Count == 3 ? Ui( UiString.NewPlayer ) : "gte" ) );

		_selectedProfileIndex = Mathf.Clamp( _selectedProfileIndex, 0, _profiles.Count - 1 );
		var profile = _profiles[_selectedProfileIndex];

		for ( int i = 0; i < _tabLabels.Count; i++ )
			_tabLabels[i].Text = _profiles[i].Name;

		if ( _dynamicLabels.Count == 0 )
			return;

		int sharePrice = Mathf.RoundToInt( (float)( profile.SharePrice ?? 115m ) );
		int shares = profile.SharesOwned ?? 4900;
		int portfolio = sharePrice * shares;
		_dynamicLabels[0].Text = ResolveRankLabel();
		_dynamicLabels[1].Text = Ui( UiString.GoldenTicketsColon );
		_dynamicLabels[2].Text = "3";
		_dynamicLabels[3].Text = $"{profile.SharePercentage ?? 16} %";
		_dynamicLabels[4].Text = $"{shares}";
		_dynamicLabels[5].Text = $"$ {sharePrice}";
		_dynamicLabels[6].Text = $"$ {portfolio}";
		_dynamicLabels[7].Text = FormatChallengesComplete( 4, 10 );
		_dynamicLabels[8].Text = FormatChallengesComplete( 2, 10 );
		_dynamicLabels[9].Text = FormatChallengesComplete( 0, 10 );
		_dynamicLabels[10].Text = "Operation Retour !, Nuits d'Arabie";
	}

	private void AddContentLines()
	{
		var lineColor = new Color( 0.68f, 0.83f, 0.84f, 0.45f );
		foreach ( var y in new[] { 286f, 332f, 378f, 424f, 470f, 516f, 562f, 608f, 654f, 700f, 746f, 792f, 838f, 884f } )
			AddLine( 126, y, 1100, lineColor );

		var textColor = new Color( 0.23f, 0.21f, 0.17f );
		AddLabel( Ui( UiString.ShareholdingPctColon ), 168, 384, 310, 40, 27, textColor, HorizontalAlignment.Left );
		AddLabel( Ui( UiString.SharesOwnedColon ), 168, 432, 310, 40, 27, textColor, HorizontalAlignment.Left );
		AddLabel( Ui( UiString.SharePriceColon ), 704, 384, 330, 40, 27, textColor, HorizontalAlignment.Left );
		AddLabel( Ui( UiString.PortfolioValueColon ), 704, 432, 360, 40, 27, textColor, HorizontalAlignment.Left );
		AddLabel( GetThemeDisplayName( "Land of Invention", "Pays de la decouverte" ), 168, 518, 320, 40, 27, textColor, HorizontalAlignment.Left );
		AddLabel( GetThemeDisplayName( "Polar Zone", "Zone arctique" ), 168, 566, 320, 40, 27, textColor, HorizontalAlignment.Left );
		AddLabel( GetThemeDisplayName( "Arabian Nights", "Nuits d'Arabie" ), 168, 614, 320, 40, 27, textColor, HorizontalAlignment.Left );
		AddLabel( Ui( UiString.CurrentObjectiveColon ), 168, 684, 320, 40, 27, textColor, HorizontalAlignment.Left );
	}

	private void AddLine( float x, float y, float width, Color color )
	{
		var line = new ColorRect { Color = color, MouseFilter = MouseFilterEnum.Ignore };
		SetRect( line, x, y, width, 4 );
		_canvas.AddChild( line );
	}

	private static string Ui( int stringId )
		=> UiText.Get( stringId ).Replace( '\n', ' ' ).Trim();

	private static string ResolveRankLabel()
	{
		return GameOptions.Language switch
		{
			GameLanguage.French => "Directeur adjoint",
			GameLanguage.Dutch => "Adjunct-directeur",
			GameLanguage.German => "Stellvertretender Direktor",
			GameLanguage.Swedish => "Bitradande direktor",
			_ => "Assistant Managing Director",
		};
	}

	private static string FormatChallengesComplete( int complete, int total )
	{
		return GameOptions.Language switch
		{
			GameLanguage.French => $"{complete} defis sur {total} reussis",
			GameLanguage.Dutch => $"{complete} uitdagingen van {total} voltooid",
			GameLanguage.German => $"{complete} von {total} Herausforderungen geschafft",
			GameLanguage.Swedish => $"{complete} av {total} utmaningar klara",
			_ => $"{complete} challenges out of {total} complete",
		};
	}

	private static string GetThemeDisplayName( string english, string french )
	{
		return GameOptions.Language switch
		{
			GameLanguage.French => french,
			_ => english,
		};
	}

	private Label AddLabel(
		string text,
		float x,
		float y,
		float width,
		float height,
		int fontSize,
		Color color,
		HorizontalAlignment alignment )
	{
		var label = new Label
		{
			Text = text,
			HorizontalAlignment = alignment,
			VerticalAlignment = VerticalAlignment.Center,
			MouseFilter = MouseFilterEnum.Ignore,
		};
		SetRect( label, x, y, width, height );
		if ( _uiFont != null )
			label.AddThemeFontOverride( "font", _uiFont );
		label.AddThemeFontSizeOverride( "font_size", fontSize );
		label.AddThemeColorOverride( "font_color", color );
		_canvas.AddChild( label );
		return label;
	}

	private void AddMd2Button(
		string asset,
		float x,
		float y,
		float width,
		float height,
		string label,
		Action? action,
		Color? labelColor = null )
	{
		AddMd2( asset, x, y, width, height );
		AddLabel( label, x + 8, y + 8, width - 16, height - 16, 28, labelColor ?? new Color( 0.23f, 0.21f, 0.17f ), HorizontalAlignment.Center );
		var button = new Button
		{
			Flat = true,
			FocusMode = FocusModeEnum.None,
			MouseDefaultCursorShape = action == null ? CursorShape.Arrow : CursorShape.PointingHand,
			Disabled = action == null,
		};
		ApplyInvisibleButtonStyle( button );
		SetRect( button, x, y, width, height );
		if ( action != null )
		{
			button.Pressed += () => UiSoundPlayer.Play( UiSoundPlayer.UiSound.MenuText );
			button.Pressed += action.Invoke;
		}
		_canvas.AddChild( button );
	}

	private static void ApplyInvisibleButtonStyle( Button button )
	{
		var empty = new StyleBoxEmpty();
		button.AddThemeStyleboxOverride( "normal", empty );
		button.AddThemeStyleboxOverride( "hover", empty );
		button.AddThemeStyleboxOverride( "pressed", empty );
		button.AddThemeStyleboxOverride( "disabled", empty );
		button.AddThemeStyleboxOverride( "focus", empty );
	}

	private void AddMd2( string asset, float x, float y, float width, float height, bool breakAspect = false )
	{
		var holder = new Control { MouseFilter = MouseFilterEnum.Ignore, ClipContents = true };
		SetRect( holder, x, y, width, height );
		_canvas.AddChild( holder );

		Node3D node = ResolveMd2Node( asset );
		var stretchRoot = new Node3D { Name = $"{node.Name}_stretch" };
		stretchRoot.AddChild( node );
		var baseMeshScales = UiViewportHelper.EnumerateMeshInstances( node )
			.ToDictionary( mesh => mesh, mesh => mesh.Scale );
		bool stretchVerticalOnZ = UsesTopDownPlane( node );

		var (viewport, camera) = UiViewportHelper.AddMd2Backdrop( holder, stretchRoot );
		float naturalAspect = UiViewportHelper.FrameToMeshBounds( viewport, camera, stretchRoot );

		void Sync()
		{
			if ( !GodotObject.IsInstanceValid( holder ) || !GodotObject.IsInstanceValid( viewport ) || !GodotObject.IsInstanceValid( camera ) )
				return;

			if ( breakAspect && naturalAspect > 0.001f && holder.Size.Y > 0.001f )
				ApplyAspectStretch( holder.Size, baseMeshScales, naturalAspect, stretchVerticalOnZ );
			UiViewportHelper.SyncViewportToControl( holder, viewport, camera, stretchRoot );
		}

		holder.ItemRectChanged += Sync;
		Callable.From( Sync ).CallDeferred();
	}

	private Node3D ResolveMd2Node( string asset )
	{
		var bare = Path.GetFileNameWithoutExtension( asset );
		if ( asset.StartsWith( "!", StringComparison.OrdinalIgnoreCase ) )
			return _loader.BuildUiMd2PreviewNode( asset );
		if ( bare.StartsWith( "b_", StringComparison.OrdinalIgnoreCase ) )
			return _loader.BuildUiMd2DefaultPreviewNode( asset );
		return _loader.BuildUiMd2DefaultPreviewNode( asset );
	}

	private static bool UsesTopDownPlane( Node3D node )
	{
		if ( !UiViewportHelper.TryGetMergedMeshBounds( node, out var merged ) )
			return false;

		float halfX = merged.Size.X * 0.5f;
		float halfY = merged.Size.Y * 0.5f;
		float halfZ = merged.Size.Z * 0.5f;
		return halfY < halfX * 0.1f && halfZ > halfX * 0.1f;
	}

	private static void ApplyAspectStretch(
		Vector2 size,
		Dictionary<MeshInstance3D, Vector3> baseMeshScales,
		float naturalAspect,
		bool stretchVerticalOnZ )
	{
		float targetAspect = size.X / Mathf.Max( 1f, size.Y );
		var stretch = Vector3.One;
		if ( targetAspect >= naturalAspect )
			stretch.X = targetAspect / naturalAspect;
		else if ( stretchVerticalOnZ )
			stretch.Z = naturalAspect / targetAspect;
		else
			stretch.Y = naturalAspect / targetAspect;

		foreach ( var (mesh, baseScale) in baseMeshScales )
		{
			if ( GodotObject.IsInstanceValid( mesh ) )
				mesh.Scale = new Vector3( baseScale.X * stretch.X, baseScale.Y * stretch.Y, baseScale.Z * stretch.Z );
		}
	}

	private void ReloadProfiles()
	{
		_profiles.Clear();
		foreach ( var profileDir in EnumerateProfileDirectories().Take( 3 ) )
			_profiles.Add( LoadProfileSummary( profileDir ) );

		if ( _profiles.Count == 0 )
			_profiles.Add( PlayerProfileSummary.CreatePlaceholder( "Antonin" ) );

		while ( _profiles.Count < 3 )
			_profiles.Add( PlayerProfileSummary.CreatePlaceholder( _profiles.Count == 1 ? "OpenTP" : "gte" ) );

		_profiles.Add( PlayerProfileSummary.CreatePlaceholder( "Nouveau joueur" ) );
	}

	private static IEnumerable<string> EnumerateProfileDirectories()
	{
		if ( OpenTP.Common.GlobalNamespace.FileSystem is not OpenTP.BaseFileSystem fs || fs.MountedRoots.Count == 0 )
			yield break;

		string usersRoot = Path.GetFullPath( Path.Combine( fs.MountedRoots[0], "..", "save", "users" ) );
		if ( !Directory.Exists( usersRoot ) )
			yield break;

		foreach ( var dir in Directory.GetDirectories( usersRoot ).OrderBy( GetProfileSortKey ) )
			yield return dir;
	}

	private static int GetProfileSortKey( string dir )
	{
		var name = Path.GetFileName( dir );
		int value = 0;
		int i = 0;
		while ( i < name.Length && char.IsDigit( name[i] ) )
		{
			value = value * 10 + ( name[i] - '0' );
			i++;
		}

		return value == 0 ? int.MaxValue : value;
	}

	private static PlayerProfileSummary LoadProfileSummary( string profileDir )
	{
		string displayName = StripProfilePrefix( Path.GetFileName( profileDir ) );
		var gmsPath = Directory.GetFiles( profileDir, "*.GMS", SearchOption.TopDirectoryOnly )
			.OrderByDescending( path => string.Equals( Path.GetFileName( path ), "autosave.GMS", StringComparison.OrdinalIgnoreCase ) )
			.ThenByDescending( File.GetLastWriteTimeUtc )
			.FirstOrDefault();

		if ( string.IsNullOrEmpty( gmsPath ) )
			return PlayerProfileSummary.CreatePlaceholder( displayName );

		try
		{
			var gms = new OpenTP.GmsFile( gmsPath );
			return new PlayerProfileSummary(
				displayName,
				gms.CompanyShares.NumberOwned,
				gms.CompanyShares.SharePercentage,
				gms.CompanyShares.CurrentValue );
		}
		catch
		{
			return PlayerProfileSummary.CreatePlaceholder( displayName );
		}
	}

	private static string StripProfilePrefix( string name )
	{
		int i = 0;
		while ( i < name.Length && char.IsDigit( name[i] ) )
			i++;
		return i < name.Length ? name[i..] : name;
	}

	private FontFile? LoadFont( string fontName )
	{
		var path = _loader.GetFontPath( fontName );
		return path != null ? ResourceLoader.Load<FontFile>( path ) : null;
	}

	private void UpdateCanvasTransform()
	{
		if ( _canvas == null )
			return;

		float scale = Mathf.Min( Size.X / VirtualWidth, Size.Y / VirtualHeight );
		_canvas.Scale = new Vector2( scale, scale );
		_canvas.Position = ( Size - new Vector2( VirtualWidth, VirtualHeight ) * scale ) * 0.5f;
	}

	private static void SetRect( Control control, float x, float y, float width, float height )
	{
		control.Position = new Vector2( x, y );
		control.Size = new Vector2( width, height );
	}

	private readonly record struct PlayerProfileSummary(
		string Name,
		int? SharesOwned,
		int? SharePercentage,
		decimal? SharePrice )
	{
		public static PlayerProfileSummary CreatePlaceholder( string name )
			=> new( name, null, null, null );
	}
}
