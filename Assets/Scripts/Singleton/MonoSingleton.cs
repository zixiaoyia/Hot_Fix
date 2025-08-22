using UnityEngine;

[DisallowMultipleComponent]
public class MonoSingleton<T> : MonoBehaviour where T : MonoSingleton<T>
{
    private static T _instance;
    private static bool _isQuitting = false;
    private static readonly object _lock = new();

    protected MonoSingleton() { }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _instance = null;
        _isQuitting = false;
    }

    public static T Instance
    {
        get
        {
            if (_isQuitting)
            {
                Debug.LogWarning($"[{typeof(T).Name}] 应用正在退出，返回 null。");
                return null;
            }

            if (_instance != null) return _instance;

            lock (_lock)
            {
                if (_instance != null) return _instance;

#if UNITY_2022_2_OR_NEWER
                _instance = FindAnyObjectByType<T>();
#else
                _instance = Object.FindObjectOfType<T>();
#endif

                if (_instance == null)
                {
                    var go = new GameObject(typeof(T).Name);
                    _instance = go.AddComponent<T>();
                }

                DontDestroyOnLoad(_instance.gameObject);
                return _instance;
            }
        }
    }

    protected virtual void Awake()
    {
        if (_isQuitting) return;

        if (_instance != null && _instance != this)
        {
            Debug.LogWarning($"场景中存在多个 {typeof(T).Name} 实例，销毁多余实例。");
            Destroy(gameObject);
            return;
        }

        _instance = (T)this;
        DontDestroyOnLoad(gameObject);
    }

    protected virtual void OnApplicationQuit()
    {
        _isQuitting = true;
    }

    protected virtual void OnDestroy()
    {
        if (_instance == this)
            _instance = null;
    }
}
