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
    }

    public override void DoPhysicsUpdateLogic()
    {
        base.DoPhysicsUpdateLogic();

        // Keep enemy flat
        Vector3 position = enemy.transform.position;
        position.y = 0;
        enemy.transform.position = position;

        timer += Time.deltaTime;

        if (timer < timeTillCharge)
        {
            // Advance the angle
            angle += circleSpeed * Time.deltaTime * Mathf.Deg2Rad;

            // Drive position directly from angle — no RotateAround needed
            Vector3 offset = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * circleRadius;
            enemy.transform.position = playerTransform.position + offset;

            // The tangent of a circle is perpendicular to the radius
            // Rotating offset 90 degrees on Y gives the forward-facing direction along the circle
            Vector3 tangent = new Vector3(-Mathf.Sin(angle), 0, Mathf.Cos(angle));
            enemy.transform.rotation = Quaternion.LookRotation(tangent);
        }
        else
        {
            // Zero Y before normalizing to prevent upward tilt
            Vector3 chargeDirection = playerTransform.position - enemy.transform.position;
            chargeDirection.y = 0;
            chargeDirection.Normalize();

            enemy.transform.rotation = Quaternion.LookRotation(chargeDirection);
            enemy.Move(chargeDirection * chargeSpeed * Time.deltaTime);
        }
    }

    public override void DoAnimationTriggerEventLogic(Enemy.AnimationTriggerType triggerType)
    {
        base.DoAnimationTriggerEventLogic(triggerType);
    }
}
