using System.IO;
using System.Net.Http;
using Cysharp.Threading.Tasks;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 同步热更包到远程服务器目录或真实服务器
/// 支持本地同步（默认）和 HTTP 上传模式
/// </summary>
public static class HotfixServerSync
{
    private static readonly string srcRoot = Application.streamingAssetsPath;

    private static readonly string localDstRoot = PatchConfig.RemoteServerRoot;

    public static bool UseRemoteServer = false;

    public static string RemoteUploadBase = PatchConfig.RemoteBase;

    [MenuItem("Hotfix/Sync All Packages To RemoteServer")]
    public static void SyncAll()
    {
        if (!Directory.Exists(srcRoot))
        {
            Debug.LogWarning($"[Hotfix] Source not found: {srcRoot}");
            return;
        }

        if (UseRemoteServer)
        {
            Debug.Log("[Hotfix] 使用远程服务器上传模式…");
            UploadAllToRemote().Forget();
        }
        else
        {
            SyncAllLocal();
        }
    }

    private static void SyncAllLocal()
    {
        if (!Directory.Exists(localDstRoot))
            Directory.CreateDirectory(localDstRoot);

        CopyDirectory(srcRoot, localDstRoot);
        AssetDatabase.Refresh();

        Debug.Log($"[Hotfix] 本地同步完成！\nFrom: {srcRoot}\nTo:   {localDstRoot}");
    }

    private static async UniTaskVoid UploadAllToRemote()
    {
        using var client = new HttpClient();
        foreach (var file in Directory.GetFiles(srcRoot, "*.*", SearchOption.AllDirectories))
        {
            if (file.EndsWith(".meta")) continue;

            string relative = file.Replace("\\", "/").Replace(srcRoot.Replace("\\", "/") + "/", "");
            string url = $"{RemoteUploadBase}{relative}";

            byte[] data = File.ReadAllBytes(file);
            using var content = new ByteArrayContent(data);

            var resp = await client.PutAsync(url, content);

            if (!resp.IsSuccessStatusCode)
            {
                Debug.LogError($"[Hotfix] 上传失败: {relative}, 状态码: {resp.StatusCode}");
            }
            else
            {
                Debug.Log($"[Hotfix] 上传完成: {relative}");
            }
        }
    }

    private static void CopyDirectory(string srcDir, string dstDir)
    {
        Directory.CreateDirectory(dstDir);

        foreach (var file in Directory.GetFiles(srcDir))
        {
            if (file.EndsWith(".meta")) continue;

            var fileName = Path.GetFileName(file);
            var dstPath = Path.Combine(dstDir, fileName);
            File.Copy(file, dstPath, true);
        }

        foreach (var dir in Directory.GetDirectories(srcDir))
        {
            var dirName = Path.GetFileName(dir);
            var dstPath = Path.Combine(dstDir, dirName);
            CopyDirectory(dir, dstPath);
        }
    }
}
