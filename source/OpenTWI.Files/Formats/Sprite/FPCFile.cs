namespace OpenTPW;

/// <summary>
/// TPI foreground/floor palette sprite (.FPC) — identical binary layout to .TPC.
/// Used for floor tiles and foreground sprites rather than character sprites.
/// </summary>
public class FPCFile : TPCFile
{
    public FPCFile( Stream stream ) : base( stream ) { }
    public FPCFile( string path ) : base( path ) { }
}
