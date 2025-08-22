using System.IO;
using UnityEngine;

public class AppStart : MonoBehaviour
{
    async void Start()
    {
        Application.runInBackground = true;

        var patched = await PatchManager.RunAsync();

        string persistentPath = Path.Combine(Application.persistentDataPath, "abpkg");
        string streamingPath = Path.Combine(Application.streamingAssetsPath, "abpkg");

        AssetBundleManager.Instance.Init(persistentPath, streamingPath);

        LuaManager.Init();
        LuaManager.DoFile("main");

        Debug.Log($"Hotfix finished: {patched}");
    }

    void OnDestroy()
    {
        LuaManager.Dispose();
    }
}
