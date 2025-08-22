using UnityEditor;
using UnityEngine;
using System.IO;

public class ABBuilder
{
    [MenuItem("Hotfix/Build AssetBundles")]
    public static void BuildAB()
    {
        string outRoot = Path.Combine(Application.dataPath, "ABs");

        if (!Directory.Exists(outRoot))
            Directory.CreateDirectory(outRoot);

        BuildPipeline.BuildAssetBundles(
            outRoot,
            BuildAssetBundleOptions.ChunkBasedCompression,
            EditorUserBuildSettings.activeBuildTarget
        );

        Debug.Log($"[Hotfix] AssetBundles built! Output: {outRoot}");
    }
}
