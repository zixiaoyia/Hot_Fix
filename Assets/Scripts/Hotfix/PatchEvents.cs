using System;

public static class PatchEvents
{
    /// <summary>状态提示，如：开始检查/下载完成/重试中…</summary>
    public static Action<string> OnMessage;

    /// <summary>总进度（0~1），按“需要下载的总字节”实时累计</summary>
    public static Action<float> OnProgress;

    /// <summary>单文件进度（0~1）</summary>
    public static Action<string, float> OnFileProgress;
}
