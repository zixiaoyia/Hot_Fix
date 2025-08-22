using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

public class PatchManager
{
    private class ProgressContext
    {
        public long TotalBytes;
        public long DownloadedBytes;
    }

    /// <summary>
    /// 热更入口
    /// </summary>
    public static async UniTask<bool> RunAsync()
    {
        PatchEvents.OnMessage?.Invoke("检查本地与远程清单…");

        var local = await LoadLocalManifestAsync();
        var remote = await LoadRemoteManifestAsync();

        if (remote == null)
        {
            PatchEvents.OnMessage?.Invoke("未获取到远程清单，跳过更新。");
            Debug.LogWarning("No remote manifest. Skip patch.");
            return false;
        }

        if (local != null && remote.resVersion <= local.resVersion)
        {
            var msg = $"资源已是最新。local={local.resVersion}, remote={remote.resVersion}";
            PatchEvents.OnMessage?.Invoke(msg);
            Debug.Log(msg);
            return false;
        }

        var plan = CalcDownloadList(local, remote);
        if (plan.Count == 0)
        {
            PatchEvents.OnMessage?.Invoke("无需下载，写入新清单。");
            await WriteManifestAsync(remote);
            PatchEvents.OnProgress?.Invoke(1f);
            return true;
        }

        var ok = await DownloadAllAsync(plan);
        if (!ok) return false;

        PatchEvents.OnMessage?.Invoke("写入新清单…");
        await WriteManifestAsync(remote);
        PatchEvents.OnMessage?.Invoke("热更完成！");
        PatchEvents.OnProgress?.Invoke(1f);
        return true;
    }

    #region 清单加载

    static async UniTask<Manifest> LoadLocalManifestAsync()
    {
        // 按优先级查找
        string[] paths = {
            Path.Combine(Application.persistentDataPath, "manifest.json"),
            Path.Combine(Application.streamingAssetsPath, "manifest.json")
        };

        foreach (var p in paths)
        {
            if (File.Exists(p))
                return ManifestUtil.LoadFromJson(await File.ReadAllTextAsync(p, Encoding.UTF8));
        }

        return null;
    }

    static async UniTask<Manifest> LoadRemoteManifestAsync()
    {
        var url = $"{PatchConfig.RemoteBase}/manifest.json?ts={System.DateTimeOffset.UtcNow.ToUnixTimeSeconds()}";
        using var req = UnityWebRequest.Get(url);
        req.timeout = 15;

        PatchEvents.OnMessage?.Invoke("请求远程清单…");
        await req.SendWebRequest();

        if (req.result != UnityWebRequest.Result.Success)
        {
            var err = $"获取远程清单失败: {req.error}";
            PatchEvents.OnMessage?.Invoke(err);
            Debug.LogError(err);
            return null;
        }

        return ManifestUtil.LoadFromJson(req.downloadHandler.text);
    }

    #endregion

    #region 下载计划计算

    static List<ManifestFile> CalcDownloadList(Manifest local, Manifest remote)
    {
        var need = new List<ManifestFile>();
        var dictLocal = local?.files?.ToDictionary(f => f.path, f => f) ?? new Dictionary<string, ManifestFile>();

        foreach (var rf in remote.files)
        {
            if (!dictLocal.TryGetValue(rf.path, out var lf) || !string.Equals(lf.md5, rf.md5, System.StringComparison.OrdinalIgnoreCase))
                need.Add(rf);
        }

        return need;
    }

    #endregion

    #region 下载逻辑

    static async UniTask<bool> DownloadAllAsync(List<ManifestFile> plan)
    {
        var tempRoot = Path.Combine(Application.persistentDataPath, "__tmp__");
        Directory.CreateDirectory(tempRoot);

        long totalBytes = plan.Sum(f =>
        {
            var tempPath = Path.Combine(tempRoot, f.path);
            long existed = File.Exists(tempPath) ? new FileInfo(tempPath).Length : 0;
            return Mathf.Max(0, (int)(f.size - existed));
        });

        var ctx = new ProgressContext { TotalBytes = totalBytes, DownloadedBytes = 0 };
        if (ctx.TotalBytes <= 0)
        {
            PatchEvents.OnMessage?.Invoke("所有文件均已存在，无需下载。");
            return true;
        }

        PatchEvents.OnMessage?.Invoke($"开始下载 {plan.Count} 个文件，总计 {ctx.TotalBytes} 字节…");
        PatchEvents.OnProgress?.Invoke(0f);

        int concurrency = 4;
        var queue = new Queue<ManifestFile>(plan);
        var tasks = new List<UniTask<bool>>();

        for (int i = 0; i < concurrency; i++)
        {
            tasks.Add(UniTask.Create(async () =>
            {
                while (true)
                {
                    ManifestFile file;
                    lock (queue)
                    {
                        if (queue.Count == 0) break;
                        file = queue.Dequeue();
                    }
                    if (!await DownloadOneAsync(file, tempRoot, ctx)) return false;
                }
                return true;
            }));
        }

        var results = await UniTask.WhenAll(tasks);
        if (results.Any(r => !r)) return false;

        foreach (var f in plan)
        {
            var tempPath = Path.Combine(tempRoot, f.path);
            if (!VerifyMD5(tempPath, f.md5))
            {
                PatchEvents.OnMessage?.Invoke($"MD5 不一致: {f.path}");
                return false;
            }

            string finalRoot, relativePath;
            if (f.IsLua)
            {
                finalRoot = PatchConfig.LuaLocalPersistent;
                relativePath = f.path.StartsWith("luapkg/") ? f.path["luapkg/".Length..] : f.path;
            }
            else if (f.IsAB)
            {
                finalRoot = PatchConfig.ABLocalPersistent;
                relativePath = f.path.StartsWith("abpkg/") ? f.path["abpkg/".Length..] : f.path;
            }
            else
            {
                finalRoot = Application.persistentDataPath;
                relativePath = Path.GetFileName(f.path);
            }

            var finalPath = Path.Combine(finalRoot, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(finalPath));

            if (File.Exists(finalPath)) File.Delete(finalPath);
            File.Move(tempPath, finalPath);
        }

        Directory.Delete(tempRoot, true);
        return true;
    }

    static async UniTask<bool> DownloadOneAsync(ManifestFile file, string tempRoot, ProgressContext ctx)
    {
        string url = $"{PatchConfig.RemoteBase}{file.path}";

        var tempPath = Path.Combine(tempRoot, file.path);
        Directory.CreateDirectory(Path.GetDirectoryName(tempPath));

        long existed = File.Exists(tempPath) ? new FileInfo(tempPath).Length : 0;
        long remaining = file.size - existed;
        if (remaining <= 0)
        {
            PatchEvents.OnFileProgress?.Invoke(file.path, 1f);
            return true;
        }

        const int maxRetry = 3;

        for (int attempt = 1; attempt <= maxRetry; attempt++)
        {
            using var req = UnityWebRequest.Get(url);
            if (existed > 0) req.SetRequestHeader("Range", $"bytes={existed}-");
            req.timeout = 20;
            req.downloadHandler = new DownloadHandlerBuffer();

            PatchEvents.OnMessage?.Invoke($"下载中: {file.path} (尝试 {attempt}/{maxRetry})");
            var op = req.SendWebRequest();
            long lastReportedBytes = 0;

            while (!op.isDone)
            {
                long bytesNow = (long)(req.downloadProgress * remaining);
                long delta = bytesNow - lastReportedBytes;
                if (delta > 0 && ctx.TotalBytes > 0)
                {
                    Interlocked.Add(ref ctx.DownloadedBytes, delta);
                    lastReportedBytes = bytesNow;

                    PatchEvents.OnFileProgress?.Invoke(file.path, Mathf.Clamp01((float)bytesNow / remaining));
                    PatchEvents.OnProgress?.Invoke(Mathf.Clamp01((float)ctx.DownloadedBytes / ctx.TotalBytes));
                }

                await UniTask.Yield();
            }

            if (req.result == UnityWebRequest.Result.Success)
            {
                var mode = (existed > 0 && req.responseCode == 206) ? FileMode.Append : FileMode.Create;
                using var fs = new FileStream(tempPath, mode, FileAccess.Write);
                fs.Write(req.downloadHandler.data, 0, req.downloadHandler.data.Length);

                long leftover = remaining - lastReportedBytes;
                if (leftover > 0 && ctx.TotalBytes > 0)
                    Interlocked.Add(ref ctx.DownloadedBytes, leftover);

                PatchEvents.OnFileProgress?.Invoke(file.path, 1f);
                PatchEvents.OnMessage?.Invoke($"下载完成: {file.path}");
                return true;
            }

            PatchEvents.OnMessage?.Invoke($"下载失败，重试中: {file.path} ({attempt}/{maxRetry}) - {req.error}");
            await UniTask.Delay(500 * attempt);
        }

        return false;
    }

    #endregion

    #region MD5 校验

    static bool VerifyMD5(string path, string expect)
    {
        using var md5 = MD5.Create();
        using var fs = File.OpenRead(path);
        var hash = md5.ComputeHash(fs);
        var s = System.BitConverter.ToString(hash).Replace("-", "");
        return string.Equals(s, expect, System.StringComparison.OrdinalIgnoreCase);
    }

    #endregion

    #region 写清单

    static async UniTask WriteManifestAsync(Manifest m)
    {
        var json = ManifestUtil.ToJson(m);

        string persistentRoot = Application.persistentDataPath;
        Directory.CreateDirectory(persistentRoot);

        string filePath = Path.Combine(persistentRoot, "manifest.json");
        await File.WriteAllTextAsync(filePath, json, Encoding.UTF8);

        Debug.Log($"[PatchManager] Manifest written to: {filePath}");
    }

    #endregion
}
