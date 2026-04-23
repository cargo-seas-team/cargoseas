using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "Idle-RandomWander", menuName = "EnemyLogic/IdleLogic/RandomWander")]
public class EnemyIdleRandomWander : EnemyIdleSOBase
{
    public float wanderRadius = 40f;
    public float wanderInterval = 3f;

    private Vector3 randomTargetPosition;
    private float wanderTimer;

    public override void DoEnterLogic()
    {
        base.DoEnterLogic();
        SetNewRandomTargetPosition();
        wanderTimer = 0f;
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

        wanderTimer += Time.deltaTime;
        if (wanderTimer >= wanderInterval)
        {
            SetNewRandomTargetPosition();
            wanderTimer = 0f;
        }

        Vector3 moveDirection = (randomTargetPosition - enemy.transform.position).normalized;
        Vector3 velocity = moveDirection * enemy.speed * Time.deltaTime;
        enemy.Move(velocity);

        if (velocity != Vector3.zero)
        {
            enemy.transform.rotation = Quaternion.LookRotation(velocity);
        }

        Vector3 position = enemy.transform.position;
        position.y = 0; // Keep the enemy on the ground
        enemy.transform.position = position;
        
        if (Vector3.Distance(enemy.transform.position, randomTargetPosition) < 1f)
        {
            SetNewRandomTargetPosition();
        }
    }

    private void SetNewRandomTargetPosition()
    {
        Vector2 randomCircle = Random.insideUnitCircle * wanderRadius;
        randomTargetPosition = enemy.transform.position + new Vector3(randomCircle.x, 0, randomCircle.y);
    }
}
