using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class ManifestFile
{
    public string path;
    public long size;
    public string md5;

    public bool IsLua => path.StartsWith("luapkg", StringComparison.OrdinalIgnoreCase);
    public bool IsAB => path.StartsWith("abpkg", StringComparison.OrdinalIgnoreCase);
}

[Serializable]
public class Manifest
{
    public string appVersion;
    public int resVersion;
    public List<ManifestFile> files = new();
}

public static class ManifestUtil
{
    public static Manifest LoadFromJson(string json) =>
        JsonUtility.FromJson<Manifest>(json);

    public static string ToJson(Manifest m) =>
        JsonUtility.ToJson(m);
}
