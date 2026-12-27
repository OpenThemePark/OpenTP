namespace OpenTP.Simulation.World;

/// <summary>Theme Park World tp.exe, 00525c4e (tool 39), 00531a50 and 00532303.</summary>
public static class WorldLand
{
	public readonly record struct Point( int X, int Y );
	public readonly record struct Quote( bool Accepted, int Cells, int Cost, bool Insufficient );
	public readonly record struct Cell( bool Locked, int FenceMask = 0, int GroundType = 0 );
	public readonly record struct Selection( Point First, Point Last )
	{
		public int Left => Math.Min( First.X, Last.X );
		public int Right => Math.Max( First.X, Last.X );
		public int Top => Math.Min( First.Y, Last.Y );
		public int Bottom => Math.Max( First.Y, Last.Y );
	}

	// 00525c60..00525d00. A negative odd offset rounds down as well.
	public static Point Snap( Point cursor, Point gate, int width, int height )
	{
		int x = Math.Clamp( cursor.X, 1, width - 2 );
		int y = Math.Clamp( cursor.Y, 1, height - 3 );
		return new( x - ((x - gate.X) & 1), y - ((y - gate.Y) & 1) );
	}

	// The caller resolves upper-layer 0c/11 proxies to the parent block.
	// Locked is the ground flag 0x40. FenceMask is zero off the 0x19 rail.
	public static Quote Evaluate( Selection s, Point gateA, Point gateB, Func<int,int,Cell> read,
		int cash, int unitPrice )
	{
		int x0=s.Left, x1=s.Right, y0=s.Top, y1=s.Bottom;
		if ( x0 < 0 || y0 < 0 || x1 >= 128 || y1 >= 128 || x1 - x0 <= 2 || y1 - y0 <= 2 )
			return default;

		// 00531be5..005320f2. Both gate posts are protected. Consecutive
		// foundation types 7/30 and a single tangent corner block the perimeter.
		int corners=0;
		var rails = new int[4];
		var crosses = new int[4];
		var along = new int[4];
		bool Side( int side, int x, int y, int dx, int dy, int length )
		{
			bool lastBlocked=false;
			for ( int i=0; i<=length; i+=2, x+=dx, y+=dy )
			{
				if ( new Point(x,y) == gateA || new Point(x,y) == gateB ) return false;
				var cell=read(x,y);
				bool blocked=cell.GroundType is 7 or 30;
				if ( blocked && lastBlocked ) return false;
				lastBlocked=blocked;
				if ( cell.FenceMask==0 ) continue;
				rails[side]++;
				if ( i==0 || i==length ) corners++;
				if ( cell.FenceMask==(dx==0 ? 0x44 : 0x11) ) crosses[side]++;
				else along[side]++;
			}
			return true;
		}
		if ( !Side(0,x0,y0,2,0,x1-x0) || !Side(1,x0,y0,0,2,y1-y0) ||
			!Side(2,x0,y1,2,0,x1-x0) || !Side(3,x1,y0,0,2,y1-y0) ) return default;
		for ( int i=0; i<4; ++i )
		{
			if ( along[i] <= 1 ) continue;
			Point clicked = i<2 ? s.First : s.Last;
			if ( read(clicked.X,clicked.Y).FenceMask!=0 ) crosses[i^2]--;
			else crosses[i]++;
		}
		if ( corners==2 && crosses.All(c => c==0) ) return default;

		// 00532110..005321dc. A mix of land and exterior, or two rail
		// pieces along the same side. The two cursors are included in this scan.
		bool exterior=false, park=false;
		for ( int y=y0; y<=y1; y++ )
		for ( int x=x0; x<=x1; x++ )
		{
			var c=read(x,y);
			if ( c.Locked && c.FenceMask==0 ) exterior=true;
			else park=true;
		}
		if ( !(park && exterior) && rails.All(n => n<2) ) return default;
		if ( LeavesHole(s,read) ) return default;

		// 00532303..005323d4. The price excludes both two-cell rails.
		int cells=0;
		for ( int y=y0+2; y<y1; y++ )
		for ( int x=x0+2; x<x1; x++ )
			if ( read(x,y).Locked ) cells++;
		int price = cells * unitPrice;
		return new( cash>=price, cells, price, cash<price );
	}

	// 00532960, 005321dc..005322f7 and 005328e0. On the half-size
	// grid the exterior and existing rails must remain reachable from outside.
	private static bool LeavesHole( Selection s, Func<int,int,Cell> read )
	{
		const int stride=67;
		var filled=new bool[stride*stride];
		for ( int y=1; y<=64; y++ )
		for ( int x=1; x<=64; x++ )
		{
			var c=read(2*x-1,2*y-1);
			filled[x*stride+y] = !c.Locked && c.FenceMask==0;
		}
		for ( int y=(s.Top+1)/2; y<=(s.Bottom+1)/2; y++ )
		for ( int x=(s.Left+1)/2; x<=(s.Right+1)/2; x++ )
			filled[x*stride+y]=true;
		var stack=new Stack<int>();
		void Visit(int x,int y)
		{
			if ( (uint)x>65 || (uint)y>65 || filled[x*stride+y] ) return;
			filled[x*stride+y]=true;
			stack.Push(x*stride+y);
		}
		Visit(65,0);
		while ( stack.TryPop(out int index) )
		{
			int x=index/stride, y=index%stride;
			Visit(x-1,y); Visit(x+1,y); Visit(x,y-1); Visit(x,y+1);
		}
		for ( int x=1; x<=64; x++ )
		for ( int y=1; y<=64; y++ )
			if ( !filled[x*stride+y] ) return true;
		return false;
	}
}
