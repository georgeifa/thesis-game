using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Bottom left of the HUD: everything the player is carrying.
// Only reads the game, never changes it.
public class WeaponPanel : MonoBehaviour
{
    [SerializeField] PlayerEquipmentManager equipment;

    [Header("Guns")]
    [SerializeField] Image activeIcon;
    [SerializeField] Image otherIcon;

    [Header("Ammo")]
    [Tooltip("Image Type has to be Filled, Vertical, from the Bottom.")]
    [SerializeField] Image magFill;
    [SerializeField] TMP_Text magsText;

    [Header("Carried")]
    [Tooltip("One shape per grenade the player can carry, left to right.")]
    [SerializeField] Image[] grenades;
    [SerializeField] Image[] stims;
    [SerializeField] TMP_Text revivesText;

    [Header("Colours")]
    [SerializeField] Color fullColor = Color.white;
    [SerializeField] Color emptyColor = new Color(1f, 1f, 1f, 0.2f);

    Gun gun;
    int shownMags = -1;
    int shownRevives = -1;

    void Awake()
    {
        equipment.OnGunChanged += SetGun;
    }

    void Start()
    {
        // the first gun may already be out before we subscribed
        if (gun == null && equipment.ActiveGun != null)
            SetGun(equipment.ActiveGun.GetComponent<Gun>());
    }

    void OnDestroy()
    {
        if (equipment != null) equipment.OnGunChanged -= SetGun;
    }

    void SetGun(Gun newGun) => gun = newGun;

    void Update()
    {
        UpdateGuns();
        UpdateRevives();
        UpdateShapes(grenades, equipment.GrenadeCount);
        UpdateShapes(stims, equipment.StimCount);
    }

    void UpdateGuns()
    {
        if (gun == null) return;

        bool secondaryOut = equipment.CurrentSlot == EquipmentSlot.Secondary;
        SetIcon(activeIcon, gun.gunData);
        SetIcon(otherIcon, secondaryOut ? equipment.Primary : equipment.Secondary);

        int clipSize = gun.gunData.AmmoConfig.ClipSize;
        magFill.fillAmount = (float)gun.CurrentClipAmmo / clipSize;

        // a reload throws the old mag away, so mags are what's really left
        int mags = Mathf.CeilToInt((float)gun.CurrentAmmo / clipSize);
        if (mags != shownMags)
        {
            shownMags = mags;
            magsText.text = $"x{mags}";
        }
    }

    void UpdateRevives()
    {
        if (GameManager.Instance == null) return;

        // lives count the soldier who's already down there
        int revives = Mathf.Max(0, GameManager.Instance.LivesRemaining - 1);
        if (revives != shownRevives)
        {
            shownRevives = revives;
            revivesText.text = $"x{revives}";
        }
    }

    void UpdateShapes(Image[] shapes, int count)
    {
        for (int i = 0; i < shapes.Length; i++)
            shapes[i].color = i < count ? fullColor : emptyColor;
    }

    void SetIcon(Image image, GunScriptableObject data)
    {
        bool hasIcon = data != null && data.Icon != null;
        image.enabled = hasIcon;
        if (hasIcon) image.sprite = data.Icon;
    }
}