using System;
using System.Collections;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// RPG enemy AI with patrol, aggro/leash, attack telegraph, knockback, healthbar, NavMesh support, and loot drops.
/// </summary>
public class EnemyAI : MonoBehaviour
{
    public static event Action<EnemyAI> OnAnyEnemyKilled;

    private static readonly int ColorPropId = Shader.PropertyToID("_BaseColor");
    private static readonly int LegacyColorPropId = Shader.PropertyToID("_Color");

    [Header("Info & Stats")]
    public string enemyName = "Лісовий гоблін";
    public float maxHealth = 60f;
    public float attackDamage = 12f;
    public float attackRange = 2.1f;
    public float attackCooldown = 1.3f;
    public float attackWindup = 0.28f;

    [Header("Movement & Aggro")]
    public float chaseRange = 14f;
    public float leashDistance = 24f;
    public float moveSpeed = 3.2f;
    public float patrolRadius = 5f;
    public float groundOffset = 0.9f;
    public bool snapToGround = true;

    [Header("Rewards, Loot & Respawn")]
    public int xpReward = 25;
    public int coinReward = 15;
    public ItemData dropItem;
    [Range(0f, 1f)] public float dropChance = 0.45f;
    public float respawnDelay = 15f;

    private float health;
    private Vector3 homePos;
    private Vector3 patrolTarget;
    private Transform playerTransform;
    private PlayerStats playerStats;
    private float nextAttackTime;
    private float nextPatrolPickTime;
    private bool isDead;
    private bool isAttacking;
    private bool returningHome;

    private Vector3 knockbackVelocity;
    private NavMeshAgent navAgent;
    private Renderer bodyRenderer;
    private MaterialPropertyBlock propBlock;
    private Color baseColor = Color.red;
    private Coroutine flashRoutine;
    private Coroutine attackRoutine;

    public float Health => health;
    public float MaxHealth => maxHealth;
    public bool IsDead => isDead;

    private void Awake()
    {
        int enemyLayer = LayerMask.NameToLayer("Enemy");
        if (enemyLayer >= 0 && gameObject.layer == 0)
        {
            gameObject.layer = enemyLayer;
        }

        navAgent = GetComponent<NavMeshAgent>();
        bodyRenderer = GetComponentInChildren<Renderer>();
        propBlock = new MaterialPropertyBlock();

        if (bodyRenderer != null && bodyRenderer.sharedMaterial != null)
        {
            if (bodyRenderer.sharedMaterial.HasProperty(ColorPropId))
            {
                baseColor = bodyRenderer.sharedMaterial.GetColor(ColorPropId);
            }
            else if (bodyRenderer.sharedMaterial.HasProperty(LegacyColorPropId))
            {
                baseColor = bodyRenderer.sharedMaterial.GetColor(LegacyColorPropId);
            }
        }

        if (GetComponent<EnemyHealthBar>() == null)
        {
            EnemyHealthBar bar = gameObject.AddComponent<EnemyHealthBar>();
            bar.Initialize(this, 1.55f);
        }
    }

    private void Start()
    {
        if (snapToGround)
        {
            GroundSnap.SnapTransform(transform, groundOffset);
        }
        homePos = transform.position;
        patrolTarget = homePos;
        health = maxHealth;

        if (navAgent != null && !navAgent.isOnNavMesh)
        {
            navAgent.enabled = false;
        }

        FindPlayer();
    }

    private void Update()
    {
        if (isDead || GameHUD.IsMenuOpen) return;

        if (knockbackVelocity.sqrMagnitude > 0.05f)
        {
            MoveStep(knockbackVelocity * Time.deltaTime);
            knockbackVelocity = Vector3.Lerp(knockbackVelocity, Vector3.zero, Time.deltaTime * 10f);
        }

        if (playerTransform == null)
        {
            FindPlayer();
            return;
        }

        if (isAttacking)
        {
            FaceTarget(playerTransform.position);
            return;
        }

        float distFromHome = Vector3.Distance(transform.position, homePos);
        if (returningHome)
        {
            health = Mathf.Min(maxHealth, health + maxHealth * 0.25f * Time.deltaTime);
            MoveToward(homePos, moveSpeed * 1.2f);
            if (distFromHome <= 1.5f)
            {
                returningHome = false;
                health = maxHealth;
            }
            return;
        }

        float distToPlayer = Vector3.Distance(transform.position, playerTransform.position);

        if (distFromHome > leashDistance && distToPlayer > attackRange)
        {
            returningHome = true;
            return;
        }

        if (distToPlayer <= attackRange)
        {
            StopNavAgent();
            FaceTarget(playerTransform.position);
            if (Time.time >= nextAttackTime)
            {
                nextAttackTime = Time.time + attackCooldown;
                attackRoutine = StartCoroutine(AttackTelegraphRoutine());
            }
        }
        else if (distToPlayer <= chaseRange)
        {
            MoveToward(playerTransform.position, moveSpeed);
        }
        else
        {
            Patrol();
        }
    }

    public void ApplyKnockback(Vector3 impulse)
    {
        if (isDead) return;
        impulse.y = 0f;
        knockbackVelocity += impulse;
    }

    public void TakeDamage(float amount, GameObject attacker, bool isHeavy = false)
    {
        if (isDead || amount <= 0f) return;

        health = Mathf.Max(0f, health - amount);
        returningHome = false;
        DamagePopup.Spawn(transform.position + Vector3.up * 1.1f, amount, isHeavy);

        if (flashRoutine != null) StopCoroutine(flashRoutine);
        flashRoutine = StartCoroutine(FlashColor(Color.white, 0.12f));

        if (health <= 0f)
        {
            Die(attacker);
        }
    }

    private void FindPlayer()
    {
        GameObject playerGo = GameObject.FindGameObjectWithTag("Player");
        if (playerGo != null)
        {
            playerTransform = playerGo.transform;
            playerStats = playerGo.GetComponent<PlayerStats>();
        }
    }

    private void Patrol()
    {
        if (Time.time >= nextPatrolPickTime || Vector3.Distance(transform.position, patrolTarget) < 0.8f)
        {
            Vector2 rnd = UnityEngine.Random.insideUnitCircle * patrolRadius;
            patrolTarget = homePos + new Vector3(rnd.x, 0f, rnd.y);
            nextPatrolPickTime = Time.time + UnityEngine.Random.Range(2.5f, 5f);
        }

        MoveToward(patrolTarget, moveSpeed * 0.55f);
    }

    private void MoveToward(Vector3 target, float speed)
    {
        if (navAgent != null && navAgent.enabled && navAgent.isOnNavMesh)
        {
            navAgent.isStopped = false;
            navAgent.speed = speed;
            navAgent.SetDestination(target);
            return;
        }

        Vector3 dir = target - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f) return;

        Vector3 moveDir = dir.normalized;

        // Simple obstacle avoidance when no NavMesh is baked yet.
        int obstacleMask = GroundSnap.GetGroundMask();
        if (Physics.Raycast(transform.position + Vector3.up * 0.3f, moveDir, 1.1f, obstacleMask, QueryTriggerInteraction.Ignore))
        {
            Vector3 rightSide = Vector3.Cross(Vector3.up, moveDir);
            if (!Physics.Raycast(transform.position + Vector3.up * 0.3f, (moveDir + rightSide).normalized, 1.1f, obstacleMask, QueryTriggerInteraction.Ignore))
            {
                moveDir = (moveDir + rightSide).normalized;
            }
            else
            {
                moveDir = (moveDir - rightSide).normalized;
            }
        }

        MoveStep(moveDir * (speed * Time.deltaTime));
        FaceTarget(transform.position + moveDir);
    }

    private void MoveStep(Vector3 step)
    {
        Vector3 nextPos = transform.position + step;
        if (GroundSnap.TryGetGroundY(nextPos, out float groundY, 80f, transform))
        {
            nextPos.y = groundY + groundOffset;
        }
        transform.position = nextPos;
    }

    private void StopNavAgent()
    {
        if (navAgent != null && navAgent.enabled && navAgent.isOnNavMesh)
        {
            navAgent.isStopped = true;
        }
    }

    private void FaceTarget(Vector3 target)
    {
        Vector3 lookDir = target - transform.position;
        lookDir.y = 0f;
        if (lookDir.sqrMagnitude > 0.001f)
        {
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(lookDir), 10f * Time.deltaTime);
        }
    }

    private IEnumerator AttackTelegraphRoutine()
    {
        isAttacking = true;
        SetTint(new Color(1f, 0.55f, 0.15f, 1f));
        yield return new WaitForSeconds(attackWindup);
        SetTint(baseColor);

        if (!isDead && !GameHUD.IsMenuOpen && playerTransform != null && playerStats != null)
        {
            float dist = Vector3.Distance(transform.position, playerTransform.position);
            if (dist <= attackRange + 0.65f)
            {
                playerStats.TakeDamage(attackDamage);
            }
        }

        isAttacking = false;
    }

    private void Die(GameObject attacker)
    {
        isDead = true;
        isAttacking = false;
        knockbackVelocity = Vector3.zero;
        if (attackRoutine != null) StopCoroutine(attackRoutine);
        if (flashRoutine != null) StopCoroutine(flashRoutine);
        SetTint(baseColor);
        StopNavAgent();

        if (attacker != null)
        {
            PlayerStats stats = attacker.GetComponent<PlayerStats>();
            if (stats != null)
            {
                stats.AddCoins(coinReward);
                stats.AddXp(xpReward);
            }
        }

        TrySpawnLootDrop();
        OnAnyEnemyKilled?.Invoke(this);

        if (respawnDelay > 0f)
        {
            StartCoroutine(RespawnRoutine());
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void TrySpawnLootDrop()
    {
        if (dropItem == null || UnityEngine.Random.value > dropChance) return;

        GameObject dropGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        dropGo.name = $"{dropItem.itemName}_Drop";
        dropGo.transform.position = transform.position + Vector3.up * 0.5f;
        dropGo.transform.localScale = Vector3.one * 0.42f;

        Collider col = dropGo.GetComponent<Collider>();
        if (col != null) col.isTrigger = true;

        Renderer rend = dropGo.GetComponent<Renderer>();
        if (rend != null)
        {
            MaterialPropertyBlock block = new MaterialPropertyBlock();
            Color dropColor = dropItem.itemType == ItemType.Potion
                ? new Color(0.9f, 0.2f, 0.35f, 1f)
                : new Color(0.35f, 0.85f, 1f, 1f);
            block.SetColor(ColorPropId, dropColor);
            block.SetColor(LegacyColorPropId, dropColor);
            rend.SetPropertyBlock(block);
        }

        Pickup pickup = dropGo.AddComponent<Pickup>();
        pickup.kind = Pickup.Kind.Item;
        pickup.itemData = dropItem;
        pickup.itemAmount = 1;
        pickup.xpReward = 5;
        pickup.groundOffset = 0.5f;
    }

    private IEnumerator FlashColor(Color color, float duration)
    {
        SetTint(color);
        yield return new WaitForSeconds(duration);
        SetTint(baseColor);
        flashRoutine = null;
    }

    private void SetTint(Color color)
    {
        if (bodyRenderer == null || propBlock == null) return;
        bodyRenderer.GetPropertyBlock(propBlock);
        propBlock.SetColor(ColorPropId, color);
        propBlock.SetColor(LegacyColorPropId, color);
        bodyRenderer.SetPropertyBlock(propBlock);
    }

    private IEnumerator RespawnRoutine()
    {
        SetVisualsActive(false);
        yield return new WaitForSeconds(respawnDelay);

        transform.position = homePos;
        health = maxHealth;
        isDead = false;
        returningHome = false;
        SetTint(baseColor);
        SetVisualsActive(true);
    }

    private void SetVisualsActive(bool active)
    {
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
        {
            r.enabled = active;
        }
        foreach (Collider c in GetComponentsInChildren<Collider>(true))
        {
            c.enabled = active;
        }
    }
}
