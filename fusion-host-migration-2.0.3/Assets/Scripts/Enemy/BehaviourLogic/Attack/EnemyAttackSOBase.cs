using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class EnemyAttackSOBase : ScriptableObject
{
    protected Enemy enemy;
    protected Transform enemyTransform;
    protected GameObject gameObject;

    protected Transform playerTransform;

    public virtual void Initialize(GameObject gameObject, Enemy enemy)
    {
        this.enemy = enemy;
        this.enemyTransform = enemy.transform;
        this.gameObject = gameObject;
        playerTransform = GameObject.FindGameObjectWithTag("Player").transform;
    }

    public virtual void DoEnterLogic() {}
    public virtual void DoExitLogic()
    {
        ResetValues();
    }
    public virtual void DoFrameUpdateLogic() {}
    public virtual void DoPhysicsUpdateLogic() {}
    public virtual void DoAnimationTriggerEventLogic(Enemy.AnimationTriggerType triggerType) {}
    public virtual void ResetValues() {}
}
