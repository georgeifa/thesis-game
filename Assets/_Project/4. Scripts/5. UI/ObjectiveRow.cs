using TMPro;
using UnityEngine;
using UnityEngine.UI;

// One line of the objective list: checkbox, name, progress.
public class ObjectiveRow : MonoBehaviour
{
    [SerializeField] Image box;
    [SerializeField] Image mark;
    [SerializeField] TMP_Text title;
    [SerializeField] TMP_Text progress;

    [Header("Marks")]
    [SerializeField] Sprite tick;
    [SerializeField] Sprite cross;

    [Header("Colours")]
    [SerializeField] Color openColor = Color.white;
    [SerializeField] Color lockedColor = new Color(1f, 1f, 1f, 0.35f);
    [SerializeField] Color doneColor = new Color(1f, 1f, 1f, 0.6f);
    [SerializeField] Color failedColor = new Color(1f, 0.25f, 0.2f);

    // Moves everything but the progress, which stays lined up on the right.
    public void Indent(float amount)
    {
        Vector2 shift = new Vector2(amount, 0f);
        box.rectTransform.anchoredPosition += shift;
        mark.rectTransform.anchoredPosition += shift;
        title.rectTransform.anchoredPosition += shift;
    }

    public void Show(string titleText, string progressText, ObjectiveState state)
    {
        bool done = state == ObjectiveState.Completed;
        bool failed = state == ObjectiveState.Failed;

        Color color = openColor;
        if (state == ObjectiveState.Locked) color = lockedColor;
        if (done) color = doneColor;
        if (failed) color = failedColor;

        title.text = titleText;
        title.fontStyle = done ? FontStyles.Strikethrough : FontStyles.Normal;
        progress.text = progressText;

        mark.enabled = done || failed;
        if (mark.enabled) mark.sprite = done ? tick : cross;

        box.color = color;
        mark.color = color;
        title.color = color;
        progress.color = color;
    }
}