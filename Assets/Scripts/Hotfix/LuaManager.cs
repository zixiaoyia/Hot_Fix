using System.IO;
using UnityEngine;
using XLua;

public static class LuaManager
{
    private static LuaEnv luaEnv;

    /// <summary>
    /// 初始化 Lua 环境
    /// </summary>
    public static void Init()
    {
        luaEnv = new LuaEnv();
        luaEnv.AddLoader(CustomLoader);
    }

    /// <summary>
    /// 自定义 Loader：优先加载 Persistent 下的热更文件
    /// </summary>
    private static byte[] CustomLoader(ref string filepath)
    {
        string relativePath = filepath.Replace('.', '/') + ".lua";

        string persistentPath = Path.Combine(PatchConfig.LuaLocalPersistent, relativePath);
        if (File.Exists(persistentPath))
        {
            return File.ReadAllBytes(persistentPath);
        }

        string streamingPath = Path.Combine(PatchConfig.LuaLocalStreaming, relativePath);
        if (File.Exists(streamingPath))
        {
            return File.ReadAllBytes(streamingPath);
        }

        Debug.LogWarning($"Lua 脚本未找到: {filepath}");
        return null;
    }

    /// <summary>
    /// 执行 Lua 文件
    /// </summary>
    public static void DoFile(string filepath)
    {
        luaEnv?.DoString($"require('{filepath}')");
    }

    /// <summary>
    /// Tick LuaEnv
    /// </summary>
    public static void Tick()
    {
        luaEnv?.Tick();
    }

    /// <summary>
    /// 清理
    /// </summary>
    public static void Dispose()
    {
        luaEnv?.Dispose();
        luaEnv = null;
    }
}
