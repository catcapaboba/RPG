using UnityEngine;

/// <summary>
/// Tunable settings for player movement, camera look, stats, combat, and dodge.
/// </summary>
[CreateAssetMenu(fileName = "PlayerSettings", menuName = "RPG/Player Settings")]
public class PlayerSettings : ScriptableObject
{
    [Header("Movement")]
    public float walkSpeed = 5.5f;
    public float sprintSpeed = 9f;
    public float gravity = -18f;
    public float jumpHeight = 1.8f;

    [Header("Camera")]
    public float mouseSensitivity = 2.2f;
    public float maxLookAngle = 80f;

    [Header("Stats")]
    public float maxHealth = 100f;
    public float maxStamina = 100f;
    public float sprintStaminaCost = 22f;
    public float staminaRegen = 16f;

    [Header("Combat & Dodge")]
    public float baseAttackDamage = 25f;
    public float attackRange = 2.8f;
    public float attackCooldown = 0.45f;
    public float heavyAttackMultiplier = 1.75f;
    public float heavyAttackStaminaCost = 24f;
    public float attackKnockback = 5.5f;
    public float dodgeSpeed = 13f;
    public float dodgeDuration = 0.18f;
    public float dodgeStaminaCost = 22f;
    public float dodgeCooldown = 0.7f;
}
