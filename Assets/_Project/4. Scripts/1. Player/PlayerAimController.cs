using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Animations.Rigging;
using UnityEngine.InputSystem;
using UnityEngine.Pool;


public class PlayerAimController : MonoBehaviour
{
    private PlayerEquipmentManager equipmentManager;


    // Cached components
    private Animator animator;
    private Camera mainCamera;
    //private RaycastWeapon weapon;

    // Animation
    private int aimingLayerIndexUpper;
    private int aimingLayerIndexLower;
    private float currentAimWeight = 0f;

    public bool isAiming = false;

    [Tooltip("Degrees per second.")]
    [SerializeField] private float turnSpeedAiming = 1080f;
    
    [Header("Aim Settings")]
    [SerializeField] private Rig aimingRig;
    [Tooltip("Seconds to bring the gun up or down.")]
    [SerializeField] private float raiseTime = 0.15f;    
    [SerializeField] private LayerMask groundMask;


    public Rig HandIk;
    public Rig weaponHandIk;

    public Vector3 AimGroundPoint { get; private set; }
    public bool HasValidAimPoint { get; private set; }


    private void Start()
    {
        animator = GetComponent<Animator>();
        equipmentManager = GetComponent<PlayerEquipmentManager>();
        
        //weapon = GetComponentInChildren<RaycastWeapon>();
        mainCamera = Camera.main; // Cache Camera.main

        // Cache layer indices once
        aimingLayerIndexLower = animator.GetLayerIndex("Aim Movement - Lower Body");
        aimingLayerIndexUpper = animator.GetLayerIndex("Aiming - Upper Body");
    }


    void Update()
    {
        HandleAnimations();
    }

    public void Aim(bool aimingPressed, InputAction mousePosition)
    {
        if (aimingPressed)
        {
            float y = equipmentManager.ActiveGun.GetComponentInChildren<ParticleSystem>().transform.position.y;
            if (UpdateAimGroundPoint(mousePosition,y))
            {
                RotateTowards(AimGroundPoint);
                isAiming = true;
                aimingRig.weight = Mathf.MoveTowards(aimingRig.weight, 1, Time.deltaTime / raiseTime);
            }
        }
        else
        {
            isAiming = false;
            aimingRig.weight = Mathf.MoveTowards(aimingRig.weight, 0, Time.deltaTime / raiseTime);
        }
    }

    /// <summary>Clears aim state so a new soldier doesn't inherit the old one's.</summary>
    public void ResetAim()
    {
        isAiming = false;
        currentAimWeight = 0f;
        aimingRig.weight = 0f;

        animator.SetLayerWeight(aimingLayerIndexLower, 0f);
        animator.SetLayerWeight(aimingLayerIndexUpper, 0f);
    }

    // NEW — rotate toward the cursor WITHOUT the gun-aim rig/pose. For the throw.
    public void RotateTowardsCursor(InputAction mousePosition)
    {
        if (UpdateAimGroundPoint(mousePosition,0f))
            RotateTowards(AimGroundPoint);
    }

    // Shared rotation logic
    private void RotateTowards(Vector3 targetPoint)
    {
        Vector3 direction = targetPoint - transform.position;
        direction.y = 0;
        if (direction.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation,
                Quaternion.LookRotation(direction), turnSpeedAiming * Time.deltaTime);
        isAiming = true;

    }

    private bool UpdateAimGroundPoint(InputAction mousePosition, float aimHeight)
    {
        var (success, position) = Helpers.MousePositionToIsometric(
            mainCamera, mousePosition, groundMask, aimHeight);
 
        HasValidAimPoint = success;
        if (success)
            AimGroundPoint = position;
 
        return success;
    }

    void HandleAnimations()
    {
        // Update aim weights
        float targetWeight = isAiming ? 1f : 0f;
        currentAimWeight = Mathf.MoveTowards(currentAimWeight, targetWeight, Time.deltaTime / raiseTime);

        animator.SetLayerWeight(aimingLayerIndexLower, currentAimWeight);
        animator.SetLayerWeight(aimingLayerIndexUpper, currentAimWeight);
    }

}
