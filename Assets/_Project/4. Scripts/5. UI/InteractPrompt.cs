using TMPro;
using UnityEngine;

// One prompt: the key and what it does.
[RequireComponent(typeof(CanvasGroup))]
public class InteractPrompt : MonoBehaviour
{
    [SerializeField] TMP_Text key;
    [SerializeField] TMP_Text label;
    [Range(0f, 1f)]
    [SerializeField] float outOfReachAlpha = 0.4f;

    CanvasGroup group;

    void Awake()
    {
        group = GetComponent<CanvasGroup>();
    }

    public void Show(string keyName, string text, bool inReach)
    {
        key.text = keyName;
        label.text = text;
        group.alpha = inReach ? 1f : outOfReachAlpha;
    }
}