using System.Collections.Generic;

/// <summary>
/// Lightweight registry of open UI windows.
/// UI components push a close-action when a closeable window opens
/// and remove it when the window closes by any means.
/// <see cref="PauseMenu"/> calls <see cref="TryCloseTop"/> before toggling pause,
/// so ESC always dismisses the top window before acting on the game state.
/// </summary>
public static class UiWindowStack
{
	private static readonly List<(System.Action Close, bool BlocksCamera)> _stack = new();

	/// <summary>Register a close action for a newly opened window.</summary>
	public static void Push( System.Action closeAction, bool blocksCamera = true )
		=> _stack.Add( (closeAction, blocksCamera) );

	/// <summary>Unregister a close action when its window closes (by any means).</summary>
	public static void Remove( System.Action closeAction )
	{
		int index = _stack.FindLastIndex( entry => entry.Close == closeAction );
		if ( index >= 0 ) _stack.RemoveAt( index );
	}

	/// <summary>
	/// Invoke the most recently pushed close action.
	/// Returns true if a window was closed, false if the stack was empty.
	/// </summary>
	public static bool TryCloseTop()
	{
		if ( _stack.Count == 0 )
			return false;
		_stack[^1].Close.Invoke();
		return true;
	}

	public static bool BlocksCamera => _stack.Exists( entry => entry.BlocksCamera );
	public static bool HasAny => _stack.Count > 0;
	public static int Count => _stack.Count;
}
