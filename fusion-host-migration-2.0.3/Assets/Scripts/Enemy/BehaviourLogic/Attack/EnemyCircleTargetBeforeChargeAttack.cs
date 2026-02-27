using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "Attack-CircleTargetBeforeCharge", menuName = "EnemyLogic/AttackLogic/AttackCircleTargetBeforeCharge")]
public class EnemyCircleTargetBeforeChargeAttack : EnemyAttackSOBase
{
    public float circleRadius = 5f;
    public float circleSpeed = 100f;
    private float angle; // in radians
    public float chargeSpeed = 2000f;
    private float timer = 0f;
    public float timeTillCharge = 5f;
    public override void DoEnterLogic()
    {
        base.DoEnterLogic();
        timer = 0f;
        angle = 0f;
    }

    public override void DoExitLogic()
    {
        base.DoExitLogic();
    }

    public override void DoFrameUpdateLogic()
    {
        base.DoFrameUpdateLogic();

        Vector3 position = enemy.transform.position;
        position.y = 0; // Keep the enemy on the ground
        enemy.transform.position = position;
        
        timer += Time.deltaTime;
        if (timer < timeTillCharge)
        {
            enemy.transform.RotateAround(playerTransform.position, Vector3.up, circleSpeed * Time.deltaTime);
            angle += circleSpeed * Time.deltaTime * Mathf.Deg2Rad;
            // Calculate the new position on the circle
            Vector3 offset = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * circleRadius;
            enemy.transform.rotation = Quaternion.LookRotation(offset);
        }
        else
        {
            // Charge towards the target
            Vector3 chargeDirection = (playerTransform.transform.position - enemy.transform.position).normalized;
            Vector3 chargeVelocity = chargeDirection * chargeSpeed * Time.deltaTime;
            if (chargeVelocity != Vector3.zero)            {
                enemy.transform.rotation = Quaternion.LookRotation(chargeVelocity);
            }
            enemy.Move(chargeVelocity);
        }
    }

    public override void DoPhysicsUpdateLogic()
    {
        base.DoPhysicsUpdateLogic();
    }

    public override void DoAnimationTriggerEventLogic(Enemy.AnimationTriggerType triggerType)
    {
        base.DoAnimationTriggerEventLogic(triggerType);
    }
}
