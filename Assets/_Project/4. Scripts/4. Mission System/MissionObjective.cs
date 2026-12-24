using UnityEngine;
using UnityEngine.Events;

public enum ObjectiveState { Locked, Dormant, Active, Completed, Failed }

public enum Activation { Interact, OnEnter, OnMissionStart }

// Base for every mission objective. Handles the state machine, the optional
// time limit and the prerequisite lock. Subclasses only decide what Progress
// means and what happens each frame while active.
public abstract class MissionObjective : MonoBehaviour, IInteractable
{
    [Header("Info")]
    public string displayName = "Objective";
    [Tooltip("Shown on the map.")]
    public Sprite mapIcon;
    [TextArea(1, 2)] public string description;

    [Tooltip("Verb shown on the interact prompt. Falls back to the display name if blank.")]
    public string interactPrompt = "";

    [Header("Rules")]
    public Activation activation = Activation.Interact;

    [Tooltip("Seconds from activation to failure. 0 = no limit.")]
    public float timeLimit = 0f;

    [Tooltip("Stays Locked until this one completes. Empty = starts unlocked.")]
    public MissionObjective prerequisite;

    [Tooltip("How close the player has to be. Measured flat, height ignored.")]
    public float radius = 6f;

    [Header("Events")]
    [Tooltip("Fires once when this completes. The bomb hooks its detonation here.")]
    public UnityEvent onCompleted;

    [Header("Noise")]
    [Tooltip("While this objective is Active, the Director's budget goes up by this much. Outposts and defend phases. 0 = no change.")]
    public float directorBudgetBonus = 0f;
    [Tooltip("How loud starting this is. Covert = silent. Held for as long as it's Active.")]
    public AlertTier alertOnActivate = AlertTier.Covert;
    [Tooltip("How loud finishing this is.")]
    public AlertTier alertOnComplete = AlertTier.Covert;

    [Header("Alarm")]
    [Tooltip("Outposts. Once the player has been inside while this is Active, an alarm goes off after Alarm Delay and raises Engaged - once. After that the normal rules apply.")]
    public bool alarmOnEnter = false;
    public float alarmDelay = 3f;
    [Tooltip("Enemies within this distance of the player when the alarm goes off are told where he is.")]
    public float alarmCallRadius = 30f;
    [Tooltip("The siren / flare. A placeholder light or sound until the art pass.")]
    public UnityEvent onAlarm;

    [Tooltip("Outposts. Goes back to Dormant after this many seconds with the player outside the zone and the map not Engaged. Kills are kept, the alarm re-arms. 0 = never.")]
    public float standDownTime = 0f;

    public ObjectiveState State { get; private set; } = ObjectiveState.Dormant;
    public float TimeLeft { get; private set; }

    // Seconds until the alarm goes off, or -1 when it isn't counting. For the overlay.
    public float AlarmCountdown => State == ObjectiveState.Active ? alarmTimer : -1f;
        // Short text for the HUD, like 3/12. Empty = nothing worth counting.
    public bool IsComplete => State == ObjectiveState.Completed;
    public bool IsResolved => State == ObjectiveState.Completed || State == ObjectiveState.Failed;
    public bool CantBeDone => State == ObjectiveState.Failed || (State == ObjectiveState.Locked && prerequisite.CantBeDone);
    // 0-1. What the HUD draws. Means something different per subclass.
    public abstract float Progress { get; }
        // Short text for the HUD, like 3/12. Empty = nothing worth counting.
    public virtual string ProgressText => "";

    // Most objectives sit on the thing they're about, but the bomb's defend
    // zone wants to be centred on the charge, not on wherever the script sits.
    public virtual Vector3 Centre => transform.position;

    protected Transform player;
    PlayerHealthManager playerHealth;

    float alarmTimer = -1f;
    bool alarmSounded;
    float standDownTimer;

    public void Setup(Transform playerTransform)
    {
        player = playerTransform;
        playerHealth = playerTransform.GetComponent<PlayerHealthManager>();

        State = prerequisite != null ? ObjectiveState.Locked : ObjectiveState.Dormant;
        TimeLeft = 0f;
        alarmTimer = -1f;
        alarmSounded = false;
        standDownTimer = 0f;
        OnSetup();
    }

    protected virtual void OnSetup() { }

    // Called by MissionManager, not Update. That way objectives can't run
    // before the mission starts or after it ends, and the order is fixed.
    public void Tick(float dt)
    {
        // An active loud objective holds the map's alert level (antenna, defend).
        if (State == ObjectiveState.Active) AlertState.Sustain(alertOnActivate);

        switch (State)
        {
            case ObjectiveState.Locked:
                // Note: if the prerequisite FAILS this stays locked forever,
                // which is what we want. MissionManager fails everything
                // unresolved at the end anyway, so it tallies correctly.
                if (prerequisite.IsComplete) State = ObjectiveState.Dormant;
                break;

            case ObjectiveState.Dormant:
                if (activation == Activation.OnMissionStart) Activate();
                else if (activation == Activation.OnEnter && PlayerInRange()) Activate();
                break;

            case ObjectiveState.Active:
                if (timeLimit > 0f)
                {
                    TimeLeft -= dt;
                    if (TimeLeft <= 0f)
                    {
                        TimeLeft = 0f;
                        Fail();
                        return;
                    }
                }
                UpdateAlarm(dt);
                if (UpdateStandDown(dt)) return;
                OnTick(dt);
                break;
        }
    }

    protected abstract void OnTick(float dt);

    // Starts counting the first time the player is inside, and doesn't reset
    // if he steps back out - the outpost has seen him. Goes off once.
    void UpdateAlarm(float dt)
    {
        if (!alarmOnEnter || alarmSounded) return;

        if (alarmTimer < 0f)
        {
            if (!PlayerInRange()) return;
            alarmTimer = alarmDelay;
        }

        alarmTimer -= dt;
        if (alarmTimer > 0f) return;

        alarmTimer = -1f;
        alarmSounded = true;

        // He's inside, so that's where they'll look.
        AlertState.Raise(AlertTier.Engaged, player != null ? player.position : Centre);

        // The tier alone moves nobody - enemies don't read it. Without this the
        // map is Engaged while the guards standing right there carry on idling.
        if (player != null) AlertState.MakeNoise(player.position, alarmCallRadius);
        DirectorLog.Event($"alarm {displayName}");
        onAlarm?.Invoke();
    }

    // Without this, an outpost started by one shot from 80m would hold the
    // map at Searching for the rest of the mission. Counts while the player
    // is outside and nobody's fighting him; either of those resets it.
    bool UpdateStandDown(float dt)
    {
        if (standDownTime <= 0f) return false;

        if (PlayerInRange() || AlertState.Current == AlertTier.Engaged)
        {
            standDownTimer = 0f;
            return false;
        }

        standDownTimer += dt;
        if (standDownTimer < standDownTime) return false;

        // Back to waiting. Progress is kept - a tactical retreat shouldn't
        // cost the kills, and the guards refill while he's away anyway.
        State = ObjectiveState.Dormant;
        standDownTimer = 0f;
        alarmTimer = -1f;
        alarmSounded = false;

        DirectorLog.Event($"stand down {displayName}");
        return true;
    }

    public void Activate()
    {
        if (State != ObjectiveState.Dormant) return;

        State = ObjectiveState.Active;
        TimeLeft = timeLimit;
        standDownTimer = 0f;
        OnActivate();

        AlertState.Raise(alertOnActivate, Centre);
        AIDirector.ReportProgress();
    }

    protected virtual void OnActivate() { }

    protected void Complete()
    {
        if (IsResolved) return;

        State = ObjectiveState.Completed;
        TimeLeft = 0f;
        OnResolved();

        AlertState.Raise(alertOnComplete, Centre);
        AIDirector.ReportProgress();

        // Last, so whatever this triggers sees an objective that's already
        // settled. The bomb's blast can kill the player and the objective
        // still counts.
        onCompleted?.Invoke();
    }

    // Public because MissionManager fails everything outstanding when the
    // player extracts or the clock runs out, including ones never started.
    public void Fail()
    {
        if (IsResolved) return;

        State = ObjectiveState.Failed;
        TimeLeft = 0f;
        OnResolved();
    }

    protected virtual void OnResolved() { }

    // Flat distance - height ignored. The player's pivot is at their feet, a
    // prop's might be at its base or its middle, and on a slope they differ
    // more. A spherical check quietly shrinks the usable radius.
    protected bool IsInZone(Vector3 worldPos)
    {
        Vector3 d = worldPos - Centre;
        d.y = 0f;
        return d.sqrMagnitude <= radius * radius;
    }

    public bool PlayerInRange()
    {
        if (player == null) return false;

        // A dead soldier's transform stays exactly where they fell - the player
        // GameObject is reused and only the corpse is spawned. Without this the
        // antenna keeps broadcasting over a body, and the pad would accept a
        // corpse as someone standing on it.
        if (playerHealth != null && playerHealth.IsDead) return false;

        return IsInZone(player.position);
    }

    public virtual string Prompt =>
        string.IsNullOrEmpty(interactPrompt) ? displayName : interactPrompt;

    public virtual bool IsAvailable =>
        State == ObjectiveState.Dormant && activation == Activation.Interact;

    public Vector3 PromptPosition => Centre;

    public virtual bool CanInteract() => IsAvailable && PlayerInRange();

    public virtual void Interact()
    {
        if (CanInteract()) Activate();
    }

    void OnDrawGizmos()
    {
        Gizmos.color = State switch
        {
            ObjectiveState.Completed => Color.green,
            ObjectiveState.Failed    => Color.red,
            ObjectiveState.Active    => Color.yellow,
            _                        => new Color(1f, 1f, 1f, 0.35f)
        };

        // A flat ring, not a sphere. PlayerInRange zeroes the Y before
        // comparing, so the real check is an infinitely tall cylinder - a wire
        // sphere draws a shape the code doesn't actually use and makes you
        // think you're losing range at height.
        GizmoDraw.FlatCircle(Centre, radius);
    }

    // TODO cleanup pass: replaced by GizmoDraw.FlatCircle on Week 3 Day 1.
    // Delete once nothing calls it.
    public static void DrawFlatCircle(Vector3 centre, float r)
    {
        const int steps = 40;
        Vector3 prev = centre + new Vector3(r, 0f, 0f);

        for (int i = 1; i <= steps; i++)
        {
            float a = i / (float)steps * Mathf.PI * 2f;
            Vector3 next = centre + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);

            Gizmos.DrawLine(prev, next);
            prev = next;
        }
    }
}