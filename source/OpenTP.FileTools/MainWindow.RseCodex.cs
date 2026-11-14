using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
namespace OpenTP.FileTools;

public partial class MainWindow
{
	private readonly List<RseCodexEntry> _currentRseCodexEntries = [];
	private string _currentRseCodexTitle = "RSE CODEX";

	private sealed record RseCodexEntry( RseOpcode Opcode, int Count, string Description, string Subtitle );

	private void ClearRseCodex()
	{
		_currentRseCodexEntries.Clear();
		_currentRseCodexTitle = "RSE CODEX";
		if ( RseCodexButton != null )
			RseCodexButton.IsVisible = false;
	}

	private void SetRseCodexEntries( string title, IEnumerable<RseInstruction> instructions )
	{
		_currentRseCodexEntries.Clear();
		_currentRseCodexTitle = title;

		foreach ( var group in instructions
			.GroupBy( instruction => (instruction.Opcode, Subtitle: InstructionSubtitle( instruction )) )
			.OrderBy( group => group.First().WordOffset ) )
		{
			_currentRseCodexEntries.Add( new RseCodexEntry(
				group.Key.Opcode,
				group.Count(),
				DescribeOpcode( group.Key.Opcode ),
				group.Key.Subtitle ) );
		}

		RseCodexButton.IsVisible = _currentRseCodexEntries.Count > 0;
	}

	private async void OnRseCodexClicked( object? sender, RoutedEventArgs e )
	{
		if ( _currentRseCodexEntries.Count == 0 )
			return;

		var stack = new StackPanel
		{
			Spacing = 12,
			Margin = new Thickness( 16 ),
		};

		foreach ( var entry in _currentRseCodexEntries )
		{
			var headerChildren = new StackPanel
			{
				Spacing = 2,
				Children =
				{
					new TextBlock
					{
						Text = $"{entry.Opcode}  ({entry.Count}x)",
						FontFamily = "Monospace",
						FontSize = 15,
						FontWeight = FontWeight.SemiBold,
						Foreground = Brushes.Gainsboro,
					},
				}
			};

			if ( !string.IsNullOrEmpty( entry.Subtitle ) )
			{
				headerChildren.Children.Add( new TextBlock
				{
					Text = entry.Subtitle,
					FontFamily = "Monospace",
					FontSize = 12,
					Foreground = new SolidColorBrush( Avalonia.Media.Color.Parse( "#8a9bb0" ) ),
				} );
			}

			var card = new Border
			{
				Background = new SolidColorBrush( Avalonia.Media.Color.Parse( "#1a1a1a" ) ),
				BorderBrush = new SolidColorBrush( Avalonia.Media.Color.Parse( "#303030" ) ),
				BorderThickness = new Thickness( 1 ),
				CornerRadius = new CornerRadius( 6 ),
				Padding = new Thickness( 12 ),
				Child = new StackPanel
				{
					Spacing = 6,
					Children =
					{
						headerChildren,
						new TextBlock
						{
							Text = entry.Description,
							TextWrapping = TextWrapping.Wrap,
							Foreground = Brushes.Gainsboro,
						},
					}
				}
			};

			stack.Children.Add( card );
		}

		var closeButton = new Button
		{
			Content = "Close",
			HorizontalAlignment = HorizontalAlignment.Right,
			Padding = new Thickness( 14, 6 ),
		};

		var root = new DockPanel();
		DockPanel.SetDock( closeButton, Dock.Bottom );
		root.Children.Add( closeButton );
		root.Children.Add( new ScrollViewer
		{
			Content = stack,
		} );

		var popup = new Avalonia.Controls.Window
		{
			Title = $"{_currentRseCodexTitle} - Opcode Guide",
			Width = 760,
			Height = 640,
			MinWidth = 520,
			MinHeight = 420,
			Content = root,
		};

		closeButton.Click += (_, __) => popup.Close();
		await popup.ShowDialog( this );
	}

	// ── Subtitle helpers ─────────────────────────────────────────────────────

	private static string InstructionSubtitle( RseInstruction instr )
	{
		int firstArg = instr.Operands.Length > 0 && instr.Operands[0].Kind == RseOperandKind.Literal
			? instr.Operands[0].Value : -1;

		return instr.Opcode switch
		{
			RseOpcode.TRIGANIM or RseOpcode.WAITANIM or RseOpcode.LOOPANIM or
			RseOpcode.TRIGWAITANIM or RseOpcode.FLUSHANIM or RseOpcode.GETANIM or
			RseOpcode.TRIGANIMSPEED or
			RseOpcode.TRIGANIM_CH or RseOpcode.WAITANIM_CH or RseOpcode.LOOPANIM_CH or
			RseOpcode.TRIGWAITANIM_CH or RseOpcode.FLUSHANIM_CH or RseOpcode.GETANIM_CH
				=> firstArg >= 0 ? AnimIdLabel( firstArg ) : string.Empty,
			RseOpcode.EVENT or RseOpcode.EVENT_EXT
				=> firstArg >= 0 ? EventTypeLabel( firstArg ) : string.Empty,
			_ => string.Empty,
		};
	}

	private static string AnimIdLabel( int animId ) => animId switch
	{
		0  => "Construct (–c)",
		1  => "D (–d)",
		2  => "I (–i)",
		3  => "L (–l)",
		4  => "S (–s)",
		5  => "Main (–m)",
		6  => "E (–e)",
		7  => "U (–u)",
		8  => "W (–w)",
		9  => "Broken (–b)",
		10 => "Repair (–r)",
		11 => "Opening (–o)",
		_  => $"animId {animId}",
	};

	private static string EventTypeLabel( int eventType ) => eventType switch
	{
		1  => "3D one-shot",
		2  => "3D looping",
		3  => "cat_rides (secondary)",
		4  => "cat_ambient (secondary)",
		5  => "cat_rides (primary)",
		6  => "cat_kids",
		7  => "cat_staff",
		8  => "cat_ambient (primary)",
		9  => "cat_ui",
		10 => "entity bank",
		_  => $"type {eventType}",
	};

	// ── Opcode descriptions ───────────────────────────────────────────────────

	private static string DescribeOpcode( RseOpcode opcode ) => opcode switch
	{
		RseOpcode.NOP => "Does nothing. A placeholder instruction with no runtime effect.",
		RseOpcode.CRIT_LOCK => "Marks the start of a critical section in the original script model. The current runtime treats it as a control-flow hint.",
		RseOpcode.CRIT_UNLOCK => "Marks the end of a critical section. The current runtime treats it as a control-flow hint.",
		RseOpcode.COPY => "Copies a value into a destination variable.",
		RseOpcode.SETLV => "Writes a value into a destination variable. In current runtime use it behaves like a direct assignment.",
		RseOpcode.SUB => "Subtracts one value from another. Some scripts use the 3-operand form to write the result into a separate variable.",
		RseOpcode.ENDSLICE => "Pauses the script until the next VM tick, then resumes from the following instruction.",
		RseOpcode.GETTIME => "Confirmed native scalar — GETTIME 7 @ 006a75d5: one raw destination. Reads shared absolute clock 00a03bc0 (not VM-local elapsed time), publishes context result +48 and writes a variable only when destination high byte is 0x40. Inspection only; not active in live game through this preview.",
		RseOpcode.ADDOBJ => "Requests creation of an external object or effect handle. Runtime side effects beyond known annotations are still mostly reverse-engineered.",
		RseOpcode.ADDOBJ_EXT => "Extended object/effect spawn request. Exact payload semantics are still only partially verified.",
		RseOpcode.KILLOBJ => "Requests removal of a previously created external object/effect handle.",
		RseOpcode.FADEOBJ => "Requests a fade transition for an external object/effect handle.",
		RseOpcode.SETOBJPARAM => "Updates parameters on an external object/effect handle.",
		RseOpcode.EVENT => "Plays a positioned 3D sound. Args: (eventType=sound-category 1–10, node=spline-node-index, sound=asset-index). Confirmed by RSE_EVENT_Dispatch @ 006ad3c0 — does not control camera or dialog.",
		RseOpcode.EVENT_EXT => "Extended form of EVENT; same sound-category dispatch with additional operand.",
		RseOpcode.FLUSHANIM => "Stops or resets the targeted animation state back to its idle/default loop.",
		RseOpcode.TRIGANIM => "Triggers an animation transition. Args: (animId, section, direction). animId maps to a companion MD2 suffix (see subtitle). section: 0=idle/close, 1=open/transition, 2=held. Suffix table confirmed at 0x0093b20c.",
		RseOpcode.WAITANIM => "Waits until the current animation transition finishes. Args: (animId, section). animId selects the companion MD2 (see subtitle). section: 0=idle/close, 1=open, 2=held.",
		RseOpcode.LOOPANIM => "Switches the animation to a loop section. Args: (animId, section). animId selects the companion MD2 (see subtitle). section: 0=idle/close, 1=open, 2=held.",
		RseOpcode.TRIGWAITANIM => "Triggers an animation transition and then waits for it to finish. animId selects the companion MD2 (see subtitle). section: 0=idle/close, 1=open, 2=held.",
		RseOpcode.GETANIM => "Reads animation state. Exact return semantics are not fully documented yet.",
		RseOpcode.TRIGANIMSPEED => "Triggers animation playback with an explicit speed parameter. Detailed behavior is still being verified.",
		RseOpcode.FLUSHANIM_CH => "Channel-specific variant of FLUSHANIM.",
		RseOpcode.TRIGANIM_CH => "Channel-specific variant of TRIGANIM. animId selects the companion MD2 (see subtitle).",
		RseOpcode.WAITANIM_CH => "Channel-specific variant of WAITANIM. animId selects the companion MD2 (see subtitle).",
		RseOpcode.LOOPANIM_CH => "Channel-specific variant of LOOPANIM. animId selects the companion MD2 (see subtitle).",
		RseOpcode.TRIGWAITANIM_CH => "Channel-specific variant of TRIGWAITANIM. animId selects the companion MD2 (see subtitle).",
		RseOpcode.GETANIM_CH => "Channel-specific variant of GETANIM.",
		RseOpcode.RAND => "Confirmed native scalar — RAND 28 @ 006a8c47: raw destination, raw bound (not a variable lookup). Consumes shared map RNG via 0040a92f → 006493e0, even for bound zero; logical SHR1 of draw, signed remainder by sign_extend16(rawBound)+1. Zero divisor faults after the draw @ 006a8c93. Publishes context result +48 and conditionally writes destination (high byte 0x40). Inspection only; not active in live game through this preview.",
		RseOpcode.JSR => "Calls a subroutine by branching to another instruction address and pushing a return point.",
		RseOpcode.RETURN => "Returns from a JSR subroutine call.",
		RseOpcode.BRANCH => "Unconditional jump to another instruction address.",
		RseOpcode.BRANCH_Z => "Branches if the zero flag is set.",
		RseOpcode.BRANCH_NZ => "Branches if the zero flag is not set.",
		RseOpcode.BRANCH_NV => "Branches if the sign/negative flag is set.",
		RseOpcode.BRANCH_PV => "Branches if the sign/negative flag is not set.",
		RseOpcode.DBGMSG => "Debug-message opcode used by original tooling or authoring paths.",
		RseOpcode.NAME => "Associates the script with a human-readable name string.",
		RseOpcode.TEST => "Sets the VM flags based on a single value, usually for later conditional branching.",
		RseOpcode.CMP => "Compares two values by subtracting them and updating the VM flags.",
		RseOpcode.PUSH => "Pushes a value onto the VM stack.",
		RseOpcode.POP => "Pops a value from the VM stack into a destination variable.",
		RseOpcode.HUSH => "Original game-side queue or visitor handshake opcode. Full semantics are still partially reverse-engineered.",
		RseOpcode.HOP => "Original game-side queue or visitor handoff opcode. Full semantics are still partially reverse-engineered.",
		RseOpcode.WAIT => "Waits for the specified number of milliseconds before resuming execution.",
		RseOpcode.WAITABS => "Waits until the VM clock reaches a specific absolute millisecond timestamp.",
		RseOpcode.WAIT4ANIM => "Waits for animation completion, similar to WAITANIM.",
		RseOpcode.ADD => "Adds values together and stores the result.",
		RseOpcode.MULT => "Multiplies values together and stores the result.",
		RseOpcode.DIV => "Divides values and stores the result.",
		RseOpcode.MOD => "Stores the remainder from integer division.",
		RseOpcode.TURBO => "Ride-specific state/control opcode. Exact behavior still needs executable-side confirmation.",
		RseOpcode.END => "Stops the script.",
		RseOpcode.TOUR => "Ride/tour-system opcode. Exact runtime semantics are still only partially verified.",
		RseOpcode.BUMP => "Ride physics/state opcode related to bump behavior. Detailed semantics are still being verified.",
		RseOpcode.COAST => "Ride motion/state opcode related to coasting behavior. Detailed semantics are still being verified.",
		RseOpcode.ADDHEAD => "Adds an entry to a ride-head or vehicle chain structure. Exact side effects are not fully implemented.",
		RseOpcode.DELHEAD => "Removes an entry from a ride-head or vehicle chain structure.",
		RseOpcode.LIMBO => "Moves an entity into limbo storage, usually with a timeout or dwell period.",
		RseOpcode.UNLIMBO => "Removes an entity from limbo storage.",
		RseOpcode.FORCEUNLIMBO => "Forces an entity out of limbo storage even if normal conditions are not met.",
		RseOpcode.INLIMBO => "Queries how many entities are currently in limbo storage.",
		RseOpcode.LIMBOSPACE => "Queries remaining limbo capacity or space.",
		RseOpcode.SPAWNCHILD => "Spawns a child object/script instance.",
		RseOpcode.SPAWNSOUND => "Requests playback of a sound or scream-related effect.",
		RseOpcode.REMOVECHILD => "Removes a previously spawned child object/script instance.",
		RseOpcode.SETVARINCHILD => "Writes a variable into a child object/script instance.",
		RseOpcode.GETVARINCHILD => "Reads a variable from a child object/script instance.",
		RseOpcode.SETVARINPARENT => "Writes a variable into the parent object/script instance.",
		RseOpcode.GETVARINPARENT => "Reads a variable from the parent object/script instance.",
		RseOpcode.BOUNCESETNODE => "Configures the node used for bounce behavior.",
		RseOpcode.BOUNCESETBASE => "Configures the base state used for bounce behavior.",
		RseOpcode.BOUNCE => "Starts bounce behavior.",
		RseOpcode.UNBOUNCE => "Stops bounce behavior.",
		RseOpcode.FORCEUNBOUNCE => "Forces bounce behavior to stop immediately.",
		RseOpcode.BOUNCING => "Queries whether bounce behavior is active.",
		RseOpcode.WALKON => "Registers walk-on behavior or occupancy on a path/walk target.",
		RseOpcode.WALKOFF => "Removes walk-on behavior or occupancy from a path/walk target.",
		RseOpcode.WALKGET => "Queries walk/path state.",
		RseOpcode.WALKST_FLOAT => "Sets walking/floating state details. Exact semantics still need verification.",
		RseOpcode.WALKFLOATSTAT => "Queries walking/floating state details.",
		RseOpcode.WALKFLOATSTOP => "Stops a walk/floating state.",
		RseOpcode.ENABLELIGHT => "Enables a scripted light source.",
		RseOpcode.DISABLELIGHT => "Disables a scripted light source.",
		RseOpcode.SETLIGHT => "Changes light parameters such as brightness or target light slot.",
		RseOpcode.COLOURLIGHT => "Changes light color values.",
		RseOpcode.STARTSCREAM => "Starts a looping scream/sound effect.",
		RseOpcode.STOPSCREAM => "Stops a looping scream/sound effect.",
		RseOpcode.SINGLESCREAM => "Plays a one-shot scream/sound effect.",
		RseOpcode.SCREAMLEVEL => "Changes scream/sound intensity or level.",
		RseOpcode.FINDSCRIPTRAND => "Finds or selects a random script target. Detailed semantics are still being verified.",
		RseOpcode.GETREMOTEVAR => "Reads a variable from a remote object or script.",
		RseOpcode.SETREMOTEVAR => "Writes a variable to a remote object or script.",
		RseOpcode.REPAIREFFECT => "Triggers or updates a repair effect state.",
		RseOpcode.GETCUSTPTCLCODE => "Queries a custom particle/effect code.",
		RseOpcode.SETTIMER => "Confirmed native scalar — SETTIMER 95 @ 006ab2c8: ONE duration operand. High byte 0x40 reads a variable; otherwise sign_extend16(raw). Read duration before shared absolute clock 00a03bc0; replace the single context +c4 deadline with wrap32(now + duration). No timer dictionary or result write. Inspection only; not active in live game through this preview.",
		RseOpcode.GETTIMER => "Confirmed native scalar — GETTIMER 96 @ 006ab2f7: ONE raw destination. Read shared absolute clock 00a03bc0 first, then context +c4 deadline; publish max_signed(0, wrap32(deadline - now)) to result +48 and conditionally destination (high byte 0x40). Does not change deadline. Inspection only; not active in live game through this preview.",
		RseOpcode.YEAR => "Queries the current year value from the original environment clock.",
		RseOpcode.MONTH => "Queries the current month value from the original environment clock.",
		RseOpcode.DAY => "Queries the current day value from the original environment clock.",
		RseOpcode.HOUR => "Queries the current hour value from the original environment clock.",
		RseOpcode.MIN => "Queries the current minute value from the original environment clock.",
		RseOpcode.SEC => "Queries the current second value from the original environment clock.",
		RseOpcode.SETREVERB => "Changes reverb or environmental audio parameters.",
		RseOpcode.DIPMUSIC => "Requests a temporary music ducking/dip effect.",
		RseOpcode.SPARK => "Triggers a spark or effect event.",
		_ => "Opcode present in the script, but a precise human-readable description has not been written yet."
	};
}
