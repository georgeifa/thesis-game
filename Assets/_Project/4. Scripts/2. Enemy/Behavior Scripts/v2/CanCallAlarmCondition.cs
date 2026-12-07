using System;
using Unity.Behavior;
using UnityEngine;

[Serializable, Unity.Properties.GeneratePropertyBag]
[Condition(name: "Can Call Alarm", story: "[Enemy] can call the alarm ([Player])", category: "Conditions", id: "aee3a76244516081e9e5df2c2ab9809d")]
public partial class CanCallAlarmCondition : Condition
{

    [SerializeReference] public BlackboardVariable<Enemy> Enemy;
    [SerializeReference] public BlackboardVariable<GameObject> Player;


    Enemy enemy;

    public override bool IsTrue()
    {
        if(Enemy?.Value == null || Player?.Value == null) return false;

        enemy = Enemy.Value;

        // Only while nobody knows we're here. Once the alarm is up there's
        // no point stopping to shout again.
        if (AlertState.Current != AlertTier.Covert) return false;

        // Only the alert call - the kamikaze uses the utility slot too.
        if (!enemy.hasUtilitySkill || enemy.UtilitySkill is not AlertEnemies) return false;

        // Enemy's version checks the cooldown as well as the skill's own rule.
        return enemy.CanUseSkill(Player.Value);

    }

    public override void OnStart()
    {
    }

    public override void OnEnd()
    {
    }
}
