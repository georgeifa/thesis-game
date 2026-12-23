using UnityEngine;
using UnityEngine.UI;

// Small bar above the player. Shows during a fight or while health is
// changing, and stays out of the way the rest of the time.
[DefaultExecutionOrder(200)]   // after the camera has moved, or the bar trails behind
[RequireComponent(typeof(CanvasGroup))]
public class PlayerHealthBar : MonoBehaviour
{
    [Header("Links")]
    [SerializeField] PlayerHealthManager health;
    [SerializeField] PlayerRecovery recovery;
    [SerializeField] Image healthFill;
    [SerializeField] Image lostFill;

    [Header("Placement")]
    [SerializeField] float heightAbovePlayer = 2.3f;

    [Header("Visibility")]
    [Tooltip("Stays up this long after the last change, so a stim used after a fight is still seen.")]
    [SerializeField] float showAfterChange = 2f;
    [SerializeField] float fadeSpeed = 5f;

    [Header("Lost health")]
    [SerializeField] float lostDelay = 0.4f;
    [SerializeField] float lostShrinkSpeed = 0.8f;

    [Header("Low health")]
    [Range(0f, 1f)]
    [SerializeField] float pulseBelow = 0.25f;
    [SerializeField] float pulseSpeed = 8f;
    [SerializeField] float pulseSize = 0.12f;

    CanvasGroup group;
    Camera cam;
    float lastHealth = 1f;
    float lastChangeTime = -999f;
    float lastHitTime = -999f;

    void Awake()
    {
        group = GetComponent<CanvasGroup>();
        group.alpha = 0f;
    }

    void Start()
    {
        cam = Camera.main;
    }

    void LateUpdate()
    {
        float current = health.HealthFraction;

        if (current != lastHealth)
        {
            if (current < lastHealth) lastHitTime = Time.time;
            lastChangeTime = Time.time;
            lastHealth = current;
        }

        UpdateFills(current);
        UpdateFade();
        UpdatePulse(current);

        transform.position = cam.WorldToScreenPoint(health.transform.position + Vector3.up * heightAbovePlayer);
    }

    // White drops at once, red stays for a moment and then catches up.
    void UpdateFills(float current)
    {
        healthFill.fillAmount = current;

        if (current >= lostFill.fillAmount)
            lostFill.fillAmount = current;
        else if (Time.time > lastHitTime + lostDelay)
            lostFill.fillAmount = Mathf.MoveTowards(lostFill.fillAmount, current, lostShrinkSpeed * Time.deltaTime);
    }

    void UpdateFade()
    {
        bool show = !health.IsDead
                 && (recovery.InCombat || Time.time < lastChangeTime + showAfterChange);

        group.alpha = Mathf.MoveTowards(group.alpha, show ? 1f : 0f, fadeSpeed * Time.deltaTime);
    }

    void UpdatePulse(float current)
    {
        float scale = 1f;
        if (current < pulseBelow)
            scale += Mathf.Abs(Mathf.Sin(Time.time * pulseSpeed * 0.5f)) * pulseSize;

        transform.localScale = Vector3.one * scale;
    }
}