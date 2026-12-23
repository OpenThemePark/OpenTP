using System;
using System.Collections.Generic;

namespace OpenTP;

/// <summary>How an RSE animation request names a model clip, for every object.</summary>
public static class RseClips
{
	// Game.exe 004C2080: the animation id is the slot in the letter table at 0093B20C.
	private const string Suffixes = "cdilsmeuwbro";

	/// <summary>
	/// Clip file names for a request, in lookup order. Sections are zero-based and
	/// files are numbered from 1; a lone section may omit the number.
	/// </summary>
	public static IEnumerable<string> FileNames( string stem, int animationId, int section )
	{
		if ( animationId < 0 || animationId >= Suffixes.Length || section < 0 || section == int.MaxValue ) yield break;
		yield return $"{stem}{Suffixes[animationId]}{section + 1}.md2";
		if ( section == 0 ) yield return $"{stem}{Suffixes[animationId]}.md2";
	}

	/// <summary>
	/// The clip a gate script plays to close itself. The script runs against a
	/// recording host, so no sound, particle or animation is produced.
	/// </summary>
	public static bool TryGetGateCloseClip( RseFile script, out int animationId, out int section )
	{
		var probe = new Probe();
		var machine = new RseMachine( script, probe );
		machine.Advance( 0, 256 );
		probe.Recording = true;
		machine.SetVar( "VAR_STATUS", 1 );
		machine.SetVar( "VAR_COMMAND", 0 );
		for ( int tick = 0; tick < 64 && probe.Request == null; tick++ )
			machine.Advance( 0.1, 256 );
		(animationId, section) = probe.Request ?? (0, 0);
		return probe.Request != null;
	}

	private sealed class Probe : IRseRuntimeHost
	{
		public bool Recording;
		public (int Id, int Section)? Request;
		public bool IsAnimationBusy => false;
		public void FlushAnimation( int animationId, int channel ) { }
		public void LoopAnimation( int animationId, int section, int channel ) { }
		public void EmitEvent( int eventType, int param, int value, bool isExtended ) { }
		public void TriggerAnimation( int animationId, int segment, int direction, int channel )
		{
			if ( Recording ) Request ??= (animationId, segment);
		}
	}
}
