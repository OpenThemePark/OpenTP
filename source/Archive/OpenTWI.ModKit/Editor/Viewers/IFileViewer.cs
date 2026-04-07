using Veldrid;

namespace OpenTWI.ModKit;

internal interface IFileViewer
{
	TextureView GetIcon();
	void DrawPreview();
}
