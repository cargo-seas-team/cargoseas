using System.Collections;
using System.Collections.Generic;
using System.Numerics;
using UnityEngine;

public class Enemy : MonoBehaviour
{
    public enum AnimationTriggerType
    {
        EnemyDamaged,
        EnemyPlayMovementSound
    }
    public float maxHealth = 100f;
    private float currentHealth;
    public float speed = 100f;
    public Rigidbody rb;

    public EnemyStateMachine stateMachine;
    public EnemyIdleState idleState;
    public EnemyChaseState chaseState;
    public EnemyAttackState attackState;

    [SerializeField]
    private EnemyIdleSOBase idleSO;
    [SerializeField]
    private EnemyChaseSOBase chaseSO;
    [SerializeField]
    private EnemyAttackSOBase attackSO;
    public EnemyIdleSOBase idleSOInstance;
    public EnemyChaseSOBase chaseSOInstance;
    public EnemyAttackSOBase attackSOInstance;

    public bool isAggroed = false;
    public bool isWithinAttackRange = false;

    private void Awake()
    {
        idleSOInstance = Instantiate(idleSO);
        chaseSOInstance = Instantiate(chaseSO);
        attackSOInstance = Instantiate(attackSO);

        stateMachine = new EnemyStateMachine();
        idleState = new EnemyIdleState(this, stateMachine);
        chaseState = new EnemyChaseState(this, stateMachine);
        attackState = new EnemyAttackState(this, stateMachine);
    }

    // Start is called before the first frame update
    void Start()
    {
        currentHealth = maxHealth;
        rb = GetComponent<Rigidbody>();

        idleSOInstance.Initialize(gameObject, this);
        chaseSOInstance.Initialize(gameObject, this);   
        attackSOInstance.Initialize(gameObject, this);

        stateMachine.Initialize(idleState);
    }

    // Update is called once per frame
    void Update()
    {
        stateMachine.currentState.FrameUpdate();
    }

    // void FixedUpdate()
    // {
    //     stateMachine.currentState.PhysicsUpdate();
    // }

    public virtual void TakeDamage(float damageAmount)
    {
        currentHealth -= damageAmount;
        if (currentHealth <= 0)
        {
            Die();
        }
    }

    public virtual void Die()
    {
        Destroy(gameObject);
    }

    public virtual void Move(UnityEngine.Vector3 velocity)
    {
        rb.velocity = velocity;
    }

    private void AnimationTriggerEvent(AnimationTriggerType triggerType)
    {
        stateMachine.currentState.AnimationTriggerEvent(triggerType);
    }

    public void SetAggroed(bool isAggroed)
    {
        this.isAggroed = isAggroed;
    }

    public void SetWithinAttackRange(bool isWithinAttackRange)
    {
        this.isWithinAttackRange = isWithinAttackRange;
    }
}
