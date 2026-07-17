using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class EnemyAttackState : EnemyState
{
    public EnemyAttackState(Enemy enemy, EnemyStateMachine stateMachine) : base(enemy, stateMachine)
    {
    }

    public override void EnterState()
    {
        Debug.Log("Entering Attack State");
        base.EnterState();
        enemy.attackSOInstance.DoEnterLogic();
    }

    public override void ExitState()
    {
        Debug.Log("Exiting Attack State");
        base.ExitState();
        enemy.attackSOInstance.DoExitLogic();
    }

    public override void FrameUpdate()
    {
        // Check for conditions to transition to other states
        base.FrameUpdate();
        enemy.attackSOInstance.DoFrameUpdateLogic();
    }

    public override void PhysicsUpdate()
    {
        // Handle any physics-related updates while attacking
        base.PhysicsUpdate();
        enemy.attackSOInstance.DoPhysicsUpdateLogic();
    }

    public override void AnimationTriggerEvent(Enemy.AnimationTriggerType triggerType)
    {
        // Handle animation trigger events specific to attack state
        base.AnimationTriggerEvent(triggerType);
        enemy.attackSOInstance.DoAnimationTriggerEventLogic(triggerType);
    }
}
