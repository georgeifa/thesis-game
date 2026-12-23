using UnityEngine;

// Kill N enemies at the zone. The outpost objective.
//
// Kills are pushed in by MissionManager.ReportEnemyKilled rather than this
// subscribing to anything - see the note there. Hits come in the same way,
// so shooting one of the outpost's guards from anywhere starts the attack.
public class Eliminate : MissionObjective
{
    [Header("Eliminate")]
    public int killsRequired = 12;

    [Tooltip("When the player is inside, a kill counts if the enemy died within this distance of the centre. Zone radius + about 30.")]
    public float killReach = 45f;

    int killed;

    public int Killed => killed;
    public int Remaining => Mathf.Max(0, killsRequired - killed);

    public override float Progress => killsRequired > 0 ? (float)killed / killsRequired : 1f;
    public override string ProgressText => $"{killed}/{killsRequired}";

    protected override void OnSetup()
    {
        killed = 0;
    }

    // Nothing to do per frame - progress only moves when something dies. The
    // base still ticks it for the OnEnter check, the alarm and the time limit.
    protected override void OnTick(float dt) { }

    // One of the outpost's guards was hit, from wherever - the attack has
    // started. "The outpost's" = its home is inside the zone, so a guard lured
    // out by a grenade still counts. Director enemies have no home.
    public void RegisterHit(Enemy enemy)
    {
        if (State != ObjectiveState.Dormant) return;
        if (enemy == null || !enemy.HasHome || !IsInZone(enemy.HomePoint)) return;

        Activate();
    }

    public void RegisterKill(Vector3 where)
    {
        if (State != ObjectiveState.Active) return;

        // Counts if the enemy died inside the zone, wherever the player is...
        bool enemyInside = IsInZone(where);

        // ...or if the player is inside and it died within reach. Not a patrol
        // picked off 60m past the edge.
        bool playerInside = PlayerInRange();
        bool inReach = (where - Centre).sqrMagnitude <= killReach * killReach;

        if (!enemyInside && !(playerInside && inReach)) return;

        killed++;

        if (killed >= killsRequired)
            Complete();
    }
}