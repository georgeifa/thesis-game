using TMPro;
using UnityEngine;

// One "!" or "?" with an arrow that only shows at the edge of the screen.
public class EnemyMarker : MonoBehaviour
{
    [SerializeField] TMP_Text symbol;
    [Tooltip("Empty object in the middle of the marker. The arrow is its child, off to the right.")]
    [SerializeField] RectTransform arrowPivot;

    public void Show(string text, Color color)
    {
        symbol.text = text;
        symbol.color = color;
    }

    public void PointAt(bool showArrow, float angle)
    {
        arrowPivot.gameObject.SetActive(showArrow);
        arrowPivot.localRotation = Quaternion.Euler(0f, 0f, angle);
    }
}