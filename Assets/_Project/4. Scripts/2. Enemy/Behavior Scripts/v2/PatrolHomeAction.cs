using System;
using Unity.Behavior;
using UnityEngine;
using Action = Unity.Behavior.Action;
using Unity.Properties;

// Patrol state. What it does depends on the enemy's home:
//   route      -> walk the waypoints in order, looping, never finishes
//   home point -> while the map is on alert: search spot by spot around the
//                 last known position (or the post, if that's too far away).
//                 Covert: walk back if pulled away, then Success.
//   no home    -> Success straight away (a Director enemy - the Director
//                 decides where those go)
[Serializable, GeneratePropertyBag]
[NodeDescription(name: "PatrolHome", story: "[Self] patrols its home", category: "Action", id: "e39c92d34af34d4a8d8bbfb0f44a7896")]
public partial class PatrolHomeAction : Action
{
    [SerializeReference] public BlackboardVariable<GameObject> Self;
    [SerializeReference] public BlackboardVariable<bool> PlayerDetected;

    [Tooltip("How close counts as reaching a waypoint, a search spot or home.")]
    [SerializeReference] public BlackboardVariable<float> ArrivalDistance;

    [Tooltip("While Searching, spots are picked this far around the post.")]
    [SerializeReference] public BlackboardVariable<float> SearchRadius;

    [Tooltip("Seconds spent looking around at each spot.")]
    [SerializeReference] public BlackboardVariable<float> SearchPause;

    [Tooltip("Searches around the last known position only if it's within this distance of the post. Further than that, it searches around its own post instead.")]
    [SerializeReference] public BlackboardVariable<float> SearchLeash;

    private Enemy enemy;
    private int waypoint;

    private Vector3 target;
    private bool pausing;
    private float pauseUntil;

    protected override Status OnStart()
    {
        if (Self.Value == null) return Status.Failure;

        enemy = Self.Value.GetComponent<Enemy>();
        if (enemy == null) return Status.Failure;

        if (!enemy.HasHome) return Status.Success;

        enemy.AI_Locomotion.Resume();
        pausing = false;

        if (enemy.HomeRoute != null)
        {
            // Pick up the route wherever it's closest - after a search it
            // could be anywhere along it.
            waypoint = NearestWaypoint();
            GoTo(enemy.HomeRoute[waypoint].position);
            return Status.Running;
        }

        if (Searching())
        {
            GoTo(NextSearchSpot());
            return Status.Running;
        }

        // Already home - nothing to walk.
        if (Arrived(enemy.HomePoint)) return Status.Success;

        GoTo(enemy.HomePoint);
        return Status.Running;
    }

    protected override Status OnUpdate()
    {
        if (enemy == null) return Status.Failure;

        if (enemy.CurrentState != AIState.Patrol) return Status.Failure;

        // Spotted - the Re-Aggro monitor takes it to Chase.
        if (PlayerDetected.Value) return Status.Failure;

        if (enemy.HomeRoute != null)
        {
            if (Arrived(target))
            {
                waypoint = (waypoint + 1) % enemy.HomeRoute.Count;
                GoTo(enemy.HomeRoute[waypoint].position);
            }
            // TODO: a waypoint off the NavMesh stalls the patrol - skip it if that ever happens
        }
        else if (Searching())
        {
            // "Searching: patrols widen" - from the alert design. Walk to a
            // spot, stand and look for a moment, pick another. Spread out
            // instead of everyone standing on the same point.
            if (Arrived(target) && Time.time >= pauseUntil)
            {
                if (!pausing)
                {
                    pausing = true;
                    pauseUntil = Time.time + SearchPause.Value;
                }
                else
                {
                    pausing = false;
                    GoTo(NextSearchSpot());
                }
            }
        }
        else
        {
            // Search is over (or never started) - go home and settle.
            if ((target - enemy.HomePoint).sqrMagnitude > 0.01f)
                GoTo(enemy.HomePoint);

            if (Arrived(enemy.HomePoint)) return Status.Success;
        }

        // Re-issue in case the path was cleared (e.g. by an interrupted action).
        if (!Arrived(target) && !enemy.Agent.hasPath && !enemy.Agent.pathPending)
            enemy.AI_Locomotion.SetDestination(target);

        return Status.Running;
    }

    protected override void OnEnd()
    {
        if (enemy != null)
            enemy.AI_Locomotion.ResetPath();
    }

    // Searching or Engaged. A guard who's lost the trail keeps looking until
    // the map calms down to Covert.
    static bool Searching() => AlertState.Current != AlertTier.Covert;

    // Around where the player was last seen - unless that's across the map,
    // in which case it guards its own post instead of running over there.
    Vector3 SearchCentre()
    {
        if (AlertState.Instance == null) return enemy.HomePoint;

        float leash = SearchLeash.Value > 0f ? SearchLeash.Value : 30f;
        Vector3 lastKnown = AlertState.Instance.LastKnownPosition;

        Vector3 d = lastKnown - enemy.HomePoint;
        d.y = 0f;
        return d.sqrMagnitude <= leash * leash ? lastKnown : enemy.HomePoint;
    }

    void GoTo(Vector3 where)
    {
        target = where;
        enemy.AI_Locomotion.SetDestination(target);
    }

    Vector3 NextSearchSpot()
    {
        float r = SearchRadius.Value > 0f ? SearchRadius.Value : 10f;
        return EnemySpawnService.RandomPointAround(SearchCentre(), r);
    }

    bool Arrived(Vector3 where)
    {
        Vector3 d = enemy.transform.position - where;
        d.y = 0f;
        return d.magnitude <= ArrivalDistance.Value;
    }

    int NearestWaypoint()
    {
        int best = 0;
        float bestDist = float.MaxValue;

        for (int i = 0; i < enemy.HomeRoute.Count; i++)
        {
            if (enemy.HomeRoute[i] == null) continue;

            float d = (enemy.HomeRoute[i].position - enemy.transform.position).sqrMagnitude;
            if (d < bestDist)
            {
                bestDist = d;
                best = i;
            }
        }

        return best;
    }
}