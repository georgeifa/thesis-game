using UnityEngine;

public enum AlertTier { Covert, Searching, Engaged }

// One per scene. Holds how much the enemies know about the player.
public class AlertState : MonoBehaviour
{
    public static AlertState Instance { get; private set; }

    [SerializeField] private float searchHoldTime = 15f;  // Engaged -> Searching after this long with no news
    [SerializeField] private float coverTime = 45f;       // Searching -> Covert after this long
    [SerializeField] private LayerMask enemyMask;
    [Tooltip("Allies this close to an enemy that gets hit or killed go to where the shot came from.")]
    [SerializeField] private float shoutRadius = 15f;

    public AlertTier Tier { get; private set; } = AlertTier.Covert;
    public Vector3 LastKnownPosition { get; private set; }
    public float TimeSinceActivity => Time.time - lastActivity;

    // Safe to call from anywhere, even with no AlertState in the scene
    public static AlertTier Current => Instance != null ? Instance.Tier : AlertTier.Covert;

    private float lastActivity;
    private Collider[] noiseBuffer = new Collider[32]; // TODO: bump if big fights miss enemies

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("Two AlertStates in the scene, removing this one");
            Destroy(this);
            return;
        }

        Instance = this;
        lastActivity = Time.time;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        // Calm down one step at a time if nothing happens
        if (Tier == AlertTier.Engaged && TimeSinceActivity > searchHoldTime)
            SetTier(AlertTier.Searching);
        else if (Tier == AlertTier.Searching && TimeSinceActivity > coverTime)
            SetTier(AlertTier.Covert);
    }

    // Objectives, alarm calls, extraction. Only ever goes up.
    public static void Raise(AlertTier tier, Vector3 where)
    {
        if (Instance == null || tier == AlertTier.Covert) return;
        Instance.RaiseTo(tier, where);
    }

    // A running loud objective keeps the map at its tier. The antenna doesn't
    // stop broadcasting just because nobody is looking at you right now.
    public static void Sustain(AlertTier tier)
    {
        if (Instance == null || tier == AlertTier.Covert) return;

        if (Instance.Tier < tier) Instance.SetTier(tier);
        if (Instance.Tier == tier) Instance.lastActivity = Time.time;
    }

    // FOV calls this every check it can see the player.
    // While covert a sighting alone does nothing - a spotter has to call it in.
    public static void ReportSighting(Vector3 playerPos)
    {
        if (Instance == null || Instance.Tier == AlertTier.Covert) return;

        Instance.LastKnownPosition = playerPos;
        Instance.lastActivity = Time.time;

        if (Instance.Tier == AlertTier.Searching)
            Instance.SetTier(AlertTier.Engaged);
    }

    // Gunshots, explosions. Enemies in range go and look.
    // Loud ones also put the whole map on Searching.
    public static void MakeNoise(Vector3 where, float radius, bool loud = false)
    {
        if (Instance == null) return;

        int count = Physics.OverlapSphereNonAlloc(where, radius, Instance.noiseBuffer, Instance.enemyMask);
        for (int i = 0; i < count; i++)
        {
            Enemy enemy = Instance.noiseBuffer[i].GetComponentInParent<Enemy>();
            if (enemy != null) enemy.HearNoise(where);
        }

        if (loud) Instance.RaiseTo(AlertTier.Searching, where);
    }

    // An enemy was hit or killed. The ones around it saw where that came from
    // and go there - so a group can't be picked off one at a time from out
    // of earshot. Only the victim shouts: the allies it wakes don't shout
    // again, or one shot would spread across the whole map. No tier change -
    // this is still the noise rung of the ladder.
    public static void Shout(Enemy victim, Vector3 source)
    {
        if (Instance == null || victim == null) return;

        int count = Physics.OverlapSphereNonAlloc(victim.transform.position, Instance.shoutRadius,
                                                  Instance.noiseBuffer, Instance.enemyMask);
        for (int i = 0; i < count; i++)
        {
            Enemy ally = Instance.noiseBuffer[i].GetComponentInParent<Enemy>();
            if (ally != null && ally != victim) ally.InvestigateAt(source);
        }
    }

    private void RaiseTo(AlertTier tier, Vector3 where)
    {
        LastKnownPosition = where;
        lastActivity = Time.time;

        if (tier > Tier) SetTier(tier);
    }

    private void SetTier(AlertTier tier)
    {
        Debug.Log($"[Alert] {Tier} -> {tier}");
        Tier = tier;
        lastActivity = Time.time;
    }

    private void OnDrawGizmos()
    {
        if (!Application.isPlaying || Tier == AlertTier.Covert) return;

        Gizmos.color = Tier == AlertTier.Engaged ? Color.red : Color.yellow;
        Gizmos.DrawWireSphere(LastKnownPosition, 1.5f);
        Gizmos.DrawLine(LastKnownPosition, LastKnownPosition + Vector3.up * 4f);
    }
}