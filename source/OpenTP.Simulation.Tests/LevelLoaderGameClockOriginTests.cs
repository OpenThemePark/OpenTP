using System.Reflection;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class LevelLoaderGameClockOriginTests
{
	[Fact]
	public void ClockOriginMatchesNativeJanuaryFirst2000AtConstruction()
	{
		Type clockType = typeof( global::LevelLoader ).GetNestedType(
			"GameClockModule",
			BindingFlags.NonPublic )
			?? throw new InvalidOperationException( "LevelLoader.GameClockModule was not found." );
		object clock = Activator.CreateInstance( clockType, nonPublic: true )
			?? throw new InvalidOperationException( "LevelLoader.GameClockModule could not be created." );
		object actual = clockType.GetProperty(
			"CurrentDate",
			BindingFlags.Instance | BindingFlags.Public )?.GetValue( clock )
			?? throw new InvalidOperationException( "CurrentDate was not found." );

		Assert.Equal( new OpenTP.Simulation.Timing.GameTimeCalendarFields( 2000, 0, 1 ), actual );
	}
}
