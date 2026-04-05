using System;
using Avalonia;

namespace OpenTWI.FileTools;

internal static class Program
{
	/// <summary>UI scale factor set via --scale argument (default 1.0).</summary>
	public static double Scale { get; private set; } = 1.0;

	public static int Main( string[] args )
	{
		Scale = ParseScaleArg( args );

		return AppBuilder.Configure<App>()
			.UsePlatformDetect()
			.LogToTrace()
			.StartWithClassicDesktopLifetime( args );
	}

	private static double ParseScaleArg( string[] args )
	{
		for ( int i = 0; i < args.Length - 1; i++ )
		{
			if ( args[i] is "--scale" or "-s" &&
				 double.TryParse( args[i + 1],
					System.Globalization.NumberStyles.Float,
					System.Globalization.CultureInfo.InvariantCulture,
					out double v ) && v > 0 )
				return v;
		}
		return 1.0;
	}
}
