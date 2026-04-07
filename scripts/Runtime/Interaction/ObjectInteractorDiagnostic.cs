using Godot;

/// <summary>
/// Diagnostic script to test ObjectInteractor functionality.
/// Attach to Main node and check console output to verify system is working.
/// </summary>
public partial class ObjectInteractorDiagnostic : Node
{
	public override void _Ready()
	{
		GD.Print( "=== ObjectInteractor Diagnostic Start ===" );
		
		// Test 1: Check if LevelLoader exists
		var levelLoader = GetNode<LevelLoader>( "LevelLoader" );
		if ( levelLoader != null )
		{
			GD.Print( "[DIAG] ✓ LevelLoader found" );
		}
		else
		{
			GD.Print( "[DIAG] ✗ LevelLoader NOT found" );
			return;
		}

		// Test 2: Check if any ObjectInteractors were created
		var interactorCount = CountNodes<ObjectInteractor>( levelLoader );
		if ( interactorCount > 0 )
		{
			GD.Print( $"[DIAG] ✓ Found {interactorCount} ObjectInteractor nodes" );
		}
		else
		{
			GD.Print( "[DIAG] ✗ NO ObjectInteractor nodes found - check WadSubdirectoryLoader.cs attachment code" );
			return;
		}

		// Test 3: Check if any ObjectInteractors have meshes cached
		var meshStats = CountMeshesInInteractors( levelLoader );
		if ( meshStats.Item1 > 0 )
		{
			GD.Print( $"[DIAG] ✓ Total of {meshStats.Item1} meshes found across {meshStats.Item2} interactors" );
		}
		else
		{
			GD.Print( "[DIAG] ⚠ No meshes found in any interactors - check mesh structure or collection logic" );
		}

		// Test 4: Check if camera was set
		var cameraStats = CountInteractorsWithCamera( levelLoader );
		if ( cameraStats > 0 )
		{
			GD.Print( $"[DIAG] ✓ Camera set on {cameraStats} interactors" );
		}
		else
		{
			GD.Print( "[DIAG] ✗ Camera NOT set on any interactors - check EnableObjectInteraction call" );
		}

		GD.Print( "=== ObjectInteractor Diagnostic End ===" );
	}

	private int CountNodes<T>( Node root ) where T : Node
	{
		int count = 0;
		foreach ( var child in root.GetChildren() )
		{
			if ( child is T )
				count++;
			count += CountNodes<T>( child );
		}
		return count;
	}

	private (int, int) CountMeshesInInteractors( Node root )
	{
		int totalMeshes = 0;
		int interactorsWithMeshes = 0;

		foreach ( var child in root.GetChildren() )
		{
			if ( child is ObjectInteractor interactor )
			{
				// We can't directly access _allMeshes, but we can check GetChildren
				int meshCount = CountNodes<MeshInstance3D>( interactor.GetParent() ?? interactor );
				if ( meshCount > 0 )
				{
					totalMeshes += meshCount;
					interactorsWithMeshes++;
				}
			}
			var (meshes, interactors) = CountMeshesInInteractors( child );
			totalMeshes += meshes;
			interactorsWithMeshes += interactors;
		}

		return (totalMeshes, interactorsWithMeshes);
	}

	private int CountInteractorsWithCamera( Node root )
	{
		int count = 0;
		foreach ( var child in root.GetChildren() )
		{
			if ( child is ObjectInteractor interactor )
			{
				// Camera property is public, so we can test it
				if ( interactor.Camera != null )
					count++;
			}
			count += CountInteractorsWithCamera( child );
		}
		return count;
	}
}
