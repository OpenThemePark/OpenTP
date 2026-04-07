namespace OpenTWI.ModKit;

[System.AttributeUsage( AttributeTargets.Class, Inherited = false, AllowMultiple = true )]
internal sealed class HandlesExtensionAttribute : Attribute
{
	public readonly string Extension;

	public HandlesExtensionAttribute( string extension )
	{
		Extension = extension;
	}
}
