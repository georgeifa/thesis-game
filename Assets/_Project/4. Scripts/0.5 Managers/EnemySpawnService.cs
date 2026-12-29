using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// The one place an enemy gets put into the world. The garrison, the Director
// and the outpost all go through SpawnAt, so place-before-configure exists
// once instead of three times.
//
// It also keeps the registry: every enemy that came through here, what it
// costs, and whether the Director sent it. The Director asks it how much is
// already on the player before sending more.
public class EnemySpawnService : MonoBehaviour
{
    [SerializeField] Transform player;
    [SerializeField] int defaultPoolSize = 10;

    [Header("Reinforcements")]
    [Tooltip("Reinforcements never appear closer than this, and never on screen. Just outside the camera's view.")]
    [SerializeField] float minDistanceFromPlayer = 25f;
    [Tooltip("How far past the minimum the ring reaches.")]
    [SerializeField] float ringWidth = 10f;
    [Tooltip("Walking distance may be at most this many times the straight-line distance. Stops spawns behind walls and cliffs.")]
    [SerializeField] float maxDetour = 1.6f;
    [SerializeField] int ringAttempts = 8;

    Camera cam;
    NavMeshPath path;

    // One entry per enemy object. Pooled enemies come back as the same object,
    // so the list never grows past the pool sizes - no pruning needed.
    // Not static: it goes away with the scene, so a Retry starts empty.
    class LiveEnemy
    {
        public Enemy enemy;
        public int cost;
        public bool fromDirector;
    }

    readonly List<LiveEnemy> live = new List<LiveEnemy>();

    public Transform Player => player;

    void Awake()
    {
        path = new NavMeshPath();
    }

    void Start()
    {
        if (player == null)
            Debug.LogError($"{name}: no player assigned - nothing will spawn.");
    }

    #region Finding a spawn point

    // A point on a ring around `centre` that the player can't see and that
    // can actually walk to the centre. Booth's L4D Director spawns the same
    // way - anywhere near the survivors that they can't see - instead of at
    // fixed points.
    public bool TryFindSpawnPoint(Vector3 centre, out Vector3 point)
    {
        point = Vector3.zero;
        if (player == null) return false;

        // The centre has to be on the mesh, or no path to it will ever work.
        if (!NavMesh.SamplePosition(centre, out NavMeshHit c, 5f, NavMesh.AllAreas)) return false;
        centre = c.position;

        for (int i = 0; i < ringAttempts; i++)
        {
            float angle = Random.value * Mathf.PI * 2f;
            float dist = Random.Range(minDistanceFromPlayer, minDistanceFromPlayer + ringWidth);
            Vector3 guess = centre + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * dist;

            if (!NavMesh.SamplePosition(guess, out NavMeshHit hit, 3f, NavMesh.AllAreas)) continue;
            Vector3 p = hit.position;

            if (!IsHiddenFromPlayer(p)) continue;

            // 30m in a straight line can be 120m round a wall.
            if (!NavMesh.CalculatePath(p, centre, NavMesh.AllAreas, path)) continue;
            if (path.status != NavMeshPathStatus.PathComplete) continue;
            if (PathLength(path) > Vector3.Distance(p, centre) * maxDetour) continue;

            point = p;
            return true;
        }

        return false;
    }

        // A random walkable point around `centre`. Searching uses it so enemies
    // spread out instead of all standing on the same spot. Falls back to the centre.
    public static Vector3 RandomPointAround(Vector3 centre, float radius)
    {
        for (int i = 0; i < 5; i++)
        {
            Vector2 c = Random.insideUnitCircle * radius;
            Vector3 guess = centre + new Vector3(c.x, 0f, c.y);

            if (NavMesh.SamplePosition(guess, out NavMeshHit hit, 2f, NavMesh.AllAreas))
                return hit.position;
        }

        return centre;
    }

    // Far enough away and off screen. Used for spawning and for withdrawing -
    // the player should never see one appear or vanish.
    public bool IsHiddenFromPlayer(Vector3 p)
    {
        if (player == null) return false;

        Vector3 d = p - player.position;
        d.y = 0f;
        if (d.sqrMagnitude < minDistanceFromPlayer * minDistanceFromPlayer) return false;

        return !IsOnScreen(p);
    }

    bool IsOnScreen(Vector3 p)
    {
        if (cam == null) cam = Camera.main;
        if (cam == null) return false;

        Vector3 v = cam.WorldToViewportPoint(p);

        // A little margin past the edges - one step off screen still pops in
        // the moment the camera drifts.
        return v.z > 0f && v.x > -0.1f && v.x < 1.1f && v.y > -0.1f && v.y < 1.1f;
    }

    public static float PathLength(NavMeshPath p)
    {
        float length = 0f;
        for (int i = 1; i < p.corners.Length; i++)
            length += Vector3.Distance(p.corners[i - 1], p.corners[i]);
        return length;
    }

    #endregion

    #region Spawning

    // Everything that puts an enemy in the world ends up here.
    public Enemy SpawnAt(EnemyScriptableObject config, Vector3 position, int poolSize = 0, bool fromDirector = false)
    {
        if (config == null || player == null) return null;

        // Cheap - CreateInstance is a lookup that rebuilds a stale pool.
        ObjectPool pool = ObjectPool.CreateInstance(config.Prefab, poolSize > 0 ? poolSize : defaultPoolSize);
        if (pool == null) return null;

        PoolableObject obj = pool.GetObject();
        if (obj == null)
        {
            Debug.LogWarning($"{name}: pool exhausted for {config.name}.");
            return null;
        }

        Enemy enemy = obj.GetComponent<Enemy>();
        if (enemy == null)
        {
            obj.gameObject.SetActive(false);
            return null;
        }

        // Place first, configure second. ResetForSpawn skips every NavMesh call
        // when the agent isn't on the mesh, so configuring first silently does
        // nothing and the enemy keeps its last life's path.
        if (!NavMesh.SamplePosition(position, out NavMeshHit hit, 3f, NavMesh.AllAreas))
        {
            Debug.LogError($"{name}: no NavMesh near {position}.");
            obj.gameObject.SetActive(false);
            return null;
        }

        enemy.Agent.enabled = true;
        enemy.Agent.Warp(hit.position);

        config.SetupEnemy(enemy, player.gameObject);

        Register(enemy, config.spawnCost, fromDirector);

        return enemy;
    }

    #endregion

    #region Registry

    // Active and not dead. A sinking corpse is still active, so IsDead matters.
    static bool IsAlive(Enemy e) => e != null && e.gameObject.activeSelf && !e.IsDead;

    void Register(Enemy enemy, int cost, bool fromDirector)
    {
        // Same object back from the pool - update it, don't add a second entry.
        foreach (LiveEnemy l in live)
        {
            if (l.enemy == enemy)
            {
                l.cost = cost;
                l.fromDirector = fromDirector;
                return;
            }
        }

        live.Add(new LiveEnemy { enemy = enemy, cost = cost, fromDirector = fromDirector });
    }

    public int AliveCount
    {
        get
        {
            int n = 0;
            foreach (LiveEnemy l in live)
                if (IsAlive(l.enemy)) n++;
            return n;
        }
    }

    public int DirectorAliveCount
    {
        get
        {
            int n = 0;
            foreach (LiveEnemy l in live)
                if (l.fromDirector && IsAlive(l.enemy)) n++;
            return n;
        }
    }

    // What the Director's budget is compared against. Every enemy it sent,
    // wherever it is (they're all heading for the player), plus anyone else
    // close enough to be in the fight. A patrol on the other side of the map
    // isn't piling onto anyone, so it doesn't count.
    public int CountedCost(Vector3 pos, float radius)
    {
        float r2 = radius * radius;
        int total = 0;

        foreach (LiveEnemy l in live)
        {
            if (!IsAlive(l.enemy)) continue;

            if (l.fromDirector || (l.enemy.transform.position - pos).sqrMagnitude <= r2)
                total += l.cost;
        }

        return total;
    }

    // Intensity only decays when nobody near the player is fighting him. An
    // idle guard standing next to the drop pod isn't a threat, and mustn't
    // hold intensity up forever.
    public bool AnyFightingWithin(Vector3 pos, float radius)
    {
        float r2 = radius * radius;

        foreach (LiveEnemy l in live)
        {
            if (IsAlive(l.enemy) && l.enemy.IsFighting
                && (l.enemy.transform.position - pos).sqrMagnitude <= r2)
                return true;
        }

        return false;
    }

    public void GetDirectorEnemies(List<Enemy> into)
    {
        into.Clear();

        foreach (LiveEnemy l in live)
            if (l.fromDirector && IsAlive(l.enemy)) into.Add(l.enemy);
    }

    public void GetAliveEnemies(List<Enemy> into)
    {
        into.Clear();

        foreach (LiveEnemy l in live)
            if (IsAlive(l.enemy)) into.Add(l.enemy);
    }

    #endregion

    void OnDrawGizmosSelected()
    {
        if (player == null) return;

        // The ring reinforcements spawn in when Engaged.
        Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.5f);
        GizmoDraw.FlatCircle(player.position, minDistanceFromPlayer);
        GizmoDraw.FlatCircle(player.position, minDistanceFromPlayer + ringWidth);
    }
}