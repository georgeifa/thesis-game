using UnityEngine;

// Decides when the player gets health back: a slow regen up to half, and
// stims for the rest. The stims themselves are carried in the equipment manager.
//
// Also owns the one definition of "in combat". The health bar asks this
// script too, so the regen and the UI can never disagree about it.
public class PlayerRecovery : MonoBehaviour
{
    [Header("Links")]
    [SerializeField] EnemySpawnService spawner;

    [Header("In combat")]
    [Tooltip("Seconds without taking damage before the player can count as out of combat.")]
    [SerializeField] float calmDelay = 5f;
    [Tooltip("An enemy chasing or attacking within this distance keeps the player in combat. Wide on purpose, or running in circles would heal.")]
    [SerializeField] float enemyRange = 25f;

    [Header("Regen")]
    [Tooltip("Regen stops here. Above it only a stim helps.")]
    [Range(0f, 1f)]
    [SerializeField] float regenCap = 0.5f;
    [SerializeField] float regenPerSecond = 5f;

    [Header("Stims")]
    [SerializeField] int stimHeal = 50;

    PlayerHealthManager health;
    PlayerEquipmentManager equipment;
    float lastHitTime = -999f;
    float regenBank;   // health is an int, so fractions wait here

    public bool InCombat { get; private set; }
    public float RegenCap => regenCap;

    void Awake()
    {
        health = GetComponent<PlayerHealthManager>();
        equipment = GetComponent<PlayerEquipmentManager>();
    }

    void Start()
    {
        if (spawner == null)
            Debug.LogError($"{name}: no EnemySpawnService - the player will regen while being chased.");

        health.OnTakeDamage += OnHit;
    }

    void OnDestroy()
    {
        if (health != null) health.OnTakeDamage -= OnHit;
    }

    void OnHit(int damage) => lastHitTime = Time.time;

    void Update()
    {
        InCombat = Time.time < lastHitTime + calmDelay
                || (spawner != null && spawner.AnyFightingWithin(transform.position, enemyRange));

        Regen();
    }

    void Regen()
    {
        int cap = Mathf.FloorToInt(health.MaxHealth * regenCap);

        if (InCombat || health.IsDead || health.CurrentHealth >= cap)
        {
            regenBank = 0f;
            return;
        }

        regenBank += regenPerSecond * Time.deltaTime;

        int whole = Mathf.FloorToInt(regenBank);
        if (whole <= 0) return;

        regenBank -= whole;
        health.Heal(Mathf.Min(whole, cap - health.CurrentHealth));
    }

    public bool CanUseStim()
    {
        return equipment.HasStims() && !health.IsDead && health.CurrentHealth < health.MaxHealth;
    }

    // Called at the moment it takes effect, not when the key is pressed, so
    // being interrupted before that costs nothing.
    public void UseStim()
    {
        if (!CanUseStim()) return;

        equipment.ConsumeStim();
        health.Heal(stimHeal);
        DirectorLog.Event("stim");
    }

    // A new soldier doesn't inherit the last one's fight.
    public void ResetRecovery()
    {
        lastHitTime = -999f;
        regenBank = 0f;
    }
}