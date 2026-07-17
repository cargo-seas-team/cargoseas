using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class EnemyIdleState : EnemyState
{

    public EnemyIdleState(Enemy enemy, EnemyStateMachine stateMachine) : base(enemy, stateMachine)
    {
    }

    public override void EnterState()
    {
        // Set enemy animation to idle if applicable
        Debug.Log("Entering Idle State");
        base.EnterState();
        enemy.idleSOInstance.DoEnterLogic();
    }

    public override void ExitState()
    {
        Debug.Log("Exiting Idle State");
        base.ExitState();
        enemy.idleSOInstance.DoExitLogic();
    }

    public override void FrameUpdate()
    {
        // Check for conditions to transition to other states
        base.FrameUpdate();
        enemy.idleSOInstance.DoFrameUpdateLogic();
    }

    public override void PhysicsUpdate()
    {
        // Handle any physics-related updates while idle
        base.PhysicsUpdate();
        enemy.idleSOInstance.DoPhysicsUpdateLogic();
    }

    public override void AnimationTriggerEvent(Enemy.AnimationTriggerType triggerType)
    {
        // Handle animation trigger events specific to idle state
        base.AnimationTriggerEvent(triggerType);
        enemy.idleSOInstance.DoAnimationTriggerEventLogic(triggerType);
    }
}
