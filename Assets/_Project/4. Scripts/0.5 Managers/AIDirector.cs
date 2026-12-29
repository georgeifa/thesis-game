using System.Collections.Generic;
using UnityEngine;

// Booth's AI Director (Left 4 Dead, 2009), with one change: it only runs once
// the enemy knows the player is there. The alert tier decides WHETHER it
// spawns, intensity decides the RHYTHM while it does.
//
// Covert    -> Off       nothing
// Searching -> Sweep     slow trickle, sent to where the player was last seen
// Engaged   -> Build Up -> Peak -> Relax -> Build Up ...
public class AIDirector : MonoBehaviour
{
    public enum DirectorState { Off, Sweep, BuildUp, Peak, Relax }

    public static AIDirector Instance { get; private set; }

    [System.Serializable]
    public class BagEntry
    {
        public EnemyScriptableObject enemy;
        public int min = 1;
        public int max = 2;
    }

    [Header("Links")]
    [SerializeField] EnemySpawnService spawner;
    [SerializeField] PlayerHealthManager playerHealth;
    [SerializeField] PlayerDeathHandler playerDeath;
    [SerializeField] ExtractionPad pad;


    [Header("Budget")]
    [Tooltip("Cost allowed at mission start. Roughly enemies x 1.8 with the default mix.")]
    [SerializeField] float baseBudget = 14f;
    [Tooltip("Extra budget per minute of mission time. 1.6 takes 14 to 30 by minute 10.")]
    [SerializeField] float budgetPerMinute = 1.6f;
    [Tooltip("Stand-in for difficulty until that exists.")]
    [SerializeField] float difficultyMultiplier = 1f;
    [Tooltip("Share of the budget used while Searching.")]
    [SerializeField] float searchingShare = 0.4f;
    [Tooltip("Sweeps are scouts: nothing costing more than this is sent while Searching (keeps Giants out).")]
    [SerializeField] int maxSweepCost = 2;
    [Tooltip("Enemies the Director didn't send only count against the budget inside this radius.")]
    [SerializeField] float countRadius = 40f;
    [Tooltip("Never more Director enemies alive than this, whatever the budget says.")]
    [SerializeField] int maxDirectorEnemies = 25;
    [Tooltip("Extra budget from calling the pad until he's gone.")]
    [SerializeField] float finaleBonus = 10f;

    [Header("Spawning")]
    [SerializeField] float minSpawnInterval = 3f;
    [SerializeField] float maxSpawnInterval = 5f;
    [Tooltip("Sweep spawns this many times slower.")]
    [SerializeField] float sweepSlowdown = 2f;
    [SerializeField] int minSquad = 1;
    [SerializeField] int maxSquad = 3;
    [Tooltip("Squad members are scattered this far around the spawn point.")]
    [SerializeField] float squadSpread = 2f;
    [Tooltip("How long the front of the bag may wait for room before it goes to the back.")]
    [SerializeField] float maxWaitForRoom = 8f;

    [Header("Reinforcements")]
    [Tooltip("How often idle reinforcements are sent back out, or withdrawn once Covert.")]
    [SerializeField] float tendInterval = 2f;
    [Tooltip("Lost reinforcements search spots within this distance of the last known position, instead of all standing on it.")]
    [SerializeField] float searchRadius = 12f;
    [Tooltip("While Engaged, ones further away than this that aren't fighting are taken back.")]
    [SerializeField] float leftBehindDistance = 60f;

    [Header("Mix")]
    [SerializeField] int bagSize = 10;
    [SerializeField] List<BagEntry> mix = new List<BagEntry>();
    [Tooltip("Fills whatever the mix leaves in each bag.")]
    [SerializeField] EnemyScriptableObject filler;

    [Header("Intensity")]
    [SerializeField] float peakThreshold = 0.8f;
    [SerializeField] float decayPerSecond = 0.05f;
    [Tooltip("Intensity only decays while no enemy this close is fighting the player.")]
    [SerializeField] float threatRadius = 12f;
    [SerializeField] float nearbyKillRadius = 10f;
    [SerializeField] float nearbyKillIntensity = 0.05f;

    [Header("Cycle")]
    [SerializeField] float minPeak = 3f;
    [SerializeField] float maxPeak = 5f;
    [SerializeField] float minRelax = 30f;
    [SerializeField] float maxRelax = 45f;

    public DirectorState State { get; private set; } = DirectorState.Off;
    public float Intensity { get; private set; }
    public float Budget { get; private set; }
    public int CountedCost { get; private set; }

    float stateTimer;   // time left in Peak or Relax
    float spawnTimer;
    float tendTimer;
    float waitingSince = -1f;   // when the front of the bag started waiting for room

    readonly List<EnemyScriptableObject> bag = new List<EnemyScriptableObject>();
    readonly List<Enemy> sent = new List<Enemy>();

     bool Finale => pad != null
        && (pad.State == PadState.Malfunction || pad.State == PadState.Ready);

    #region Lifecycle

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        if (spawner == null)
        {
            Debug.LogError($"{name}: no EnemySpawnService - the Director will never spawn.");
            enabled = false;
            return;
        }

        // Same idea as GameManager: these two are why intensity means anything.
        if (playerHealth != null) playerHealth.OnTakeDamage += OnPlayerDamaged;
        else Debug.LogError($"{name}: no PlayerHealthManager - damage won't raise intensity.");

        if (playerDeath != null) playerDeath.OnSoldierDied += OnSoldierLost;
        else Debug.LogError($"{name}: no PlayerDeathHandler - a death won't force a Relax.");
    }

    void OnDestroy()
    {
        if (playerHealth != null) playerHealth.OnTakeDamage -= OnPlayerDamaged;
        if (playerDeath != null) playerDeath.OnSoldierDied -= OnSoldierLost;

        if (Instance == this) Instance = null;
    }

    void Update()
    {
        Transform player = spawner.Player;
        if (player == null) return;

        // Run's over - nothing left to direct.
        if (MissionManager.Instance != null && !MissionManager.Instance.IsRunning) return;

        UpdateIntensity(player.position);
        UpdateBudget(player.position);
        UpdateState();
        UpdateSpawning();

        tendTimer -= Time.deltaTime;
        if (tendTimer <= 0f)
        {
            tendTimer = tendInterval;
            TendReinforcements();
        }
    }

    // Where the enemy thinks the player is.
    Vector3 LastKnownPosition()
    {
        return AlertState.Instance != null ? AlertState.Instance.LastKnownPosition : spawner.Player.position;
    }

    #endregion

    #region Intensity

    void UpdateIntensity(Vector3 playerPos)
    {
        // Booth's gate: it only calms down once nothing near the player is
        // fighting him. Without it, standing next to an enemy that's hitting
        // you would count as "relaxing".
        if (!spawner.AnyFightingWithin(playerPos, threatRadius))
            Intensity = Mathf.Max(0f, Intensity - decayPerSecond * Time.deltaTime);
    }

    void AddIntensity(float amount)
    {
        Intensity = Mathf.Clamp01(Intensity + amount);
    }

    void OnPlayerDamaged(int damage)
    {
        // Losing half your health adds 0.5.
        if (playerHealth.MaxHealth > 0)
            AddIntensity((float)damage / playerHealth.MaxHealth);
    }

    void OnSoldierLost()
    {
        Intensity = 1f;
        DirectorLog.Event("soldier lost");

        // Never keep spawning at a player who's in the drop pod. The redeploy
        // is a guaranteed quiet period.
        if (State == DirectorState.BuildUp || State == DirectorState.Peak)
            SetState(DirectorState.Relax);

        // Died again while already relaxing: the quiet starts over, or the
        // second soldier would only get whatever was left of the first one's.
        else if (State == DirectorState.Relax)
            stateTimer = Random.Range(minRelax, maxRelax);
    }

    // Called from Enemy.Die, next to MissionManager.ReportEnemyKilled.
    // Static and null-safe for the same reason that one is.
    public static void ReportEnemyKilled(Vector3 where)
    {
        AIDirector d = Instance;
        if (d == null || d.spawner == null || d.spawner.Player == null) return;

        if ((where - d.spawner.Player.position).sqrMagnitude <= d.nearbyKillRadius * d.nearbyKillRadius)
            d.AddIntensity(d.nearbyKillIntensity);
    }

    #endregion

    #region Budget

    void UpdateBudget(Vector3 playerPos)
    {
        float minutes = MissionManager.Instance != null ? MissionManager.Instance.Elapsed / 60f : 0f;

        float budget = (baseBudget + budgetPerMinute * minutes + ObjectiveBonus()) * difficultyMultiplier;
        if (AlertState.Current == AlertTier.Searching) budget *= searchingShare;

        Budget = budget;
        CountedCost = spawner.CountedCost(playerPos, countRadius);
    }

    // Objectives don't spawn anything themselves - an active outpost or defend
    // objective asks the Director for more instead. Same idea as L4D's
    // crescendo events: the scripted moment turns the Director up.
    float ObjectiveBonus()
    {
        MissionManager m = MissionManager.Instance;
        if (m == null) return 0f;

        float bonus = Finale ? finaleBonus : 0f;
        foreach (MissionObjective o in m.Objectives)
            if (o.State == ObjectiveState.Active) bonus += o.directorBudgetBonus;

        return bonus;
    }

    #endregion

    #region States

    void UpdateState()
    {
        // The alert tier overrides the cycle.
        AlertTier tier = AlertState.Current;

        if (tier == AlertTier.Covert)
        {
            if (State != DirectorState.Off) SetState(DirectorState.Off);
            return;
        }

        if (tier == AlertTier.Searching)
        {
            if (State != DirectorState.Sweep) SetState(DirectorState.Sweep);
            return;
        }

        // Engaged
        switch (State)
        {
            case DirectorState.Off:
            case DirectorState.Sweep:
                SetState(DirectorState.BuildUp);   // always a fresh Build Up
                break;

            case DirectorState.BuildUp:
                if (Intensity >= peakThreshold && !Finale) SetState(DirectorState.Peak);
                break;

            case DirectorState.Peak:
                stateTimer -= Time.deltaTime;
                if (stateTimer <= 0f) SetState(DirectorState.Relax);
                break;

            case DirectorState.Relax:
                // Booth's "Peak Fade": the quiet doesn't start counting until
                // intensity has come back down out of the peak range. Ending
                // Relax while it's still high would go straight back to Peak.
                if (Finale)   // no quiet at the climax
                {
                    SetState(DirectorState.BuildUp);
                    break;
                }
                if (Intensity < peakThreshold) stateTimer -= Time.deltaTime;
                if (stateTimer <= 0f) SetState(DirectorState.BuildUp);
                break;
        }
    }

    void SetState(DirectorState next)
    {
        Debug.Log($"[Director] {State} -> {next}");
        State = next;

        if (next == DirectorState.Peak)  stateTimer = Random.Range(minPeak, maxPeak);
        if (next == DirectorState.Relax) stateTimer = Random.Range(minRelax, maxRelax);

        // Don't make the first squad of a new phase wait a full interval.
        spawnTimer = 0f;
    }

    // An objective was activated or completed. Booth ends Relax when the
    // survivors push forward; here the objective is what moves the mission on,
    // so that's the signal instead.
    public static void ReportProgress()
    {
        DirectorLog.Event("objective progress");

        // Not while intensity is still in the peak range - that would turn a
        // soldier's death into Relax -> Peak a few seconds later.
        AIDirector d = Instance;
        if (d != null && d.State == DirectorState.Relax && d.Intensity < d.peakThreshold)
            d.SetState(DirectorState.BuildUp);
    }

    #endregion

    #region Spawning

    void UpdateSpawning()
    {
        bool spawns = State == DirectorState.BuildUp
                   || State == DirectorState.Peak
                   || State == DirectorState.Sweep;
        if (!spawns) return;

                // Never at a player who's in the drop pod
        if (playerHealth != null && playerHealth.IsDead) return;

        spawnTimer -= Time.deltaTime;
        if (spawnTimer > 0f) return;

        spawnTimer = Random.Range(minSpawnInterval, maxSpawnInterval);
        if (State == DirectorState.Sweep) spawnTimer *= sweepSlowdown;

        SpawnSquad();
    }

    // 1-3 enemies from the bag, all at the same point, so they arrive together.
    void SpawnSquad()
    {
        if (spawner.DirectorAliveCount >= maxDirectorEnemies) return;

        // Check there's room for at least the next one before looking for a
        // point, so a full budget just waits quietly.
        EnemyScriptableObject next = PeekBag();
        if (next == null) return;

        if (CountedCost + next.spawnCost > Budget)
        {
            WaitOrSkip();
            return;
        }
        waitingSince = -1f;

        // Engaged: they know where you are, so they arrive around you.
        // Searching: around where you were - otherwise the sweep would always
        // land on you and breaking contact would mean nothing.
        Vector3 target = LastKnownPosition();
        Vector3 centre = AlertState.Current == AlertTier.Engaged ? spawner.Player.position : target;

        if (!spawner.TryFindSpawnPoint(centre, out Vector3 point))
        {
            Debug.LogWarning($"{name}: no hidden spawn point found - skipping this squad.");
            DirectorLog.Event("no spawn point");   // how often this happens on the real level decides whether materialising is worth building
            return;
        }

        int size = Random.Range(minSquad, maxSquad + 1);

        for (int i = 0; i < size; i++)
        {
            if (spawner.DirectorAliveCount >= maxDirectorEnemies) return;

            next = PeekBag();
            if (next == null) return;
            if (CountedCost + next.spawnCost > Budget) return;

            bag.RemoveAt(0);

            Vector2 offset = Random.insideUnitCircle * squadSpread;
            Enemy enemy = spawner.SpawnAt(next, point + new Vector3(offset.x, 0f, offset.y), 0, fromDirector: true);
            if (enemy == null) return;

            CountedCost += next.spawnCost;
            DirectorLog.Event($"spawn {next.name}");

            // They go to where the player was, not where he is.
            enemy.InvestigateAt(target);
        }
    }

    // The front of the bag doesn't fit yet. Wait a while, so expensive enemies
    // aren't quietly skipped - but not forever, or one Giant holds up every
    // reinforcement behind it until something dies.
    void WaitOrSkip()
    {
        if (waitingSince < 0f)
        {
            waitingSince = Time.time;
            return;
        }

        if (Time.time - waitingSince < maxWaitForRoom) return;

        // Back of the bag: it still comes in this bag, so the mix holds.
        EnemyScriptableObject first = bag[0];
        bag.RemoveAt(0);
        bag.Add(first);
        waitingSince = -1f;
    }

    // Can this enemy be sent right now? Sweeps are scouts, and nothing can
    // cost more than the whole budget.
    bool Allowed(EnemyScriptableObject e)
    {
        if (State == DirectorState.Sweep && e.spawnCost > maxSweepCost) return false;
        return e.spawnCost <= Budget;
    }

    // The next enemy in the bag that's allowed right now. Ones that aren't go
    // to the back instead of being thrown away, so a Giant skipped by a sweep
    // still arrives later in the same bag and the mix holds.
    EnemyScriptableObject PeekBag()
    {
        if (bag.Count == 0) FillBag();

        for (int i = 0; i < bag.Count; i++)
        {
            if (Allowed(bag[0])) return bag[0];

            bag.Add(bag[0]);
            bag.RemoveAt(0);
        }

        return null;   // nothing in this bag is allowed right now
    }

    // Tetris-style bag: a fixed mix in a random order, so no long streaks of
    // Giants and no two minutes without one.
    void FillBag()
    {
        bag.Clear();

        foreach (BagEntry e in mix)
        {
            if (e.enemy == null) continue;

            int count = Random.Range(e.min, e.max + 1);
            for (int i = 0; i < count && bag.Count < bagSize; i++)
                bag.Add(e.enemy);
        }

        while (filler != null && bag.Count < bagSize)
            bag.Add(filler);

        // Shuffle
        for (int i = bag.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (bag[i], bag[j]) = (bag[j], bag[i]);
        }
    }

    #endregion

    #region Reinforcements

    // Every couple of seconds. While the map is on alert, reinforcements that
    // lost the trail and went idle are sent back out. Once it's Covert again
    // they leave - out of sight, never in front of the player.
    void TendReinforcements()
    {
        spawner.GetDirectorEnemies(sent);

        bool covert = AlertState.Current == AlertTier.Covert;
        bool engaged = AlertState.Current == AlertTier.Engaged;

        Vector3 target = LastKnownPosition();

        foreach (Enemy e in sent)
        {
            if (e.IsFighting) continue;

            float away = Vector3.Distance(e.transform.position, spawner.Player.position);
            bool leftBehind = engaged && away > leftBehindDistance;

            if (covert || leftBehind)
            {
                if (spawner.IsHiddenFromPlayer(e.transform.position))
                {
                    e.Despawn();
                    DirectorLog.Event($"{(covert ? "withdraw" : "left behind")} {e.name}");
                }
            }
            // Idle or Patrol: it has no home to walk to, so it's just standing there.
            else if (e.CurrentState == AIState.Idle || e.CurrentState == AIState.Patrol)
            {
                // Each one gets its own spot - all of them on the exact same
                // point is a pile, not a search.
                e.InvestigateAt(EnemySpawnService.RandomPointAround(target, searchRadius));
            }
        }
    }

    #endregion
}