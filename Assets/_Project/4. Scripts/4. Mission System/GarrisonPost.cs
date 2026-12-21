using System.Collections.Generic;
using UnityEngine;

// A guard position. Holds a fixed number of one enemy type. GarrisonManager
// fills it at mission start and refills it slowly when guards die.
//
// With a route it's a patrol: the guards spawn at the first waypoint and walk
// the route together, looping.
public class GarrisonPost : MonoBehaviour
{
    public EnemyScriptableObject enemyType;

    [Tooltip("How many stand here.")]
    public int slots = 1;

    [Tooltip("Scatter around the post so they don't spawn stacked on one point.")]
    public float spread = 3f;

    [Tooltip("Leave empty for a post that stands still. Otherwise the guards walk these in order and loop.")]
    public List<Transform> route = new List<Transform>();

    [Tooltip("Optional. Once this objective is complete the post never refills - a cleared outpost stays cleared.")]
    public MissionObjective retireWhenComplete;

    public bool IsPatrol => route.Count > 0;

    public bool IsRetired => retireWhenComplete != null && retireWhenComplete.IsComplete;

    // Where guards appear: the post, or the start of its route.
    public Vector3 Centre => IsPatrol && route[0] != null ? route[0].position : transform.position;

    public Vector3 PickPoint()
    {
        Vector2 c = Random.insideUnitCircle * spread;
        return Centre + new Vector3(c.x, 0f, c.y);
    }

    void OnDrawGizmos()
    {
        Gizmos.color = new Color(1f, 0.6f, 0.1f, 0.9f);
        GizmoDraw.FlatCircle(Centre, spread);
        Gizmos.DrawLine(Centre, Centre + Vector3.up * 2f);

        // The route, closed back to the start.
        for (int i = 0; i < route.Count; i++)
        {
            Transform a = route[i];
            Transform b = route[(i + 1) % route.Count];
            if (a != null && b != null) Gizmos.DrawLine(a.position, b.position);
        }
    }
}