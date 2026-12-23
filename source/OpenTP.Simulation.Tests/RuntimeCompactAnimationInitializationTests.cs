using System.IO;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class RuntimeCompactAnimationInitializationTests
{
    [Fact]
    public void UnrequestedTransformSidecarDoesNotReplaceBaseMeshAtBind()
    {
        string repoRoot = FindRepositoryRoot();
        string sourcePath = Path.Combine(
            repoRoot,
            "scripts",
            "Runtime",
            "Loading",
            "LevelLoader.CompactAnimation.cs");
        string source = File.ReadAllText(sourcePath);
        string methodBody = ExtractMethodBody(source, "private void InitializeBoundAnimationState(");

        int guardIndex = methodBody.IndexOf("if ( state.IsPlaying )", System.StringComparison.Ordinal);
        bool guarded = false;
        if (guardIndex >= 0)
        {
            int rebuildIndex = methodBody.IndexOf("RebuildTransformAnimatedMesh( state, 0 );", guardIndex, System.StringComparison.Ordinal);
            int closeBraceIndex = methodBody.IndexOf('}', guardIndex);
            guarded = rebuildIndex > guardIndex && closeBraceIndex > rebuildIndex;
        }

        Assert.True(
            guarded,
            "A non-playing companion is bound to the shared model mesh; frame-zero rebuilding must occur only when that animation is actually playing.");
    }

    [Fact]
    public void TerrainBrightnessRefreshDoesNotApplyAnUnrequestedTransformPose()
    {
        string repoRoot = FindRepositoryRoot();
        string sourcePath = Path.Combine(
            repoRoot,
            "scripts",
            "Runtime",
            "Loading",
            "LevelLoader.TileFloor.cs");
        string source = File.ReadAllText(sourcePath);
        string methodBody = ExtractMethodBody(source, "private bool TryRefreshAnimatedTerrainBrightness(");

        const string poseGuard = "bool hasRequestedTransformPose";
        int guardIndex = methodBody.IndexOf(poseGuard, System.StringComparison.Ordinal);
        bool guarded = false;
        if (guardIndex >= 0)
        {
            int inactiveCheck = methodBody.IndexOf("if ( !hasRequestedTransformPose )", guardIndex, System.StringComparison.Ordinal);
            int baseRebuild = inactiveCheck >= 0
                ? methodBody.IndexOf("RebuildStaticCompactMeshWithBrightness( anim );", inactiveCheck, System.StringComparison.Ordinal)
                : -1;
            int inactiveReturn = baseRebuild >= 0
                ? methodBody.IndexOf("return true;", baseRebuild, System.StringComparison.Ordinal)
                : -1;
            int animationRebuild = inactiveReturn >= 0
                ? methodBody.IndexOf("RebuildTransformAnimatedMesh( anim, (float)anim.CurrentTimeTicks );", inactiveReturn, System.StringComparison.Ordinal)
                : -1;
            int playing = methodBody.IndexOf("anim.IsPlaying", guardIndex, System.StringComparison.Ordinal);
            int completed = methodBody.IndexOf("anim.HasCompleted", guardIndex, System.StringComparison.Ordinal);
            int currentTime = methodBody.IndexOf("anim.CurrentTimeTicks > 0.0001", guardIndex, System.StringComparison.Ordinal);
            int seek = methodBody.IndexOf("anim.LastSeekFraction >= 0f", guardIndex, System.StringComparison.Ordinal);
            bool includesState = playing > guardIndex && completed > guardIndex && currentTime > guardIndex && seek > guardIndex &&
                playing < inactiveCheck && completed < inactiveCheck && currentTime < inactiveCheck && seek < inactiveCheck;
            guarded = includesState && inactiveCheck > guardIndex && baseRebuild > inactiveCheck && inactiveReturn > baseRebuild && animationRebuild > inactiveReturn;
        }

        Assert.True(
            guarded,
            "Terrain-brightness refresh must retain the base pose when a transform companion has neither played nor been explicitly sought.");
    }

    private static string FindRepositoryRoot()
    {
        foreach (string start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            for (var directory = new DirectoryInfo(start); directory is not null; directory = directory.Parent)
            {
                string candidate = Path.Combine(
                    directory.FullName,
                    "scripts",
                    "Runtime",
                    "Loading",
                    "LevelLoader.CompactAnimation.cs");
                if (File.Exists(candidate))
                    return directory.FullName;
            }
        }

        throw new DirectoryNotFoundException("Could not locate the OpenTPI repository root from the test process.");
    }

    private static string ExtractMethodBody(string source, string signature)
    {
        int signatureIndex = source.IndexOf(signature, System.StringComparison.Ordinal);
        Assert.True(signatureIndex >= 0, $"Could not find method signature: {signature}");

        int openBrace = source.IndexOf('{', signatureIndex);
        Assert.True(openBrace >= 0, $"Could not find method body for: {signature}");

        int depth = 0;
        for (int index = openBrace; index < source.Length; index++)
        {
            if (source[index] == '{')
                depth++;
            else if (source[index] == '}' && --depth == 0)
                return source.Substring(openBrace, index - openBrace + 1);
        }

        throw new InvalidDataException($"Unterminated method body for: {signature}");
    }
}
