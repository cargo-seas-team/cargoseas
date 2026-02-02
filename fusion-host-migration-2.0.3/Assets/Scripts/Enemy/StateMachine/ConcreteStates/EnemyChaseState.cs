using System.Collections;
using System.Collections.Generic;
using System.Numerics;
using UnityEngine;

public class EnemyChaseState : EnemyState
{
    public EnemyChaseState(Enemy enemy, EnemyStateMachine stateMachine) : base(enemy, stateMachine)
    {
    }

    public override void EnterState()
    {
        // Set enemy animation to chase if applicable
        Debug.Log("Entering Chase State");
        base.EnterState();
        enemy.chaseSOInstance.DoEnterLogic();
    }

    public override void ExitState()
    {
        Debug.Log("Exiting Chase State");
        base.ExitState();
        enemy.chaseSOInstance.DoExitLogic();
    }

    public override void FrameUpdate()
    {
        // Check for conditions to transition to other states
        base.FrameUpdate();
        enemy.chaseSOInstance.DoFrameUpdateLogic();
    }

    public override void PhysicsUpdate()
    {
        // Handle any physics-related updates while chasing
        base.PhysicsUpdate();
        enemy.chaseSOInstance.DoPhysicsUpdateLogic();
    }

    public override void AnimationTriggerEvent(Enemy.AnimationTriggerType triggerType)
    {
        // Handle animation trigger events specific to chase state
        base.AnimationTriggerEvent(triggerType);
        enemy.chaseSOInstance.DoAnimationTriggerEventLogic(triggerType);
    }
}