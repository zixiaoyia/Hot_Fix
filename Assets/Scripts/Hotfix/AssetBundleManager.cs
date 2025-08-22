using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// AssetBundle 管理器，支持优先加载 Persistent 路径
/// </summary>
public class AssetBundleManager : MonoSingleton<AssetBundleManager>
{
    private string _bundleRootPersistent;
    private string _bundleRootStreaming;
    private AssetBundleManifest _manifest;

    private readonly Dictionary<string, AssetBundle> _loadedBundles = new();
    private readonly Dictionary<string, int> _bundleRefCount = new();

    /// <summary>
    /// 初始化 AssetBundleManager
    /// </summary>
    /// <param name="persistentPath">Persistent 下 abpkg 根路径</param>
    /// <param name="streamingPath">StreamingAssets 下 abpkg 根路径</param>
    public void Init(string persistentPath, string streamingPath)
    {
        _bundleRootPersistent = persistentPath;
        _bundleRootStreaming = streamingPath;

        var mainABPath = GetBundlePath("ABs");
        if (string.IsNullOrEmpty(mainABPath) || !File.Exists(mainABPath))
        {
            Debug.LogError($"[ABManager] Main AssetBundle not found: {mainABPath}");
            return;
        }

        var mainAB = AssetBundle.LoadFromFile(mainABPath);
        _manifest = mainAB.LoadAsset<AssetBundleManifest>("AssetBundleManifest");
        mainAB.Unload(false);

        Debug.Log($"[ABManager] Init with path: persistent={_bundleRootPersistent}, streaming={_bundleRootStreaming}");
    }

    /// <summary>
    /// 获取某个 AssetBundle 的真实路径，优先 Persistent
    /// </summary>
    private string GetBundlePath(string bundleName)
    {
        string pathPersistent = Path.Combine(_bundleRootPersistent, bundleName);
        if (File.Exists(pathPersistent)) return pathPersistent;

        string pathStreaming = Path.Combine(_bundleRootStreaming, bundleName);
        if (File.Exists(pathStreaming)) return pathStreaming;

        return null;
    }

    /// <summary>
    /// 异步加载资源（泛型版本，C#调用）
    /// </summary>
    public IEnumerator LoadAssetAsync<T>(string bundleName, string assetName, System.Action<T> onLoaded) where T : Object
    {
        // 先加载依赖
        yield return LoadDependencies(bundleName);

        if (!_loadedBundles.ContainsKey(bundleName))
        {
            string fullPath = GetBundlePath(bundleName);
            if (string.IsNullOrEmpty(fullPath))
            {
                Debug.LogError($"[ABManager] Bundle not found: {bundleName}");
                yield break;
            }

            var abRequest = UnityWebRequestAssetBundle.GetAssetBundle(fullPath);
            yield return abRequest.SendWebRequest();

            if (abRequest.result != UnityWebRequest.Result.Success)
            {
                Debug.LogError($"[ABManager] Load bundle failed: {bundleName}, Error: {abRequest.error}");
                yield break;
            }

            var bundle = DownloadHandlerAssetBundle.GetContent(abRequest);
            _loadedBundles[bundleName] = bundle;
            _bundleRefCount[bundleName] = 1;
        }
        else
        {
            _bundleRefCount[bundleName]++;
        }

        var assetRequest = _loadedBundles[bundleName].LoadAssetAsync<T>(assetName);
        yield return assetRequest;

        onLoaded?.Invoke(assetRequest.asset as T);
    }

    /// <summary>
    /// Lua 调用的版本（返回 GameObject）
    /// </summary>
    public void LoadPrefabAsync(string bundleName, string assetName, System.Action<GameObject> onLoaded)
    {
        StartCoroutine(LoadAssetAsync<GameObject>(bundleName, assetName, prefab =>
        {
            if (prefab != null)
            {
                onLoaded?.Invoke(prefab);
            }
            else
            {
                Debug.LogError($"[ABManager] Prefab not found: {assetName} in {bundleName}");
                onLoaded?.Invoke(null);
            }
        }));
    }

    /// <summary>
    /// 加载依赖（同样优先 Persistent）
    /// </summary>
    private IEnumerator LoadDependencies(string bundleName)
    {
        if (_manifest == null)
        {
            Debug.LogError("[ABManager] Manifest not initialized.");
            yield break;
        }

        var dependencies = _manifest.GetAllDependencies(bundleName);
        foreach (var dep in dependencies)
        {
            if (_loadedBundles.ContainsKey(dep))
            {
                _bundleRefCount[dep]++;
                continue;
            }

            string depPath = GetBundlePath(dep);
            if (string.IsNullOrEmpty(depPath))
            {
                Debug.LogError($"[ABManager] Dependency not found: {dep}");
                continue;
            }

            var req = UnityWebRequestAssetBundle.GetAssetBundle(depPath);
            yield return req.SendWebRequest();

            if (req.result != UnityWebRequest.Result.Success)
            {
                Debug.LogError($"[ABManager] Load dependency failed: {dep}, Error: {req.error}");
                continue;
            }

            var depBundle = DownloadHandlerAssetBundle.GetContent(req);
            _loadedBundles[dep] = depBundle;
            _bundleRefCount[dep] = 1;
        }
    }

    /// <summary>
    /// 卸载 AssetBundle
    /// </summary>
    public void UnloadBundle(string bundleName, bool unloadAllLoadedObjects = false)
    {
        if (_loadedBundles.ContainsKey(bundleName))
        {
            _bundleRefCount[bundleName]--;
            if (_bundleRefCount[bundleName] <= 0)
            {
                _loadedBundles[bundleName].Unload(unloadAllLoadedObjects);
                _loadedBundles.Remove(bundleName);
                _bundleRefCount.Remove(bundleName);
            }

            foreach (var dep in _manifest.GetAllDependencies(bundleName))
            {
                UnloadBundle(dep, unloadAllLoadedObjects);
            }
        }
    }
}
