using UnityEngine;

public enum AlertTier { Covert, Searching, Engaged }

// How much the enemy force knows about the player, for the whole map.
//   Covert    - nobody knows you're here
//   Searching - an alarm went out but they've lost you
//   Engaged   - they know where you are
// The Director (day 3) only runs above Covert.
public class AlertState : MonoBehaviour
{
    public static AlertState Instance { get; private set; }

    [Header("Decay")]
    [Tooltip("Seconds without anyone seeing the player before Engaged drops to Searching.")]
    [SerializeField] float searchHoldTime = 15f;
    [Tooltip("Seconds in Searching with nothing happening before it drops back to Covert.")]
    [SerializeField] float coverTime = 45f;

    [Header("Noise")]
    [Tooltip("Layer the enemies are on, for finding who heard a noise.")]
    [SerializeField] LayerMask enemyMask;

    public AlertTier Tier { get; private set; } = AlertTier.Covert;
    public Vector3 LastKnownPosition { get; private set; }

    // Last sighting or alarm. The decay timers count from this.
    float lastActivity;
    public float TimeSinceActivity => Time.time - lastActivity;

    readonly Collider[] hits = new Collider[32];

    public static AlertTier Current => Instance != null ? Instance.Tier : AlertTier.Covert;

    void Awake()
    {
        Instance = this;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Update()
    {
        if (Tier == AlertTier.Engaged && TimeSinceActivity > searchHoldTime)
            SetTier(AlertTier.Searching);
        else if (Tier == AlertTier.Searching && TimeSinceActivity > coverTime)
            SetTier(AlertTier.Covert);
    }

    // ---- called from other scripts. Static and null-safe like RunStats, so
    // ---- a scene without an AlertState just ignores them.

    // Something loud happened. Never lowers the tier.
    public static void Raise(AlertTier tier, Vector3 where)
    {
        if (Instance != null) Instance.RaiseTo(tier, where);
    }

    // An enemy can see the player right now. Called from FieldOfView.
    public static void ReportSighting(Vector3 playerPos)
    {
        if (Instance != null) Instance.Sighted(playerPos);
    }

    // Gunshot or explosion. Enemies in range go and look where the sound came
    // from - they know where the NOISE was, not where you are. Only explosions
    // (loud = true) change the tier.
    public static void MakeNoise(Vector3 where, float radius, bool loud = false)
    {
        if (Instance != null && radius > 0f) Instance.Noise(where, radius, loud);
    }

    // ----

    void RaiseTo(AlertTier tier, Vector3 where)
    {
        if (tier == AlertTier.Covert) return;

        LastKnownPosition = where;
        lastActivity = Time.time;

        if (tier > Tier) SetTier(tier);
    }

    void Sighted(Vector3 playerPos)
    {
        // While Covert, being seen doesn't do anything by itself - the enemy
        // that saw you has to call it in, and you can stop that by killing it.
        // Once they're already looking for you, being seen is enough.
        if (Tier == AlertTier.Covert) return;

        LastKnownPosition = playerPos;
        lastActivity = Time.time;

        if (Tier == AlertTier.Searching) SetTier(AlertTier.Engaged);
    }

    void Noise(Vector3 where, float radius, bool loud)
    {
        int n = Physics.OverlapSphereNonAlloc(where, radius, hits, enemyMask);

        for (int i = 0; i < n; i++)
        {
            Enemy e = hits[i].GetComponentInParent<Enemy>();
            if (e != null) e.HearNoise(where);
        }

        if (loud) RaiseTo(AlertTier.Searching, where);
    }

    void SetTier(AlertTier next)
    {
        if (next == Tier) return;

        Debug.Log($"[Alert] {Tier} -> {next}");

        Tier = next;
        lastActivity = Time.time;   // the next decay counts from here

        if (next == AlertTier.Covert) StandDown();
    }

    // Back to Covert: clear the Alerted flag the alert call set. Before this,
    // nothing ever cleared it - an enemy alerted at minute one was still
    // alerted at minute ten.
    void StandDown()
    {
        // TODO day 3: use the live-enemy list instead. This only runs on the
        // rare drop back to Covert, so a Find is fine for now.
        foreach (Enemy e in FindObjectsByType<Enemy>())
            e.StandDown();
    }

    void OnDrawGizmos()
    {
        if (!Application.isPlaying || Tier == AlertTier.Covert) return;

        Gizmos.color = Tier == AlertTier.Engaged ? Color.red : Color.yellow;
        Gizmos.DrawWireSphere(LastKnownPosition, 1.5f);
        Gizmos.DrawLine(LastKnownPosition, LastKnownPosition + Vector3.up * 4f);
    }
}
