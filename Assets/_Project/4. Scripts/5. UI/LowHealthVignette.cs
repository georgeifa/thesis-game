using UnityEngine;
using UnityEngine.UI;

// Blood around the screen. Starts where the regen stops and gets stronger the
// lower the health is, so it fades by itself as the player heals.
[RequireComponent(typeof(Image))]
public class LowHealthVignette : MonoBehaviour
{
    [SerializeField] PlayerHealthManager health;
    [SerializeField] PlayerRecovery recovery;

    [Range(0f, 1f)]
    [SerializeField] float maxAlpha = 0.9f;
    [SerializeField] float fadeSpeed = 2f;

    Image image;

    void Awake()
    {
        image = GetComponent<Image>();
        SetAlpha(0f);
    }

    void Update()
    {
        // 0 at the regen cap, 1 at no health
        float strength = Mathf.InverseLerp(recovery.RegenCap, 0f, health.HealthFraction);
        SetAlpha(Mathf.MoveTowards(image.color.a, strength * maxAlpha, fadeSpeed * Time.deltaTime));
    }

    void SetAlpha(float alpha)
    {
        Color color = image.color;
        color.a = alpha;
        image.color = color;
    }
}