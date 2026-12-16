using System;
using Unity.Behavior;
using UnityEngine;
using Action = Unity.Behavior.Action;
using Unity.Properties;

[Serializable, GeneratePropertyBag]
[NodeDescription(name: "MoveToLastKnownPosition", story: "[Self] investigates the last known position of player", category: "Action", id: "eca10cee00bf3c2d55a65644a068a5f0")]
public partial class MoveToLastKnownPositionAction : Action
{
    [SerializeReference] public BlackboardVariable<GameObject> Self;
    [SerializeReference] public BlackboardVariable<Vector3> LastKnownPosition;
    [SerializeReference] public BlackboardVariable<bool> PlayerDetected;

    [Tooltip("How close counts as arrived.")]
    [SerializeReference] public BlackboardVariable<float> ArrivalDistance;

    [Tooltip("Give up and look around after this long WITHOUT GETTING CLOSER. A long walk is fine, being stuck isn't.")]
    [SerializeReference] public BlackboardVariable<float> InvestigateTimeout;

    // Counts as progress if it gets at least this much closer than its best so far.
    const float ProgressStep = 0.5f;

    private Enemy enemy;
    private Vector3 target;
    private float bestDistance;
    private float lastProgressTime;

    protected override Status OnStart()
    {
        if (Self.Value == null) return Status.Failure;

        enemy = Self.Value.GetComponent<Enemy>();
        if (enemy == null) return Status.Failure;

        enemy.AI_Locomotion.Resume();
        GoTo(LastKnownPosition.Value);

        return Status.Running;
    }

    protected override Status OnUpdate()
    {
        if (enemy == null) return Status.Failure;

        if (enemy.CurrentState != AIState.Investigate) return Status.Failure;

        // Reacquired - bail out so the graph can return to Chase.
        if (PlayerDetected.Value) return Status.Failure;

        // A new noise or a re-send while still walking: go to the NEW spot.
        // Before, the agent kept walking to the old one while the distance
        // check measured the new one.
        if ((LastKnownPosition.Value - target).sqrMagnitude > 1f)
            GoTo(LastKnownPosition.Value);

        float distance = Vector3.Distance(enemy.transform.position, target);

        if (distance <= ArrivalDistance.Value)
            return Status.Success;

        if (distance < bestDistance - ProgressStep)
        {
            bestDistance = distance;
            lastProgressTime = Time.time;
        }

        // Unreachable - off-navmesh, behind geometry, on a ledge - shows up as
        // no progress. Success rather than Failure so it still looks around.
        if (Time.time - lastProgressTime >= InvestigateTimeout.Value)
            return Status.Success;

        // Re-issue in case the path was cleared (e.g. by an interrupted action).
        if (!enemy.Agent.hasPath && !enemy.Agent.pathPending)
            enemy.AI_Locomotion.SetDestination(target);

        return Status.Running;
    }

    protected override void OnEnd()
    {
        if (enemy != null)
            enemy.AI_Locomotion.ResetPath();
    }

    void GoTo(Vector3 where)
    {
        target = where;
        bestDistance = float.MaxValue;
        lastProgressTime = Time.time;

        enemy.AI_Locomotion.SetDestination(target);
    }
}