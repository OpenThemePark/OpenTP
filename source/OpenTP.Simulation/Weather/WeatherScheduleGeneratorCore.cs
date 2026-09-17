using OpenTP.Simulation.Staff;

namespace OpenTP.Simulation.Weather;

public interface IWeatherScheduleGenerationEnvironment
{
	int GetCurrentMonthIndex006089c0();
	int Call00608dc0();
	int ReadConfigDword( int absoluteAddress );
}

/// <summary>Exact scheduled-weather generator at Game.exe:00642770-00642962.</summary>
public static class WeatherScheduleGeneratorCore
{
	public const int ChanceTableBaseAddress = 0x00a024a0;
	public const int GateValueAddress = 0x00a024ec;
	public const int NormalMaximumAddress = 0x00a02504;
	public const int NormalMinimumAddress = 0x00a02508;

	public static void Call00642770(
		WeatherMonthlyDescriptorState scheduled,
		IWeatherScheduleGenerationEnvironment environment,
		ICrtRandom random )
	{
		ArgumentNullException.ThrowIfNull( scheduled );
		ArgumentNullException.ThrowIfNull( environment );
		ArgumentNullException.ThrowIfNull( random );

		int currentMonthIndex = environment.GetCurrentMonthIndex006089c0();
		int monthOfYear = currentMonthIndex % 12 + 1;
		int duration = monthOfYear % 3;
		if ( duration == 0 )
			duration = 3;

		int scheduledMonth = unchecked(currentMonthIndex + 1);
		int gateValue = environment.Call00608dc0();
		if ( duration == 3 && gateValue >= environment.ReadConfigDword( GateValueAddress ) )
		{
			int chanceRoll = random.Next();
			int chance = chanceRoll % 100;
			int chanceAddress = unchecked(ChanceTableBaseAddress + monthOfYear / 3 * 0x10);

			int probability = environment.ReadConfigDword( chanceAddress );
			if ( chance < probability )
			{
				SetExceptionalWeather( scheduled, scheduledMonth, 1, 0x00a0250c, 0x00a02510, environment, random );
				return;
			}

			chance = unchecked(chance - probability);
			probability = environment.ReadConfigDword( chanceAddress + 4 );
			if ( chance < probability )
			{
				SetExceptionalWeather( scheduled, scheduledMonth, 2, 0x00a02520, 0x00a0251c, environment, random );
				return;
			}

			chance = unchecked(chance - probability);
			probability = environment.ReadConfigDword( chanceAddress + 8 );
			if ( chance < probability )
			{
				SetExceptionalWeather( scheduled, scheduledMonth, 3, 0x00a02528, 0x00a02524, environment, random );
				return;
			}

			chance = unchecked(chance - probability);
			probability = environment.ReadConfigDword( chanceAddress + 12 );
			if ( chance < probability )
			{
				SetExceptionalWeather( scheduled, scheduledMonth, 4, 0x00a02518, 0x00a02514, environment, random );
				return;
			}
		}

		int valueRoll = random.Next();
		int maximum = environment.ReadConfigDword( NormalMaximumAddress );
		int minimum = environment.ReadConfigDword( NormalMinimumAddress );
		int value = valueRoll % unchecked(maximum - minimum) + minimum;
		SetDescriptor( scheduled, scheduledMonth, 0, value, duration );
	}

	private static void SetExceptionalWeather(
		WeatherMonthlyDescriptorState scheduled,
		int scheduledMonth,
		int weatherType,
		int maximumAddress,
		int minimumAddress,
		IWeatherScheduleGenerationEnvironment environment,
		ICrtRandom random )
	{
		int valueRoll = random.Next();
		int maximum = environment.ReadConfigDword( maximumAddress );
		int minimum = environment.ReadConfigDword( minimumAddress );
		int value = valueRoll % unchecked(maximum - minimum) + minimum;
		SetDescriptor( scheduled, scheduledMonth, weatherType, value, 3 );
	}

	private static void SetDescriptor(
		WeatherMonthlyDescriptorState scheduled,
		int scheduledMonth,
		int weatherType,
		int value,
		int duration )
	{
		scheduled.DurationAt0020 = duration;
		scheduled.IsPendingAt0024 = 1;
		scheduled.WeatherTypeAt0018 = weatherType;
		scheduled.MonthIndexAt0014 = scheduledMonth;
		scheduled.ValueAt001c = value;
	}
}
