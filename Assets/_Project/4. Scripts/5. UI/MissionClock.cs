using TMPro;
using UnityEngine;

// Mission time left, top centre. Blinks red at the first warning and stays
// red from the final one.
public class MissionClock : MonoBehaviour
{
    [SerializeField] TMP_Text label;
    [SerializeField] Color normalColor = Color.white;
    [SerializeField] Color warningColor = new Color(1f, 0.25f, 0.2f);
    [Tooltip("How long the first warning blinks for.")]
    [SerializeField] float blinkFor = 6f;

    int shownSeconds = -1;

    void Update()
    {
        MissionManager mission = MissionManager.Instance;
        if (mission == null) return;

        int seconds = Mathf.CeilToInt(mission.TimeLeft);
        if (seconds != shownSeconds)
        {
            shownSeconds = seconds;
            label.text = $"{seconds / 60:00}:{seconds % 60:00}";
        }

        label.color = IsRed(mission) ? warningColor : normalColor;
    }

    bool IsRed(MissionManager mission)
    {
        float left = mission.TimeLeft;
        if (left <= mission.FinalWarningAt) return true;

        bool firstWarning = left <= mission.FirstWarningAt && left > mission.FirstWarningAt - blinkFor;
        return firstWarning && Mathf.Repeat(Time.time, 1f) < 0.5f;
    }
}