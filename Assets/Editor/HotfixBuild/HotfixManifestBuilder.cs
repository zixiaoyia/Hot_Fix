using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;

public class HotfixManifestBuilder
{
    private const string LuaSrc = "Assets/Lua";
    private const string ABSrc = "Assets/ABs";
    private const string StreamingRoot = "Assets/StreamingAssets";
    private const string ManifestName = "manifest.json";

    [MenuItem("Hotfix/Build Unified Manifest And Pack")]
    public static void BuildAll()
    {
        Directory.CreateDirectory(StreamingRoot);
        var manifest = new Manifest
        {
            appVersion = PlayerSettings.bundleVersion,
            resVersion = GetNextResVersion(Path.Combine(StreamingRoot, ManifestName))
        };

        AddFilesToManifest(manifest, LuaSrc, Path.Combine(StreamingRoot, "luapkg"), "luapkg");
        AddFilesToManifest(manifest, ABSrc, Path.Combine(StreamingRoot, "abpkg"), "abpkg");

        var manifestPath = Path.Combine(StreamingRoot, ManifestName);
        using (var fs = new FileStream(manifestPath, FileMode.Create, FileAccess.Write))
        using (var sw = new StreamWriter(fs, new UTF8Encoding(false)))
        {
            sw.Write(ManifestUtil.ToJson(manifest));
        }

        AssetDatabase.Refresh();
        Debug.Log($"Unified manifest built at {manifestPath}, resVersion={manifest.resVersion}");
    }

    private static void AddFilesToManifest(Manifest manifest, string srcRoot, string dstRoot, string prefix)
    {
        if (!Directory.Exists(srcRoot))
        {
            Debug.LogWarning($"Source folder not found: {srcRoot}");
            return;
        }

        Directory.CreateDirectory(dstRoot);

        foreach (var file in Directory.GetFiles(srcRoot, "*.*", SearchOption.AllDirectories))
        {
            if (file.EndsWith(".meta")) continue;

            var rel = file.Replace("\\", "/").Replace(srcRoot + "/", "");
            var dst = Path.Combine(dstRoot, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(dst));
            File.Copy(file, dst, true);

            var bytes = File.ReadAllBytes(dst);
            manifest.files.Add(new ManifestFile
            {
                path = $"{prefix}/{rel}",
                size = bytes.Length,
                md5 = CalcMD5(bytes)
            });
        }
    }

    private static int GetNextResVersion(string manifestPath)
    {
        if (!File.Exists(manifestPath)) return 1;
        var json = File.ReadAllText(manifestPath, Encoding.UTF8);
        var last = ManifestUtil.LoadFromJson(json);
        return last.resVersion + 1;
    }

    private static string CalcMD5(byte[] data)
    {
        using var md5 = MD5.Create();
        var hash = md5.ComputeHash(data);
        return System.BitConverter.ToString(hash).Replace("-", "");
    }
}
