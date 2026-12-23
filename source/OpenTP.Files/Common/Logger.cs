namespace OpenTP;

/// <summary>
/// Handles all debug logging functionality.
/// </summary>
public class Logger
{
	public enum Level
	{
		Trace,
		Info,
		Warning,
		Error
	};

	public void Trace( object obj ) => Log( obj?.ToString(), Level.Trace );
	public void Info( object obj ) => Log( obj?.ToString(), Level.Info );
	public void Info( object obj, bool quiet = false ) => Log( obj?.ToString(), Level.Info, quiet );
	public void Warning( object obj ) => Log( obj?.ToString(), Level.Warning );
	public void Error( object obj ) => Log( obj?.ToString(), Level.Error );

	/// <summary>
	/// Minimum level to output. Default is Trace (all messages).
	/// Set via OPENTPI_LOGLEVEL env var: TRACE, INFO, WARNING, ERROR
	/// </summary>
	public static Level MinLevel { get; set; } = ParseEnvLevel();

	private static Level ParseEnvLevel()
	{
		var env = Environment.GetEnvironmentVariable( "OPENTPI_LOGLEVEL" )?.ToUpperInvariant();
		return env switch
		{
			"INFO" => Level.Info,
			"WARNING" or "WARN" => Level.Warning,
			"ERROR" => Level.Error,
			_ => Level.Trace
		};
	}

	public delegate void LogDelegate( Level severity, string logText );
	public static LogDelegate? OnLog;
	public static LogDelegate? QuietLog;

	private static void Log( string? str, Level severity = Level.Trace, bool quiet = false )
	{
		if ( str == null )
			return;

		if ( severity < MinLevel )
			return;

		if( quiet )
			QuietLog?.Invoke( severity, str );

		if ( OnLog is { } sink )
		{
			sink( severity, str );
			return;
		}

		Console.ForegroundColor = SeverityToConsoleColor( severity );
		Console.WriteLine( $"[{DateTime.Now.ToLongTimeString()}] [{severity}] {str}" );
		Console.ResetColor();
	}

	private static ConsoleColor SeverityToConsoleColor( Level severity ) => severity switch
	{
		Level.Error => ConsoleColor.DarkRed,
		Level.Warning => ConsoleColor.Red,
		Level.Trace => ConsoleColor.DarkGray,
		_ => ConsoleColor.White,
	};
}
