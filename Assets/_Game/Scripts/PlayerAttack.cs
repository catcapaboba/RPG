using UnityEngine;

/// <summary>
/// Handles melee light/heavy attacks, knockback, VFX, potion hotkey, and [E] world interactions.
/// </summary>
public class PlayerAttack : MonoBehaviour
{
    public PlayerSettings settings;
    public Camera playerCamera;
    public float attackDamage = 25f;
    public float attackRange = 2.8f;
    public float attackCooldown = 0.45f;
    public float interactRange = 3.4f;
    public GameObject hitVfxPrefab;

    private PlayerStats stats;
    private Inventory inventory;
    private WeaponVisual weaponVisual;
    private float nextAttackTime;

    public IInteractable CurrentTarget { get; private set; }

    private void Awake()
    {
        stats = GetComponent<PlayerStats>();
        inventory = GetComponent<Inventory>();
        if (playerCamera == null)
        {
            playerCamera = GetComponentInChildren<Camera>();
        }

        if (playerCamera != null)
        {
            weaponVisual = playerCamera.GetComponent<WeaponVisual>();
            if (weaponVisual == null)
            {
                weaponVisual = playerCamera.gameObject.AddComponent<WeaponVisual>();
            }
        }
    }

    private void Update()
    {
        if (GameHUD.IsMenuOpen)
        {
            CurrentTarget = null;
            return;
        }

        UpdateInteractTarget();

        if (Input.GetKeyDown(KeyCode.E) && CurrentTarget != null)
        {
            CurrentTarget.Interact(gameObject);
        }

        if (Input.GetKeyDown(KeyCode.H) && inventory != null)
        {
            inventory.UseFirstPotion();
        }

        if (Time.time >= nextAttackTime)
        {
            if (Input.GetMouseButtonDown(0))
            {
                PerformAttack(false);
            }
            else if (Input.GetMouseButtonDown(1))
            {
                float heavyCost = settings != null ? settings.heavyAttackStaminaCost : 24f;
                if (stats == null || stats.UseStamina(heavyCost))
                {
                    PerformAttack(true);
                }
                else
                {
                    GameHUD.ShowToast("Недостатньо стаміни!");
                }
            }
        }
    }

    private void UpdateInteractTarget()
    {
        CurrentTarget = null;
        if (playerCamera == null) return;

        int mask = GetNonPlayerMask();
        Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
        if (Physics.Raycast(ray, out RaycastHit hit, interactRange, mask, QueryTriggerInteraction.Collide))
        {
            if (hit.collider.transform.IsChildOf(transform)) return;
            IInteractable interactable = hit.collider.GetComponentInParent<IInteractable>();
            if (interactable != null && interactable.CanInteract(gameObject))
            {
                CurrentTarget = interactable;
            }
        }
    }

    private void PerformAttack(bool isHeavy)
    {
        float cd = settings != null ? settings.attackCooldown : attackCooldown;
        if (isHeavy) cd *= 1.35f;

        float baseDmg = (settings != null ? settings.baseAttackDamage : attackDamage)
            + (stats != null ? stats.GetAttackBonus() : 0f)
            + (inventory != null ? inventory.EquippedDamageBonus : 0f);
        float mult = isHeavy ? (settings != null ? settings.heavyAttackMultiplier : 1.75f) : 1f;
        float dmg = baseDmg * mult;

        float range = settings != null ? settings.attackRange : attackRange;
        if (isHeavy) range += 0.35f;

        nextAttackTime = Time.time + cd;
        if (weaponVisual != null)
        {
            weaponVisual.PlaySwing(isHeavy);
        }

        if (playerCamera == null) return;

        int mask = GetNonPlayerMask();
        Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
        EnemyAI hitEnemy = null;
        Vector3 hitPoint = playerCamera.transform.position + playerCamera.transform.forward * (range * 0.7f);

        if (Physics.Raycast(ray, out RaycastHit hit, range, mask, QueryTriggerInteraction.Ignore))
        {
            if (!hit.collider.transform.IsChildOf(transform))
            {
                hitEnemy = hit.collider.GetComponentInParent<EnemyAI>();
                hitPoint = hit.point;
            }
        }

        if (hitEnemy == null)
        {
            Vector3 hitCenter = playerCamera.transform.position + playerCamera.transform.forward * (range * 0.65f);
            Collider[] cols = Physics.OverlapSphere(hitCenter, 1.15f, mask, QueryTriggerInteraction.Ignore);
            foreach (Collider col in cols)
            {
                if (col.transform.IsChildOf(transform)) continue;
                hitEnemy = col.GetComponentInParent<EnemyAI>();
                if (hitEnemy != null)
                {
                    hitPoint = col.ClosestPoint(hitCenter);
                    break;
                }
            }
        }

        if (hitEnemy != null)
        {
            hitEnemy.TakeDamage(dmg, gameObject, isHeavy);

            float knockback = settings != null ? settings.attackKnockback : 5.5f;
            if (isHeavy) knockback *= 1.6f;
            Vector3 pushDir = (hitEnemy.transform.position - transform.position);
            pushDir.y = 0f;
            if (pushDir.sqrMagnitude > 0.001f)
            {
                hitEnemy.ApplyKnockback(pushDir.normalized * knockback);
            }

            PlayerLook.TriggerShake(isHeavy ? 0.9f : 0.45f);
            SpawnHitVfx(hitPoint);
        }
    }

    private void SpawnHitVfx(Vector3 pos)
    {
        if (hitVfxPrefab != null)
        {
            GameObject vfx = Instantiate(hitVfxPrefab, pos, Quaternion.identity);
            Destroy(vfx, 2f);
        }
    }

    private static int GetNonPlayerMask()
    {
        int mask = ~0;
        int playerLayer = LayerMask.NameToLayer("Player");
        if (playerLayer >= 0)
        {
            mask &= ~(1 << playerLayer);
        }
        return mask;
    }
}
