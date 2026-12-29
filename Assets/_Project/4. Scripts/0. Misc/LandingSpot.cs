using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Picks where the next pod lands: close to where the last soldier died, but
// not in the middle of whatever killed him.
public class LandingSpot : MonoBehaviour
{
    [SerializeField] EnemySpawnService spawner;
    [SerializeField] ExtractionPad pad;

    [Header("Distance from the body")]
    [SerializeField] float minDistance = 15f;
    [SerializeField] float maxDistance = 25f;

    [Header("Room")]
    [Tooltip("Pods never land closer than this to the middle of the extraction pad.")]
    [SerializeField] float padClearance = 12f;
    [Tooltip("Free space needed around the pod, so it doesn't land in a wall.")]
    [SerializeField] float podClearance = 2.5f;
    [Tooltip("Walking back to the body may be at most this many times the straight line.")]
    [SerializeField] float maxDetour = 1.6f;
    [SerializeField] int attempts = 12;

    readonly List<Enemy> enemies = new List<Enemy>();
    NavMeshPath path;

    void Awake()
    {
        path = new NavMeshPath();
    }

    // Of the spots that work, the one furthest from any enemy. If none do, he
    // lands on the body - the pod clears that out by itself.
    public Vector3 Near(Vector3 body)
    {
        if (!NavMesh.SamplePosition(body, out NavMeshHit onMesh, 5f, NavMesh.AllAreas)) return body;
        body = onMesh.position;

        spawner.GetAliveEnemies(enemies);

        Vector3 best = body;
        float bestDistance = -1f;

        for (int i = 0; i < attempts; i++)
        {
            float angle = Random.value * Mathf.PI * 2f;
            Vector3 direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            Vector3 guess = body + direction * Random.Range(minDistance, maxDistance);

            if (!NavMesh.SamplePosition(guess, out NavMeshHit hit, 3f, NavMesh.AllAreas)) continue;
            if (!HasRoom(hit.position) || !IsReachable(hit.position, body)) continue;

            float distance = DistanceToNearestEnemy(hit.position);
            if (distance > bestDistance)
            {
                bestDistance = distance;
                best = hit.position;
            }
        }

        return best;
    }

    bool HasRoom(Vector3 spot)
    {
        if (Vector3.Distance(spot, pad.transform.position) < padClearance) return false;

        return !NavMesh.FindClosestEdge(spot, out NavMeshHit edge, NavMesh.AllAreas)
            || edge.distance >= podClearance;
    }

    // Close in a straight line can still be the far side of a wall.
    bool IsReachable(Vector3 spot, Vector3 body)
    {
        if (!NavMesh.CalculatePath(spot, body, NavMesh.AllAreas, path)) return false;
        if (path.status != NavMeshPathStatus.PathComplete) return false;

        return EnemySpawnService.PathLength(path) <= Vector3.Distance(spot, body) * maxDetour;
    }

    float DistanceToNearestEnemy(Vector3 spot)
    {
        float nearest = float.MaxValue;
        foreach (Enemy enemy in enemies)
            nearest = Mathf.Min(nearest, Vector3.Distance(spot, enemy.transform.position));
        return nearest;
    }
}