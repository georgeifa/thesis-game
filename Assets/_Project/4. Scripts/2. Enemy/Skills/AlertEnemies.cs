using System.Collections;
using Unity.Behavior;
using UnityEngine;

// An enemy that spotted the player calls it in. Plays the alert animation,
// waits ReactionTime, then raises the alarm and wakes everyone nearby.
//
// Kill or stagger the caller during ReactionTime and the call never happens.
// That's how the player stays hidden.
[CreateAssetMenu(fileName = "AlertEnemies", menuName = "Skills/Utility Skills/AlertEnemies")]
public class AlertEnemies : SkillsScriptableObject
{
    [Tooltip("Which layer to search for other enemies.")]
    [SerializeField] private LayerMask TargetLayer;

    [Tooltip("Time between starting the call and it going through. The player's window to stop it.")]
    public float ReactionTime = 1f;

    public string AlertTrigger = "Alert";
    public int MaxAlerted = 50;

    [Tooltip("Blackboard bool set on every enemy the call reaches.")]
    public string AlertedVariable = "Alerted";

    [System.NonSerialized] private Collider[] alertBuffer;

    public override bool CanUseSkill(Enemy enemy, GameObject player)
    {
        // Not calling base - alerting doesn't need the player in range.
        // The cooldown is handled by Enemy.CanUseSkill.
        return !enemy.IsUsingSkill;
    }

    public override IEnumerator Execute(Enemy enemy, GameObject player)
    {
        if (alertBuffer == null || alertBuffer.Length != MaxAlerted)
            alertBuffer = new Collider[Mathf.Max(1, MaxAlerted)];

        enemy.Animator.SetTrigger(AlertTrigger);

        // If this gets interrupted, nothing below runs and the alarm never goes out.
        yield return new WaitForSeconds(ReactionTime);

        // The call got through. The caller saw the player, so it knows where they are.
        Vector3 seenAt = player != null ? player.transform.position : enemy.transform.position;
        AlertState.Raise(AlertTier.Engaged, seenAt);

        int count = Physics.OverlapSphereNonAlloc(
            enemy.transform.position, Range, alertBuffer, TargetLayer);

        for (int i = 0; i < count; i++)
        {
            if (alertBuffer[i].TryGetComponent(out BehaviorGraphAgent agent))
                agent.SetVariableValue(AlertedVariable, true);

            // One per frame so a big group doesn't spike a single frame.
            yield return null;
        }

        enemy.CompleteUtillitySkill();
    }

    public override void Interrupt(Enemy enemy)
    {
        base.Interrupt(enemy);

        // Has to happen on every exit, or IsUsingSkill stays true and this
        // enemy can never call again.
        if (enemy != null) enemy.CompleteUtillitySkill();
    }
}