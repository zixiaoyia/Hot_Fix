using System.IO;
using UnityEngine;

public static class PatchConfig
{
    public const string RemoteBase = "http://127.0.0.1:8000/";

    public static string RemoteServerRoot => Path.Combine(Application.dataPath, "../RemoteServer");

    public static string LuaRemoteRoot => RemoteBase + "luapkg/";
    public static string LuaLocalPersistent => Path.Combine(Application.persistentDataPath, "luapkg");
    public static string LuaLocalStreaming => Path.Combine(Application.streamingAssetsPath, "luapkg");

    public static string ABRemoteRoot => RemoteBase + "abpkg/";
    public static string ABLocalPersistent => Path.Combine(Application.persistentDataPath, "abpkg");
    public static string ABLocalStreaming => Path.Combine(Application.streamingAssetsPath, "abpkg");
}
