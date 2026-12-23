using TMPro;
using UnityEngine;

// Under the clock: how much the enemies know. Hidden while Covert. An outpost
// alarm that's about to go off takes over the label until it does.
[RequireComponent(typeof(CanvasGroup))]
public class AlertLabel : MonoBehaviour
{
    [SerializeField] TMP_Text label;
    [SerializeField] Color searchingColor = new Color(1f, 0.8f, 0.2f);
    [SerializeField] Color engagedColor = new Color(1f, 0.25f, 0.2f);

    CanvasGroup group;

    void Awake()
    {
        group = GetComponent<CanvasGroup>();
        group.alpha = 0f;
    }

    void Update()
    {
        AlertTier tier = AlertState.Current;
        float alarm = NextAlarm();

        group.alpha = alarm > 0f || tier != AlertTier.Covert ? 1f : 0f;

        if (alarm > 0f)
        {
            label.text = $"ALARM IN {Mathf.CeilToInt(alarm)}";
            label.color = engagedColor;
        }
        else if (tier == AlertTier.Engaged)
        {
            label.text = "ENGAGED";
            label.color = engagedColor;
        }
        else if (tier == AlertTier.Searching)
        {
            label.text = "SEARCHING";
            label.color = searchingColor;
        }
    }

    // Seconds until the first alarm, or -1 if none is counting.
    float NextAlarm()
    {
        if (MissionManager.Instance == null) return -1f;

        float next = -1f;
        foreach (MissionObjective o in MissionManager.Instance.Objectives)
        {
            float t = o.AlarmCountdown;
            if (t > 0f && (next < 0f || t < next)) next = t;
        }
        return next;
    }
}