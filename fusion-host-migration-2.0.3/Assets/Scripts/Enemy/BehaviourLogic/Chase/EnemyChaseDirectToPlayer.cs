using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "Chase-DirectToPlayer", menuName = "EnemyLogic/ChaseLogic/DirectToPlayer")]
public class EnemyChaseDirectToPlayer : EnemyChaseSOBase
{
    [SerializeField]
    private float chaseSpeedMultiplier = 1.2f;

    public override void DoEnterLogic()
    {
        base.DoEnterLogic();
    }

    public override void DoExitLogic()
    {
        base.DoExitLogic();
    }

    public override void DoFrameUpdateLogic()
    {
        base.DoFrameUpdateLogic();
    }

    public override void DoPhysicsUpdateLogic()
    {
        base.DoPhysicsUpdateLogic();

        Vector3 moveDirection = (playerTransform.position - enemy.transform.position).normalized;
        Vector3 velocity = moveDirection * enemy.speed * chaseSpeedMultiplier * Time.deltaTime;

        if (velocity != Vector3.zero)
        {
            enemy.transform.rotation = Quaternion.LookRotation(velocity);
        }
        
        Vector3 position = enemy.transform.position;
        position.y = 0; // Keep the enemy on the ground
        enemy.transform.position = position;
        
        enemy.Move(velocity);
    }

    public override void DoAnimationTriggerEventLogic(Enemy.AnimationTriggerType triggerType)
    {
        base.DoAnimationTriggerEventLogic(triggerType);
    }
}
