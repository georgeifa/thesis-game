using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;

public enum PadState { Locked, Idle, Malfunction, Ready, Teleporting }

// The way off the planet.
//
// Not a MissionObjective, deliberately. Its states don't map onto
// Dormant/Active/Completed/Failed, and it must not sit in the objective list
// where EndMission would mark it Failed - "you didn't extract" isn't a missed
// objective, it's how the run ended.
//
// The thing that makes it not a HoldZone: the malfunction timer runs whether
// or not the player is standing there. The pad is doing the work, not the
// player. So you activate it, go and fight somewhere else, and come back - and
// the return trip is the tense part instead of the standing.
[RequireComponent(typeof(RespawnSequence))]
public class ExtractionPad : MonoBehaviour, IInteractable
{
    [Header("Timing")]
    [Tooltip("How long the pad takes to come good after you call it. You do NOT have to stay.")]
    [SerializeField] float malfunctionTime = 45f;
    [Tooltip("How long it stays Ready with nobody on it before dropping back to Idle.")]
    [SerializeField] float readyWindow = 30f;
    [Tooltip("He walks to the middle first. If something's in the way it starts after this long anyway.")]
    [SerializeField] float maxWalkTime = 4f;

    [Header("Zone")]
    [SerializeField] float radius = 5f;

    [Header("Force field")]
    [Tooltip("Keeps enemies out during the teleport. Disabled until then.")]
    [SerializeField] NavMeshObstacle barrier;
    [SerializeField] LayerMask enemyMask;

    [Header("Prompt")]
    [SerializeField] string activatePrompt = "CALL EXTRACTION";

    [Header("Placeholder feedback")]
    [Tooltip("Swapped per state until week 7 puts sparks and a beacon on it.")]
    [SerializeField] Renderer padRenderer;
    [SerializeField] Material lockedMaterial;
    [SerializeField] Material idleMaterial;
    [SerializeField] Material malfunctionMaterial;
    [SerializeField] Material readyMaterial;

    [Header("Events")]
    public UnityEvent onCalled;
    public UnityEvent onReady;
    public UnityEvent onTeleportStart;

    Transform player;
    PlayerHealthManager playerHealth;
    PlayerCombatController combat;
    PlayerControls movement;
    PlayerDeathHandler soldier;
    RespawnSequence sequence;

    bool fieldUp;      // he's in the middle and the effect is running
    float walkUntil;

    public PadState State { get; private set; } = PadState.Locked;

    // Seconds left in whatever the current state is counting down. 0 when it
    // isn't counting.
    public float Timer { get; private set; }

    public string Prompt => activatePrompt;
    public Vector3 PromptPosition => transform.position;
    public bool IsAvailable => State == PadState.Idle;

    void Start()
    {
        MissionManager m = MissionManager.Instance;

        if (m == null || m.Player == null)
        {
            Debug.LogError($"{name}: no MissionManager or no player - the pad will never work.");
            enabled = false;
            return;
        }

        player = m.Player;
        playerHealth = player.GetComponent<PlayerHealthManager>();
        combat = player.GetComponent<PlayerCombatController>();
        movement = player.GetComponent<PlayerControls>();
        soldier = player.GetComponent<PlayerDeathHandler>();
        sequence = GetComponent<RespawnSequence>();

        Apply(PadState.Locked);
    }

    void Update()
    {
        MissionManager m = MissionManager.Instance;
        if (m == null || !m.IsRunning) return;

        // Everyone on the map hears it, and they don't forget
        if (State == PadState.Malfunction || State == PadState.Ready)
            AlertState.Sustain(AlertTier.Engaged);

        switch (State)
        {
            case PadState.Locked:
                if (m.ExtractionOpen) Apply(PadState.Idle);
                break;

            case PadState.Idle:
                break;   // waiting for the player to press E

            case PadState.Malfunction:
                // No presence check. This is the whole point of the pad.
                Timer -= Time.deltaTime;
                if (Timer <= 0f)
                {
                    Apply(PadState.Ready);
                    Timer = readyWindow;
                    onReady?.Invoke();
                }
                break;

            case PadState.Ready:
                if (PlayerOnPad())
                {
                    TakePlayer(m);
                    break;
                }

                Timer -= Time.deltaTime;
                if (Timer <= 0f) Apply(PadState.Idle);   // wandered off, start again
                break;

            case PadState.Teleporting:
                if (!fieldUp)
                {
                    if (movement.Arrived || Time.time > walkUntil) StartTeleport();
                    break;
                }

                // Nothing can stop it now - he can't move, act or be hurt.
                Timer -= Time.deltaTime;
                if (Timer <= 0f)
                {
                    soldier.HideSoldier();
                    m.CompleteExtraction();
                    enabled = false;   // the pad's job is done
                }
                break;
        }
    }

    #region Leaving

    // Safe and out of his hands from here, like the drop. He walks to the
    // middle, because that's what the effect is built around.
    void TakePlayer(MissionManager m)
    {
        Apply(PadState.Teleporting);

        playerHealth.SetInvulnerable(true);
        combat.StartExtraction();
        m.BeginExtraction();

        movement.WalkTo(transform.position);
        walkUntil = Time.time + maxWalkTime;
    }

    void StartTeleport()
    {
        fieldUp = true;
        Timer = sequence.Duration;

        ClosePad();
        sequence.SetDissolveRenderers(soldier.GetVisualRenderers());
        sequence.PlayReverse();
        onTeleportStart?.Invoke();
    }

    // Same rule as the drop pod: whatever is under it doesn't survive.
    void ClosePad()
    {
        foreach (Collider hit in Physics.OverlapSphere(transform.position, radius, enemyMask))
        {
            Enemy enemy = hit.GetComponentInParent<Enemy>();
            if (enemy != null) enemy.TakeDamage(9999, transform.position, 100f);
        }

        barrier.enabled = true;
    }

    #endregion

    bool PlayerOnPad()
    {
        if (player == null) return false;

        // A corpse lying on the pad is not someone standing on it.
        if (playerHealth != null && playerHealth.IsDead) return false;

        Vector3 d = player.position - transform.position;
        d.y = 0f;
        return d.sqrMagnitude <= radius * radius;
    }

    public bool CanInteract() => IsAvailable && PlayerOnPad();

    public void Interact()
    {
        if (!CanInteract()) return;

        Apply(PadState.Malfunction);
        Timer = malfunctionTime;
        onCalled?.Invoke();
        AlertState.Raise(AlertTier.Engaged, transform.position);
    }

    void Apply(PadState next)
    {
        State = next;
        Timer = 0f;

        if (padRenderer == null) return;

        Material m = next switch
        {
            PadState.Locked      => lockedMaterial,
            PadState.Idle        => idleMaterial,
            PadState.Malfunction => malfunctionMaterial,
            _                    => readyMaterial    // Ready and Teleporting both read as "go"
        };

        if (m != null) padRenderer.sharedMaterial = m;
    }

    void OnDrawGizmos()
    {
        Gizmos.color = State switch
        {
            PadState.Ready       => Color.green,
            PadState.Teleporting => Color.cyan,
            PadState.Malfunction => Color.red,
            PadState.Idle        => Color.yellow,
            _                    => new Color(1f, 1f, 1f, 0.35f)
        };

        GizmoDraw.FlatCircle(transform.position, radius);
    }
}