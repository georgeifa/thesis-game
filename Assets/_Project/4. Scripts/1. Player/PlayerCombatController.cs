using MyBox;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;


public enum CombatState
{
    None,
    Idle,
    Shooting,
    Reloading,
    SwitchingWeapon,
    Throwing,
    UsingStim,
    UsingMap,
    Extracting
}

public class PlayerCombatController : MonoBehaviour
{
    public CombatState currentState;

    private Animator animator;

    [Header("Stim")]
    [SerializeField] private float stimDuration = 1.5f;

    private PlayerRecovery recovery;
    private bool stimPressed;
    private bool stimUsed;
    private float stimTimer;

    private Gun activeGun;
    private PlayerAimController aimController;
    private PlayerEquipmentManager equipmentManager;
    private PlayerInputManager inputManager;
    private PlayerAnimationsManager animationsManager;

    private bool wantsMap;
    public bool WantsMap => wantsMap;
    public void SetMap(bool open) => wantsMap = open;

    public bool IsRooted => currentState == CombatState.UsingMap
                         || currentState == CombatState.Extracting;

    private bool wantsToShoot;
    private bool reloadPressed;
    private bool switchPressed;
    private EquipmentSlot nextSlot;
    // Switch sequence — slots involved in the in-progress switch.
    // Exposed so the switch animation events know which gun to move.
    public EquipmentSlot SwitchOutgoingSlot { get; private set; }
    private EquipmentSlot switchIncomingSlot;

    // for semi-auto behavior
    private bool wasHoldingFireLastFrame;

    private bool throwHeld;              // is G currently held (set each frame by input)
    private bool wasThrowHeldLastFrame;  // for edge detection

#region Initializations
    private void Awake()
    {
        InitializeComponents();
        equipmentManager.OnGunChanged += HandleGunChanged;
    }

    private void InitializeComponents()
    {
        if (equipmentManager == null)
            equipmentManager = GetComponent<PlayerEquipmentManager>();
        if (equipmentManager == null) { Debug.LogError("PlayerEquipment is missing!"); return; }

        if (inputManager == null)
            inputManager = GetComponent<PlayerInputManager>();
        if (inputManager == null) { Debug.LogError("PlayerInputManager is missing!"); return; }

        if (aimController == null)
            aimController = GetComponent<PlayerAimController>();
        if (aimController == null) { Debug.LogError("PlayerAimController is missing!"); return; }

        if (animator == null)
            animator = GetComponent<Animator>();
        if (animator == null) { Debug.LogError("Animator is missing!"); return; }

        if (animationsManager == null)
            animationsManager = GetComponent<PlayerAnimationsManager>();
        if (animationsManager == null) { Debug.LogError("PlayerAnimationsManager is missing!"); return; }

        if (recovery == null)
            recovery = GetComponent<PlayerRecovery>();
        if (recovery == null) { Debug.LogError("PlayerRecovery is missing!"); return; }
    }

    void Start()
    {
        if (equipmentManager.ActiveGun != null)
            HandleGunChanged(equipmentManager.ActiveGun.GetComponent<Gun>());
    }
#endregion

#region Input Calls

    public void SetFire(bool pressed) => wantsToShoot = pressed;
    public void SetReload()           => reloadPressed = true;
    public void SetThrowHeld(bool held) => throwHeld = held;

#endregion

    private void Update()
    {
        HandleState();
        UpdateGun();

        reloadPressed = false;
        switchPressed = false;
        stimPressed = false;

        wasHoldingFireLastFrame = wantsToShoot;
        wasThrowHeldLastFrame = throwHeld;
    }

    private void UpdateGun()
    {
        if (activeGun == null) return;

        bool allowShooting = currentState == CombatState.Shooting;
        activeGun.Tick(allowShooting);
    }

    private void HandleState()
    {
        switch (currentState)
        {
            case CombatState.None:            SetState(CombatState.Idle);                               break;
            case CombatState.Idle:            HandleIdle();                                             break;
            case CombatState.Shooting:        HandleShooting();                                         break;
            case CombatState.Reloading:       HandleReloading();                                        break;
            case CombatState.SwitchingWeapon: /* locked */                                              break;
            case CombatState.Throwing:        HandleThrowing();                                         break;
            case CombatState.UsingStim:       HandleStim();                                             break;
            case CombatState.UsingMap:        if (!wantsMap) SetState(CombatState.Idle);                break;
        }
    }

    private void HandleIdle()
    {
        if (WantsStim()) { SetState(CombatState.UsingStim); return; }
        if (wantsMap) { SetState(CombatState.UsingMap); return; }
        if (switchPressed)      { BeginSwitch(); return; }
        if (ThrowPressedThisFrame() && equipmentManager.HasGrenades()) { BeginThrow(); return; }
        if (reloadPressed)      { SetState(CombatState.Reloading); return; }
        if (CanStartShooting()) { SetState(CombatState.Shooting);       }
    }

    private void HandleShooting()
    {
        if (WantsStim()) { SetState(CombatState.UsingStim); return; }
        if (wantsMap) { SetState(CombatState.UsingMap); return; }
        if (!wantsToShoot || !aimController.isAiming) { SetState(CombatState.Idle);      return; }
        if (ThrowPressedThisFrame() && equipmentManager.HasGrenades()) { BeginThrow(); return; }
        if (reloadPressed)                            { SetState(CombatState.Reloading); return; }
        if (switchPressed)                            { BeginSwitch();                   return; }
    }

    private void HandleReloading()
    {
        // NOTE: the Reloading -> Idle exit is owned by the animation event
        // OnReloadAnimationEnd() (Frame O). We do NOT exit here based on the
        // gun's IsReloading flag, because ammo is refilled mid-animation at
        // Frame E and that would cut the animation short.

                // in an emergency the stim wins over the reload
        if (WantsStim())
        {
            activeGun.CancelReload();
            animationsManager.AbortAction();
            SetState(CombatState.UsingStim);
            return;
        }

        // Interrupt: shooting cancels the reload (Helldivers behaviour)
        if (wantsToShoot && aimController.isAiming)
        {
            CancelReload();
            SetState(CombatState.Shooting);
            return;
        }

        // Interrupt: weapon switch cancels the reload
        if (switchPressed)
        {
            CancelReload();
            BeginSwitch();
            return;
        }

    }

    private void SetState(CombatState newState)
    {
        if (currentState == newState) return;

        ExitState(currentState);
        currentState = newState;
        EnterState(newState);
    }

    private void EnterState(CombatState state)
    {
        switch (state)
        {
            case CombatState.Shooting:
                break;

            case CombatState.Reloading:
                StartReload();
                break;

            case CombatState.SwitchingWeapon:
                activeGun?.ForceStop();
                break;

            case CombatState.Throwing:
                activeGun?.ForceStop();
                break;
            
            case CombatState.UsingStim:
                activeGun?.ForceStop();
                stimTimer = 0f;
                stimUsed = false;
                animationsManager.TriggerStim();
                break;
            
            case CombatState.UsingMap:
                activeGun?.ForceStop();
                animationsManager.SetMapOpen(true);
                break;

            case CombatState.Extracting:
                activeGun?.ForceStop();
                break;
        }
    }

    private void ExitState(CombatState state)
    {
        switch (state)
        {
            case CombatState.Shooting:
                activeGun?.ForceStop();
                break;

            case CombatState.UsingStim:
                animationsManager.EndStim();
                break;

            case CombatState.UsingMap:
                animationsManager.SetMapOpen(false);
                break;
        }
    }

    private void OnDestroy()
    {
        if (equipmentManager != null)
            equipmentManager.OnGunChanged -= HandleGunChanged;

        UnsubscribeGunEvents();
    }

    /// <summary>
    /// Cuts short whatever the player was doing. Called by PlayerHealthManager
    /// when a hit lands at or above its stagger threshold — the player-side
    /// mirror of AI_Combat.InterruptAction().
    /// </summary>
    public void InterruptAction()
    {
        switch (currentState)
        {
            case CombatState.Reloading:
                activeGun?.CancelReload();       // the gun aborts its own reload state
                animationsManager.AbortAction();
                break;

            case CombatState.SwitchingWeapon:

            case CombatState.Throwing:
                animationsManager.AbortAction();
                break;

            case CombatState.UsingStim:
                animationsManager.AbortAction();   // the stim itself is kept
                break;

            case CombatState.UsingMap:
                wantsMap = false;   // has to be pressed again after a hit
                break;

            default:
                return;   // Idle and Shooting have nothing to cut short
        }

        // A held fire button shouldn't auto-resume the instant we land in Idle —
        // being staggered should cost you the click.
        wasHoldingFireLastFrame = true;

        SetState(CombatState.Idle);
    }
    
    /// <summary>
    /// Forces the state machine back to Idle, clearing any action that was in
    /// progress when the previous soldier died. Bypasses SetState because the
    /// exit logic of the interrupted state should not run.
    /// </summary>
    public void ResetToIdle()
    {
        currentState = CombatState.Idle;
 
        wantsToShoot  = false;
        reloadPressed = false;
        switchPressed = false;
        throwHeld     = false;
        wasThrowHeldLastFrame   = false;
        wasHoldingFireLastFrame = true;   // require a fresh click after deploying
        stimPressed = false;
        wantsMap = false;
        animationsManager.AbortAction();
    }

#region Weapon Switching

    public void ToggleWeapon()
    {
        if (currentState == CombatState.SwitchingWeapon) return;
        RequestSwitch(equipmentManager.GetNextWeaponSlot());
    }

    /// <summary>Requests a switch to a specific slot (the slot-generic seam for throwables later).</summary>
    public void RequestSwitch(EquipmentSlot slot)
    {
        if (!equipmentManager.CanSwitchTo(slot)) return;
        switchPressed = true;
        nextSlot = slot;
    }

    /// <summary>
    /// Starts the switch: locks state, records outgoing/incoming slots, fires the
    /// stow animation. The rest is advanced by animation events
    /// (OnStowComplete -> OnDrawComplete).
    /// </summary>
    private void BeginSwitch()
    {
        SwitchOutgoingSlot = equipmentManager.CurrentSlot;
        switchIncomingSlot = nextSlot;

        SetState(CombatState.SwitchingWeapon);
        activeGun?.ForceStop();
        wasHoldingFireLastFrame = true;

        animationsManager.TriggerStow(SwitchOutgoingSlot);
    }

    /// <summary>
    /// Animation event (stow clip end). Outgoing weapon is now on its body
    /// socket — swap the active slot and start the draw for the incoming weapon.
    /// </summary>
    public void OnStowComplete()
    {
        equipmentManager.SwitchTo(switchIncomingSlot);
        animationsManager.TriggerDraw(switchIncomingSlot);
    }

    /// <summary>Animation event (draw clip end). Switch complete — return to Idle.</summary>
    public void OnDrawComplete()
    {
        if (currentState == CombatState.SwitchingWeapon)
            SetState(CombatState.Idle);
    }

    private void HandleGunChanged(Gun newGun)
    {
        UnsubscribeGunEvents();

        activeGun = newGun;
        if (activeGun == null) return;

        activeGun.OnReloadStarted  += HandleReloadStarted;
        activeGun.OnReloadFinished += HandleReloadFinished;
        activeGun.OnAmmoChanged    += HandleAmmoChanged;
    }

    private void UnsubscribeGunEvents()
    {
        if (activeGun == null) return;
        activeGun.OnReloadStarted  -= HandleReloadStarted;
        activeGun.OnReloadFinished -= HandleReloadFinished;
        activeGun.OnAmmoChanged    -= HandleAmmoChanged;
    }

#endregion

    private void HandleAmmoChanged(int clip, int total)
    {
        //Debug.Log($"Ammo: {clip}/{total}");
        // later: update UI
    }

#region Shooting

    public void Fire()
    {
        InputAction mousePosition = inputManager.GetMousePosition();
        if (activeGun == null)
        {
            Debug.LogWarning("No active gun yet");
            return;
        }

        if (wantsToShoot && equipmentManager.ActiveGun != null)
            aimController.Aim(wantsToShoot, mousePosition);

        equipmentManager.ActiveGun.GetComponent<Gun>().Tick(wantsToShoot);
    }

    private bool CanStartShooting()
    {
        if (!wantsToShoot)           return false;
        if (wasHoldingFireLastFrame) return false; // require a fresh click after swap
        return true;
    }

#endregion

#region Reload

    /// <summary>
    /// Called by EnterState when entering Reloading.
    /// Starts the gun's reload process and triggers the animation.
    /// If the gun can't reload, drops straight back to Idle.
    ///
    /// IMPORTANT: Gun.StartReloading() must NOT auto-finish on a timer.
    /// The reload is now driven entirely by animation events:
    ///   - ammo refills at Frame E  (OnNewMagGrabbed -> FinishReload)
    ///   - state exits at Frame O   (OnReloadAnimationEnd)
    /// </summary>
    private void StartReload()
    {
        if (activeGun == null || !activeGun.CanReload())
        {
            SetState(CombatState.Idle);
            return;
        }

        activeGun.StartReloading();
        animationsManager.TriggerReload();
    }

    /// <summary>
    /// Animation event (Frame E) via PlayerAnimationsManager.
    /// The new mag has been seated — refill ammo now so it counts
    /// even if the rest of the animation is interrupted.
    /// </summary>
    public void OnNewMagGrabbed()
    {
        activeGun?.FinishReload();
    }

    /// <summary>
    /// Animation event (Frame O) via PlayerAnimationsManager.
    /// The reload animation is fully complete — return to Idle.
    /// </summary>
    public void OnReloadAnimationEnd()
    {
        if (currentState == CombatState.Reloading)
            SetState(CombatState.Idle);
    }

    /// <summary>
    /// Cancels an in-progress reload (interrupted by shoot or switch).
    /// Tells the gun to abort and resets all reload rig weights so the
    /// gun snaps back to the hands instead of staying glued mid-animation.
    /// </summary>
    private void CancelReload()
    {
        activeGun?.CancelReload();
        animationsManager.AbortReload();
    }

    // Gun event callbacks — logging only.
    // State transitions are owned by the animation events above.
    private void HandleReloadStarted()  => Debug.Log("Reload started");
    private void HandleReloadFinished() => Debug.Log("Reload finished");

#endregion

 #region Throwing
 
    // G newly pressed this frame (was up last frame, down now).
    private bool ThrowPressedThisFrame() => throwHeld && !wasThrowHeldLastFrame;
 
    // G newly released this frame (was down last frame, up now).
    private bool ThrowReleasedThisFrame() => !throwHeld && wasThrowHeldLastFrame;
 
    /// <summary>
    /// Enters the throw: locks state and starts the RAISE animation, which the
    /// Animator holds at the over-shoulder pose until the release.
    /// </summary>
    private void BeginThrow()
    {
        SetState(CombatState.Throwing);
        activeGun?.ForceStop();
        wasHoldingFireLastFrame = true;   // require a fresh fire-click after throwing
 
        animationsManager.TriggerThrowRaise();
    }
 
    /// <summary>
    /// While holding, the player aims (handled by the aim system) and can move.
    /// Releasing G — or a fresh fire-click — commits the throw.
    /// </summary>
    private void HandleThrowing()
    {
        bool releasedG   = ThrowReleasedThisFrame();
        bool clickThrow  = wantsToShoot && !wasHoldingFireLastFrame; // fresh click
 
        if (releasedG || clickThrow)
            animationsManager.TriggerThrow();
    }
 
    /// <summary>
    /// Animation event (throw RELEASE frame) via PlayerAnimationsManager.
    /// Reads the current cursor ground point and throws the grenade toward it.
    /// </summary>
    public void OnThrowRelease()
    {
        if (!aimController.HasValidAimPoint) return;

        Vector3 target = aimController.AimGroundPoint;

        // Clamp the target to within max throw distance of the player.
        Vector3 toTarget = target - transform.position;
        toTarget.y = 0;
        float maxDist = equipmentManager.GetMaxThrowDistance();
        if (toTarget.magnitude > maxDist)
            target = transform.position + toTarget.normalized * maxDist;

        equipmentManager.ThrowGrenade(target);
    }
 
    /// <summary>Animation event (throw clip end). Throw complete — return to Idle.</summary>
    public void OnThrowAnimationEnd()
    {
        if (currentState == CombatState.Throwing)
            SetState(CombatState.Idle);
    }
 
    #endregion

    #region Healing Stim

    public void SetStim() => stimPressed = true;
    private bool WantsStim() => stimPressed && recovery.CanUseStim();

    private void HandleStim()
    {
        stimTimer += Time.deltaTime;
        if (stimTimer < stimDuration) return;

        if (!stimUsed)
        {
            Debug.LogWarning("Stim clip never sent OnStimUsed, healing at the end instead.");
            OnStimUsed();
        }

        SetState(CombatState.Idle);
    }

    // Animation event, the moment the capsule is crushed
    public void OnStimUsed()
    {
        if (currentState != CombatState.UsingStim || stimUsed) return;

        stimUsed = true;
        recovery.UseStim();
    }

#endregion

#region Extraction

    public void StartExtraction()
    {
        InterruptAction();   // drop a half-done reload, throw, stim or map
        SetState(CombatState.Extracting);
    }

#endregion

} 