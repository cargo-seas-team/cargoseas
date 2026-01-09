using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class EnemyIdleState : EnemyState
{
    public float randomMoveRadius = 5f;
    private UnityEngine.Vector3 randomTargetPosition;

    public EnemyIdleState(Enemy enemy, EnemyStateMachine stateMachine) : base(enemy, stateMachine)
    {
    }

    public override void EnterState()
    {
        // Set enemy animation to idle if applicable
        Debug.Log("Entering Idle State");
        base.EnterState();
        SetRandomTargetPosition();
    }

    public override void ExitState()
    {
        Debug.Log("Exiting Idle State");
        base.ExitState();
    }

    public override void FrameUpdate()
    {
        // Check for conditions to transition to other states
        base.FrameUpdate();
        enemy.direction = (randomTargetPosition - enemy.transform.position).normalized;
        UnityEngine.Vector3 velocity = enemy.direction * enemy.speed * Time.deltaTime;
        enemy.Move(velocity);

        if (UnityEngine.Vector3.Distance(enemy.transform.position, randomTargetPosition) < 1f)
        {
            SetRandomTargetPosition();
        }
    }

    public override void PhysicsUpdate()
    {
        // Handle any physics-related updates while idle
        base.PhysicsUpdate();
    }

    public override void AnimationTriggerEvent(Enemy.AnimationTriggerType triggerType)
    {
        // Handle animation trigger events specific to idle state
        base.AnimationTriggerEvent(triggerType);
    }

    private void SetRandomTargetPosition()
    {
        UnityEngine.Vector2 randomCircle = Random.insideUnitCircle * randomMoveRadius;
        randomTargetPosition = enemy.transform.position + new UnityEngine.Vector3(randomCircle.x, 0, randomCircle.y);
    }
}
