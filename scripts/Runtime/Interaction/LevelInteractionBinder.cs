using Godot;

internal sealed class LevelInteractionBinder
{
	public int Bind(
		Node root,
		Camera3D camera,
		Control? contextMenuParent,
		AnimationDebugWindow? animationWindow,
		ILevelAnimationService animations )
	{
		int count = 0;
		BindRecursive( root, camera, contextMenuParent, animationWindow, animations, ref count );
		return count;
	}

	private static void BindRecursive(
		Node node,
		Camera3D camera,
		Control? contextMenuParent,
		AnimationDebugWindow? animationWindow,
		ILevelAnimationService animations,
		ref int count )
	{
		if ( node is ObjectInteractor interactor )
		{
			interactor.Camera = camera;
			interactor.ContextMenuParent = contextMenuParent;
			interactor.Animations = animations;
			interactor.AnimationWindow = animationWindow;
			count++;
			GD.Print( $"[LevelLoader] Set camera on interactor: {node.GetParent()?.Name}" );
		}

		foreach ( var child in node.GetChildren() )
			BindRecursive( child, camera, contextMenuParent, animationWindow, animations, ref count );
	}
}
