using UnityEngine;
using UnityEngine.UI;

public class PatchUI : MonoBehaviour
{
    public Text messageText;
    public Slider totalSlider;
    public Text fileText;

    void OnEnable()
    {
        PatchEvents.OnMessage += OnMsg;
        PatchEvents.OnProgress += OnProgress;
        PatchEvents.OnFileProgress += OnFileProgress;
    }

    void OnDisable()
    {
        PatchEvents.OnMessage -= OnMsg;
        PatchEvents.OnProgress -= OnProgress;
        PatchEvents.OnFileProgress -= OnFileProgress;
    }

    void OnMsg(string msg)
    {
        if (messageText) messageText.text = msg;
    }

    void OnProgress(float p)
    {
        if (totalSlider) totalSlider.value = p;
    }

    void OnFileProgress(string file, float p)
    {
        if (fileText) fileText.text = $"{file}  {Mathf.RoundToInt(p * 100)}%";
    }
}
