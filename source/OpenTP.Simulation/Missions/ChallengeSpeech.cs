namespace OpenTP.Simulation.Missions;

/// <summary>Inc 00635d80, table 009cd000. Notification and outcome are
/// separate mode-2 messages for each sender. The letter uses ScriptIndex instead.</summary>
public sealed class ChallengeSpeech
{
	// 007378a8, 00738611, 00737d32, 007389b4, 00738373.
	// First SP sound for each of the messages, including the +120 bank offset.
	private static readonly (int New, int Won, int Lost, int Count)[] Voices =
	[
		(1022, 1028, 1031, 3), (1081, 1087, 1090, 3), (1042, 1048, 1051, 3),
		(1098, 1102, 1104, 2), (1066, 1072, 1075, 3)
	];
	private readonly Dictionary<int, int> _next = new();

	// 007177b0 initializes last to -1. 00718433..007185bc advances
	// independently per message, wrapping to zero on reaching the count.
	public bool Play( int sender, bool? result, Func<int, bool> play )
	{
		if ( sender < 2 || sender - 2 >= Voices.Length ) return false;
		var voice = Voices[sender - 2];
		int first = result switch { true => voice.Won, false => voice.Lost, null => voice.New };
		int index = _next.GetValueOrDefault( first );
		if ( !play( first + index ) ) return false;
		_next[first] = (index + 1) % voice.Count;
		return true;
	}
}
