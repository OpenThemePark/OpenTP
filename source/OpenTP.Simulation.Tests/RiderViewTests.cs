using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class RiderViewTests
{
	// Absolute frame numbers from tools/native_head_pose.py. Z here is the game coordinate.
	[Theory]
	[InlineData( 0, 10, 0, 0 )]
	[InlineData( 0, -10, 0, 48 )]
	[InlineData( 0, 0, 10, 24 )]
	[InlineData( -10, 0, 0, 26 )]
	[InlineData( 0, 0, -10, 28 )]
	[InlineData( 10, 0, 0, 30 )]
	[InlineData( 0, 10, 10, 16 )]
	[InlineData( 0, 5, 10, 16 )]
	[InlineData( 0, 17, 10, 8 )]
	[InlineData( 0, -5, 10, 32 )]
	public void Frame_depends_on_camera_in_seat_coordinates( int x, int y, int z, int expected )
		=> Assert.Equal( expected, RiderView.Frame( new Godot.Vector3( x, y, -z ), 0x80 ) );

	[Fact]
	public void Marker_can_reverse_or_hide_its_passenger()
	{
		Assert.Equal( 28, RiderView.Frame( Godot.Vector3.Forward, 0x480 ) );
		Assert.Equal( -1, RiderView.Frame( Godot.Vector3.Forward, 0x8080 ) );
	}

	// Original GK frame at screen position (100,200), native_head_quad.py.
	[Theory]
	[InlineData( 0f, 89f, 175f )]
	[InlineData( .003f, 89f, 175f )]
	[InlineData( .25f, 82.5f, 204.5f )]
	[InlineData( -.25f, 118.5f, 181.5f )]
	public void Sprite_rotates_in_place_about_its_centre( float turns, float x, float y )
	{
		float roll = RiderView.QuantizedRoll( turns );
		var origin = RiderView.Offset( -11, -25, 23, 36, roll );
		var topLeft = (origin + new Godot.Vector2( 0, 36 )).Rotated( roll );
		var centre = (origin + new Godot.Vector2( 11.5f, 18 )).Rotated( roll );
		Assert.Equal( x, 100 + topLeft.X, 4 );
		Assert.Equal( y, 200 - topLeft.Y, 4 );
		Assert.Equal( .5f, centre.X, 4 );
		Assert.Equal( 7f, centre.Y, 4 );
	}
}
