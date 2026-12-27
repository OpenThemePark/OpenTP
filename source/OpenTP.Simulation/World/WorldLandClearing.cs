namespace OpenTP.Simulation.World;

/// <summary>Theme Park World tp.exe 00525da3..00525e25 and 0052bdd0..0052c147.
/// Dispatch only. The live map must reflect each successful demolition immediately.</summary>
public static class WorldLandClearing
{
	public readonly record struct Cell( int Type, ushort ObjectId=0, ushort Flags=0 )
	{
		public bool ObjectPart => Type is 4 or 9 or 10;
	}

	public static void Dispatch( WorldLand.Selection selection, Func<int,int,Cell> read,
		Action<int,int> demolish, Action<int,int> removePath )
	{
		int x0=selection.Left, y0=selection.Top, x1=selection.Right, y1=selection.Bottom;
		if ( x0<0 || y0<0 || x1>=128 || y1>=128 )
			throw new ArgumentOutOfRangeException( nameof(selection) );

		// 0052be8b..0052c09f. Each scan starts on the selected cell. The
		// first non-matching neighbour also participates in the flag test.
		bool Fits( int x, int y, int dx, int dy, ushort id )
		{
			for ( ; (uint)x < 128 && (uint)y < 128; x+=dx,y+=dy )
			{
				var c=read(x,y);
				if ( (c.Flags&0x10)!=0 || x<x0-1 || x>x1+1 || y<y0-1 || y>y1+1 ) return false;
				if ( !c.ObjectPart || c.ObjectId!=id ) break;
			}
			return true;
		}

		// 0052c0af calls 00527ee0(x,y,0). Never replace the live map with a
		// precomputed list. A successful call can erase several footprints.
		for ( int y=y0; y<=y1; y++ )
		for ( int x=x0; x<=x1; x++ )
		{
			var c=read(x,y);
			if ( c.ObjectPart && Fits(x,y,1,0,c.ObjectId) && Fits(x,y,-1,0,c.ObjectId)
				&& Fits(x,y,0,1,c.ObjectId) && Fits(x,y,0,-1,c.ObjectId) )
				demolish(x,y);
		}

		// 0052c116..0052c125. Type 1 goes to 005367a0(0,0). Neither the
		// queue branch (3/9) nor its refund is selected by this scan.
		for ( int y=y0; y<=y1; y++ )
		for ( int x=x0; x<=x1; x++ )
			if ( read(x,y).Type==1 ) removePath(x,y);
	}
}
