using System.Collections;
using UnityEngine;

[CreateAssetMenu(fileName = "AlertEnemies", menuName = "Skills/Utility Skills/AlertEnemies")]
public class AlertEnemies : SkillsScriptableObject
{
    [SerializeField] private LayerMask TargetLayer;
    public int MaxAlerted = 50;
    public float Watchdog = 4f;        // give up if the animation events never arrive
    public float RecoveryTime = 0.15f; // small pause after the clip so it doesn't snap into the chase

    // Not saved in the asset, rebuilt on first use
    [System.NonSerialized] private Collider[] alertBuffer;

    public override bool CanUseSkill(Enemy enemy, GameObject player) => !enemy.IsUsingSkill;

    public override IEnumerator Execute(Enemy enemy, GameObject player)
    {
        if (alertBuffer == null || alertBuffer.Length != MaxAlerted)
            alertBuffer = new Collider[Mathf.Max(1, MaxAlerted)];

        enemy.StartAlertAnim();

        // Wait for the call frame. Dying, getting staggered or timing out cancels it.
        float giveUpAt = Time.time + Watchdog;
        while (!enemy.AlertCallSent)
        {
            if (!enemy.IsAlerting || enemy.IsDead || Time.time > giveUpAt)
            {
                if (enemy.IsAlerting && !enemy.IsDead)
                    Debug.LogWarning($"{name}: no OnAlertCallSent from {enemy.name} - is the event on the clip?");

                enemy.StopAlertAnim();
                enemy.CompleteUtillitySkill();
                yield break;
            }
            yield return null;
        }

        // The call went out
        Vector3 seenAt = player != null ? player.transform.position : enemy.transform.position;
        AlertState.Raise(AlertTier.Engaged, seenAt);

        // Nearby enemies go to where the player was, they don't get to know where he is now
        int count = Physics.OverlapSphereNonAlloc(enemy.transform.position, Range, alertBuffer, TargetLayer);
        for (int i = 0; i < count; i++)
        {
            Enemy other = alertBuffer[i].GetComponentInParent<Enemy>();
            if (other != null && other != enemy) other.InvestigateAt(seenAt);
            yield return null;
        }

        // Let the clip finish so he doesn't slide into the chase
        giveUpAt = Time.time + Watchdog;
        while (enemy.IsAlerting && !enemy.AlertAnimFinished && Time.time < giveUpAt)
            yield return null;

        if (enemy.IsAlerting && RecoveryTime > 0f)
            yield return new WaitForSeconds(RecoveryTime);

        enemy.StopAlertAnim();
        enemy.CompleteUtillitySkill();
    }

    public override void Interrupt(Enemy enemy)
    {
        base.Interrupt(enemy);
        if (enemy == null) return;

        enemy.StopAlertAnim();
        enemy.CompleteUtillitySkill();
    }
}