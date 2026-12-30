using System.Collections.Generic;
using UnityEngine;

public enum EquipmentSlot
{
    None = -1,
    Primary,
    Secondary,
    Grenade,
    Stratagem // future
}

[DisallowMultipleComponent]
public class PlayerEquipmentManager : MonoBehaviour
{
    // ─────────────────────────────────────────────
    //  Inspector References
    // ─────────────────────────────────────────────

    [Header("Loadout")]
    public GunScriptableObject Primary;
    public GunScriptableObject Secondary;

    [Header("Spawn")]
    [SerializeField] private Transform weaponParent;

    [Header("Body Sockets (slot-derived stow homes)")]
    [SerializeField] private Transform backSocket;     // Primary stows here
    [SerializeField] private Transform waistSocket;    // Secondary stows here

    [Header("IK Targets (persistent proxies on Player)")]
    [SerializeField] private Transform Grip;       // follows ref_grip on active gun
    [SerializeField] private Transform Trigger;    // follows ref_trigger on active gun

    [Tooltip("How this model's hand bones are turned compared to the gun's grip points. Belongs to the player model, not the gun.")]
    [SerializeField] private Vector3 leftHandRotation  = new Vector3(4.617f, -94.864f, -91.451f);
    [SerializeField] private Vector3 rightHandRotation = new Vector3(-4.586f, -85.162f, 88.573f);

    [Header("Scripted Action Attach Point")]
    [SerializeField] private Transform handWeaponSocket; // empty child of the right hand bone

    // ─────────────────────────────────────────────
    //  Private State
    // ─────────────────────────────────────────────

    private Dictionary<EquipmentSlot, Gun> equippedGuns = new();
    private EquipmentSlot currentSlot = EquipmentSlot.None;

    public GameObject ActiveGun { get; private set; }
    public EquipmentSlot CurrentSlot => currentSlot;

    public System.Action<Gun> OnGunChanged;

    // Cached references from the active gun
    private Transform gripRef;
    private Transform triggerRef;

    
// 1. ADD serialized fields (new [Header("Grenades")]):
 
    [Header("Grenades")]
    public ThrowableScriptableObject EquippedGrenade;   // the throwable definition (like Primary/Secondary for guns)
    [SerializeField] private Transform throwPoint;    // empty on the hand — where grenades spawn
    [SerializeField] private int startingGrenades = 3;
    [Header("Throw Settings")]
    [SerializeField] private float MinFlightTime = 0.45f;   // close throws — snappy
    [SerializeField] private float MaxFlightTime = 1.1f;    // far throws — arcs nicely
    [SerializeField] private float MaxThrowDistance = 12f;

    [Header("Stims")]
    [SerializeField] private int startingStims = 2;

    public int StimCount { get; private set; }
    public int MaxStims => startingStims;
 
 
// 2. ADD private state:
 
    private ObjectPool grenadePool;
    private int grenadeCount;
 
    public int GrenadeCount => grenadeCount;
    public Transform ThrowPoint => throwPoint;
    private ObjectPool explosionVfxPool;
 

    // ─────────────────────────────────────────────
    //  Unity Lifecycle
    // ─────────────────────────────────────────────

    private void Start()
    {
        EquipInitialLoadout();
        MakeActiveAndHold(EquipmentSlot.Primary);

        grenadePool  = ObjectPool.CreateInstance(EquippedGrenade.GrenadePrefab, 10);
        explosionVfxPool = ObjectPool.CreateInstance(EquippedGrenade.ExplosionVFX.explosionPrefab,10);
        grenadeCount = startingGrenades;
        StimCount = startingStims;
    }

    private void Update()
    {
        // Keep IK proxy transforms snapped to the active gun's reference points
        if (gripRef != null)
            Grip.SetPositionAndRotation(gripRef.position, gripRef.rotation * Quaternion.Euler(leftHandRotation));
        if (triggerRef != null)
            Trigger.SetPositionAndRotation(triggerRef.position, triggerRef.rotation * Quaternion.Euler(rightHandRotation));
    }

    // ─────────────────────────────────────────────
    //  Loadout
    // ─────────────────────────────────────────────

    private void EquipInitialLoadout()
    {
        EquipGun(Primary,   EquipmentSlot.Primary);
        EquipGun(Secondary, EquipmentSlot.Secondary);

        // Both guns visible. Park each on its body socket; SwitchTo() then
        // pulls the starting weapon into the hand.
        ParkOnBodySocket(EquipmentSlot.Primary);
        ParkOnBodySocket(EquipmentSlot.Secondary);
    }

    private void EquipGun(GunScriptableObject data, EquipmentSlot slot)
    {
        GameObject obj = Instantiate(data.GunPrefab, weaponParent);

        Gun gun = obj.GetComponent<Gun>();
        gun.Initialize(data);


        equippedGuns[slot] = gun;
    }

    /// <summary>
    /// Restores the starting loadout: every weapon refilled, grenades restocked,
    /// guns parked on their body sockets with the primary in hand.
    /// </summary>
    public void ResetLoadout()
    {
 
        foreach (var kvp in equippedGuns)
        {
            kvp.Value.InitializeAmmo();
            ParkOnBodySocket(kvp.Key);
        }
 
        grenadeCount = startingGrenades;
        StimCount = startingStims;
 
        // Force the swap to run even though currentSlot may already be Primary.
        currentSlot = EquipmentSlot.None;
        MakeActiveAndHold(EquipmentSlot.Primary);
    }

    // ─────────────────────────────────────────────
    //  Switching
    // ─────────────────────────────────────────────

/// <summary>
    /// Logical swap only: makes <paramref name="slot"/> the active weapon
    /// (caches refs, fires OnGunChanged) WITHOUT moving the gun's transform.
    /// During a switch the gun stays on its body socket until the draw blink
    /// reparents it to the hand. Startup uses MakeActiveAndHold() instead.
    /// </summary>
    public void SwitchTo(EquipmentSlot slot)
    {
        if (currentSlot == slot) return;

        currentSlot = slot;

        if (equippedGuns.TryGetValue(slot, out Gun newGun))
        {
            ActiveGun = newGun.gameObject;
            CacheGunReferences(newGun);

            OnGunChanged?.Invoke(newGun);
        }
    }

    /// <summary>
    /// Logical swap PLUS physically place the gun in the hand (holder).
    /// Used at startup, where there is no draw animation to place it.
    /// </summary>
    private void MakeActiveAndHold(EquipmentSlot slot)
    {
        SwitchTo(slot);
        if (ActiveGun != null)
            AttachGunToHolder(ActiveGun.GetComponent<Gun>());
    }

    public EquipmentSlot GetNextWeaponSlot()
    {
        return currentSlot == EquipmentSlot.Primary
            ? EquipmentSlot.Secondary
            : EquipmentSlot.Primary;
    }

    public bool CanSwitchTo(EquipmentSlot slot)
    {
        return slot != currentSlot && equippedGuns.ContainsKey(slot);
    }

    // ─────────────────────────────────────────────
    //  Scripted Action Attach / Return
    // ─────────────────────────────────────────────

    /// <summary>
    /// Reparents the active gun from WeaponHolder into the right hand socket.
    /// While attached here the rigs no longer touch the gun — the animation
    /// drives the hand, and the gun rides along because it is parented to it.
    /// Used by reload now, and reusable for weapon switch / grenade later.
    ///
    /// Each weapon's mesh pivot differs, so the gun carries its own in-hand
    /// pose offset (HoldPositionOffset / HoldRotationOffset on its GunData).
    /// </summary>
    /// 
    /// <summary>The body socket a slot stows to (slot-derived).</summary>
    private Transform GetBodySocket(EquipmentSlot slot)
    {
        return slot == EquipmentSlot.Primary ? backSocket : waistSocket;
    }

    /// <summary>
    /// Parks a slot's gun on its body socket at local zero. Used at startup and
    /// as the destination of a stow. (Per-gun body fit offset comes later — for
    /// now it sits at local zero.)
    /// </summary>
    private void ParkOnBodySocket(EquipmentSlot slot)
    {
        if (!equippedGuns.TryGetValue(slot, out Gun gun)) return;

        Transform socket = GetBodySocket(slot);
        if (socket == null) return;

        gun.transform.SetParent(socket);
        gun.transform.localPosition = gun.gunData.BodyPositionOffset;
        gun.transform.localRotation = Quaternion.Euler(gun.gunData.BodyRotationOffset);
    }

    /// <summary>Parks a gun under WeaponHolder at local zero (rig-controlled in-hand pose).</summary>
    private void AttachGunToHolder(Gun gun)
    {
        gun.transform.SetParent(weaponParent);
        gun.transform.localPosition = gun.gunData.SpawnPoint;
        gun.transform.localRotation = Quaternion.identity;
        gun.ResetRecoil(); 
    }

    /// <summary>Switch-sequence call (stow blink): parks the slot's gun on its body socket.</summary>
    public void StowToBodySocket(EquipmentSlot slot) => ParkOnBodySocket(slot);

    public void AttachWeaponToHand()
    {
        if (ActiveGun == null || handWeaponSocket == null) return;

        Gun gun = ActiveGun.GetComponent<Gun>();
        gun.ResetRecoil();                       // cancel any mid-spring recoil

        ActiveGun.transform.SetParent(handWeaponSocket);
        ActiveGun.transform.localPosition = gun.gunData.HoldPositionOffset;
        ActiveGun.transform.localRotation = Quaternion.Euler(gun.gunData.HoldRotationOffset);
    }

    /// <summary>
    /// Reparents the active gun back under WeaponHolder so the aim/idle rigs
    /// control it again. Because guns spawn at local zero inside WeaponHolder,
    /// resetting to zero returns it exactly to its rig-controlled position.
    /// </summary>
    public void ReturnWeaponToHolder()
    {
        if (ActiveGun == null) return;
        AttachGunToHolder(ActiveGun.GetComponent<Gun>());
    }

    // ─────────────────────────────────────────────
    //  Gun Reference Caching
    // ─────────────────────────────────────────────

    private void CacheGunReferences(Gun gun)
    {
        gripRef    = gun.References.Grip;
        triggerRef = gun.References.Trigger;
    }


    // 4. ADD the grenade region:
 
    #region Grenades
 
    /// <summary>True if the player has at least one grenade to throw.</summary>
    public bool HasGrenades() => grenadeCount > 0;
    
 
    /// <summary>
    /// Pulls a grenade from the pool, configures it from the equipped
    /// GrenadeScriptableObject, computes an arc velocity toward the target,
    /// launches it, and decrements the count. Called at the throw release event.
    /// </summary>
    public void ThrowGrenade(Vector3 targetGroundPoint)
    {
        if (grenadeCount <= 0 || EquippedGrenade == null || throwPoint == null) return;
        if (grenadePool == null) return;

        // POSITION BEFORE ACTIVATION. GetObject() with no arguments places the
        // grenade at the world origin and activates it there, and only then did we
        // move it — one frame as a live rigidbody in the wrong place, which the
        // physics engine has already seen and resolved.
        //
        // Same rule as EnemySpawner: place first, configure second.
        PoolableObject obj = grenadePool.GetObject(throwPoint.position, Quaternion.identity);
        if (obj == null)
        {
            Debug.LogWarning("Grenade pool exhausted — increase its size.");
            return;
        }

        Grenade grenade = obj.GetComponent<Grenade>();
        if (grenade == null)
        {
            Debug.LogWarning("Grenade prefab has no Grenade component.");
            obj.gameObject.SetActive(false);
            return;
        }

        ConfigureGrenade(grenade);

        Vector3 velocity = Helpers.CalculateArcVelocity(
            throwPoint.position, targetGroundPoint, MinFlightTime, MaxFlightTime, MaxThrowDistance);

        grenade.Launch(velocity);

        grenadeCount--;
    }

    public float GetMaxThrowDistance()
    {
        return MaxThrowDistance;
    }
 
    // Configures a pooled grenade from the equipped grenade's data.
    private void ConfigureGrenade(Grenade grenade)
    {
        grenade.BlastRadius  = EquippedGrenade.BlastRadius;
        grenade.Damage       = EquippedGrenade.Damage;
        grenade.ExplodeAfter = EquippedGrenade.ExplodeAfter;
        grenade.TargetLayer  = EquippedGrenade.TargetLayer;

        // Hand over the POOL, not an instance — the grenade acquires at detonation.
        grenade.BlastVFXPool    = explosionVfxPool;
        grenade.ExplosionConfig = EquippedGrenade.ExplosionVFX;
    }
 
    #endregion

    #region Healing Stims

    public bool HasStims() => StimCount > 0;

    public void ConsumeStim()
    {
        if (StimCount > 0) StimCount--;
    }

    #endregion
 
 
}