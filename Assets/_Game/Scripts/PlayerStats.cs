using System;
using UnityEngine;

/// <summary>
/// Tracks player health, stamina, level, XP, coins, damage feedback, and respawn behavior.
/// </summary>
public class PlayerStats : MonoBehaviour
{
    public PlayerSettings settings;

    [Header("Base Stats")]
    public float maxHealth = 100f;
    public float maxStamina = 100f;
    public float staminaRegen = 16f;

    public float Health { get; private set; }
    public float MaxHealth => settings != null ? settings.maxHealth : maxHealth;
    public float Stamina { get; private set; }
    public float MaxStamina => settings != null ? settings.maxStamina : maxStamina;

    public int Level { get; private set; } = 1;
    public int Xp { get; private set; }
    public int XpToNextLevel => Level * 50;
    public int Coins { get; private set; }

    private Vector3 spawnPosition;
    private float lastStaminaUseTime;
    private PlayerMovement movement;

    public event Action OnStatsChanged;
    public event Action<float> OnDamaged;

    private void Awake()
    {
        spawnPosition = transform.position;
        movement = GetComponent<PlayerMovement>();
        Health = MaxHealth;
        Stamina = MaxStamina;
    }

    private void Update()
    {
        if (Time.time - lastStaminaUseTime >= 0.7f && Stamina < MaxStamina)
        {
            float regen = settings != null ? settings.staminaRegen : staminaRegen;
            Stamina = Mathf.Min(MaxStamina, Stamina + regen * Time.deltaTime);
            OnStatsChanged?.Invoke();
        }
    }

    public bool UseStamina(float amount)
    {
        if (amount <= 0f) return true;
        if (Stamina < amount) return false;

        Stamina -= amount;
        lastStaminaUseTime = Time.time;
        OnStatsChanged?.Invoke();
        return true;
    }

    public bool RestoreStamina(float amount)
    {
        if (amount <= 0f || Stamina >= MaxStamina) return false;

        Stamina = Mathf.Min(MaxStamina, Stamina + amount);
        OnStatsChanged?.Invoke();
        return true;
    }

    public void TakeDamage(float amount)
    {
        if (amount <= 0f) return;
        if (movement != null && movement.IsDodging)
        {
            GameHUD.ShowToast("Ухилення!");
            return;
        }

        Health = Mathf.Max(0f, Health - amount);
        OnStatsChanged?.Invoke();
        OnDamaged?.Invoke(amount);
        PlayerLook.TriggerShake(1.6f);

        if (Health <= 0f)
        {
            Respawn();
        }
    }

    public bool Heal(float amount)
    {
        if (amount <= 0f || Health >= MaxHealth) return false;

        Health = Mathf.Min(MaxHealth, Health + amount);
        OnStatsChanged?.Invoke();
        return true;
    }

    public void AddCoins(int amount)
    {
        if (amount <= 0) return;
        Coins += amount;
        OnStatsChanged?.Invoke();
        GameHUD.ShowToast($"+{amount} монет");
    }

    public bool SpendCoins(int amount)
    {
        if (amount <= 0) return true;
        if (Coins < amount) return false;

        Coins -= amount;
        OnStatsChanged?.Invoke();
        return true;
    }

    public void AddXp(int amount)
    {
        if (amount <= 0) return;
        Xp += amount;

        while (Xp >= XpToNextLevel)
        {
            Xp -= XpToNextLevel;
            Level++;
            Health = MaxHealth;
            Stamina = MaxStamina;
            GameHUD.ShowToast($"Новий рівень: {Level}!");
        }

        OnStatsChanged?.Invoke();
    }

    public float GetAttackBonus()
    {
        return (Level - 1) * 5f;
    }

    public void SetSpawnPoint(Vector3 pos)
    {
        spawnPosition = pos;
    }

    private void Respawn()
    {
        CharacterController cc = GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        transform.position = spawnPosition;
        if (cc != null) cc.enabled = true;

        if (movement != null)
        {
            movement.ResetVelocity();
        }

        Health = MaxHealth;
        Stamina = MaxStamina;
        OnStatsChanged?.Invoke();
        GameHUD.ShowToast("Відродження у таборі!");
    }
}
