using System.Collections;
using System.Collections.Generic;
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
    }

    public override void ExitState()
    {
        Debug.Log("Exiting Chase State");
        base.ExitState();
    }

    public override void FrameUpdate()
    {
        // Check for conditions to transition to other states
        base.FrameUpdate();
    }

    public override void PhysicsUpdate()
    {
        // Handle any physics-related updates while chasing
        base.PhysicsUpdate();
    }

    public override void AnimationTriggerEvent(Enemy.AnimationTriggerType triggerType)
    {
        // Handle animation trigger events specific to chase state
        base.AnimationTriggerEvent(triggerType);
    }
}