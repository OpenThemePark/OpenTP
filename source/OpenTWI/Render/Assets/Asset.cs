namespace OpenTWI;

public class Asset
{
	public string Path { get; set; } = string.Empty;
	public static List<Asset> All { get; private set; } = new();
}
