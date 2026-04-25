namespace OpenTP;

public partial class TextureFile
{
	struct D4Coefficients
	{
		public float H0, H1, H2, H3;
		public float G0, G1, G2, G3;
		public float IH0, IH1, IH2, IH3;
		public float IG0, IG1, IG2, IG3;

		public D4Coefficients( float scale = 1.0f )
		{
			double s3 = Math.Sqrt( 3.0 );
			double denom = 4 * Math.Sqrt( 2.0 );

			H0 = (float)((1 + s3) / denom) * scale;
			H1 = (float)((3 + s3) / denom) * scale;
			H2 = (float)((3 - s3) / denom) * scale;
			H3 = (float)((1 - s3) / denom) * scale;

			G0 = H3;
			G1 = -H2;
			G2 = H1;
			G3 = -H0;

			IH0 = H2;
			IH1 = G2;
			IH2 = H0;
			IH3 = G0;

			IG0 = H3;
			IG1 = G3;
			IG2 = H1;
			IG3 = G1;
		}
	}
}
