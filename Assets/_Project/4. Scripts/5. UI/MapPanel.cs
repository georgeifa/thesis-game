using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// The map. The weapon panel grows upwards and turns into it while the player
// is in the UsingMap state. The crosshair stays in the middle and the map
// moves under it.
//
// It also holds the waypoint, since this is the only place that sets it.
[RequireComponent(typeof(MapSketch))]
public class MapPanel : MonoBehaviour
{
    [Header("Game")]
    [SerializeField] PlayerCombatController combat;
    [SerializeField] PlayerHealthManager health;
    [SerializeField] ExtractionPad pad;

    [Header("Input")]
    [SerializeField] InputActionReference moveAction;
    [SerializeField] InputActionReference lookAction;
    [Tooltip("Attack")]
    [SerializeField] InputActionReference placeAction;
    [Tooltip("Aim")]
    [SerializeField] InputActionReference removeAction;
    [SerializeField] float mouseSpeed = 1f;
    [SerializeField] float keySpeed = 350f;

    [Header("Panel")]
    [SerializeField] RectTransform panel;
    [SerializeField] CanvasGroup weaponGroup;
    [SerializeField] CanvasGroup mapGroup;
    [SerializeField] float closedHeight = 150f;
    [SerializeField] float openHeight = 440f;
    [SerializeField] float openSpeed = 5f;

    [Header("Map")]
    [SerializeField] RectTransform view;
    [SerializeField] RawImage terrain;
    [Tooltip("Zoom. UI pixels per metre.")]
    [SerializeField] float zoom = 4f;

    [Header("Icons")]
    [SerializeField] Image iconPrefab;
    [Tooltip("Empty object inside the view, behind the player arrow.")]
    [SerializeField] RectTransform iconParent;
    [SerializeField] Image playerIcon;
    [SerializeField] Image waypointIcon;
    [SerializeField] Sprite extractionSprite;
    [SerializeField] Sprite failedSprite;
    [SerializeField] Color openColor = Color.white;
    [SerializeField] Color lockedColor = new Color(1f, 1f, 1f, 0.4f);
    [SerializeField] Color failedColor = new Color(1f, 0.25f, 0.2f);

    [Header("Name line")]
    [SerializeField] GameObject nameBar;
    [SerializeField] TMP_Text nameText;
    [Tooltip("How close the crosshair has to be to an icon to snap to it.")]
    [SerializeField] float snapDistance = 16f;

    public bool HasWaypoint { get; private set; }
    public Vector3 Waypoint { get; private set; }

    readonly List<Image> icons = new List<Image>();
    int usedIcons;

    MapSketch sketch;
    Vector2 look;          // the point under the crosshair, in map metres
    float openAmount;
    bool isOpen;
    bool keysReleased;
    CursorLockMode oldLockMode;
    Vector2 oldMousePosition;

    // what the crosshair is on this frame
    string snapName;
    Vector3 snapPoint;
    float snapBest;

    void Start()
    {
        sketch = GetComponent<MapSketch>();
        sketch.Build(Camera.main);
        terrain.texture = sketch.Picture;
        terrain.rectTransform.sizeDelta = sketch.Size * zoom;
        mapGroup.alpha = 0f;
    }

    void Update()
    {
        bool open = ShouldBeOpen();
        if (open != isOpen)
        {
            isOpen = open;
            if (open) OnOpen();
            else OnClose();
        }

        openAmount = Mathf.MoveTowards(openAmount, isOpen ? 1f : 0f, openSpeed * Time.deltaTime);
        float height = Mathf.Lerp(closedHeight, openHeight, Mathf.SmoothStep(0f, 1f, openAmount));
        panel.sizeDelta = new Vector2(panel.sizeDelta.x, height);
        weaponGroup.alpha = 1f - openAmount;
        mapGroup.alpha = openAmount;

        if (openAmount <= 0f) return;

        if (isOpen) MoveView();
        DrawMap();
        if (isOpen) UpdateWaypoint();
    }

    // The mission check matters: if time runs out with the map up, the results
    // screen needs its cursor back.
    bool ShouldBeOpen()
    {
        MissionManager mission = MissionManager.Instance;
        return combat.currentState == CombatState.UsingMap
            && !health.IsDead
            && (mission == null || mission.IsRunning);
    }

    #region Opening and moving

    void OnOpen()
    {
        look = sketch.ToMap(health.transform.position);
        keysReleased = false;

        oldLockMode = Cursor.lockState;
        oldMousePosition = Mouse.current.position.ReadValue();
        Cursor.lockState = CursorLockMode.Locked;
    }

    void OnClose()
    {
        Cursor.lockState = oldLockMode;
        StartCoroutine(PutCursorBack());
    }

    // Unlocking leaves the cursor in the middle of the screen, and it can only
    // be moved once the unlock has gone through.
    IEnumerator PutCursorBack()
    {
        yield return null;
        if (!isOpen) Mouse.current.WarpCursorPosition(oldMousePosition);
    }

    void MoveView()
    {
        Vector2 keys = moveAction.action.ReadValue<Vector2>();

        // Opened while running: don't let the key he's still holding drag the map.
        if (keys == Vector2.zero) keysReleased = true;
        if (!keysReleased) keys = Vector2.zero;

        Vector2 mouse = lookAction.action.ReadValue<Vector2>();
        look += (mouse * mouseSpeed + keys * (keySpeed * Time.deltaTime)) / zoom;

        Vector2 half = sketch.Size * 0.5f;
        look.x = Mathf.Clamp(look.x, sketch.Centre.x - half.x, sketch.Centre.x + half.x);
        look.y = Mathf.Clamp(look.y, sketch.Centre.y - half.y, sketch.Centre.y + half.y);
    }

    #endregion

    #region Drawing

    void DrawMap()
    {
        terrain.rectTransform.anchoredPosition = (sketch.Centre - look) * zoom;

        usedIcons = 0;
        snapName = null;
        snapBest = snapDistance;

        if (MissionManager.Instance != null)
            foreach (MissionObjective o in MissionManager.Instance.Objectives)
                DrawObjective(o);

        DrawIcon(pad.transform.position, extractionSprite,
            pad.State == PadState.Locked ? lockedColor : openColor, "EXTRACTION");

        for (int i = usedIcons; i < icons.Count; i++)
            icons[i].gameObject.SetActive(false);

        DrawPlayer();

        waypointIcon.gameObject.SetActive(HasWaypoint);
        if (HasWaypoint) waypointIcon.rectTransform.anchoredPosition = ClampToView(ToView(Waypoint));

        nameBar.SetActive(snapName != null);
        if (snapName != null) nameText.text = snapName;
    }

    void DrawObjective(MissionObjective o)
    {
        if (o.IsComplete) return;

        Sprite sprite = o.mapIcon;
        Color color = o.State == ObjectiveState.Locked ? lockedColor : openColor;
        if (o.CantBeDone)
        {
            sprite = failedSprite;
            color = failedColor;
        }

        // Power is one objective but three places to go.
        if (o is RestorePowerObjective power)
        {
            foreach (GeneratorTarget g in power.Targets)
                if (g != null && !g.IsOn) DrawIcon(g.transform.position, sprite, color, o.displayName);
            return;
        }

        DrawIcon(o.Centre, sprite, color, o.displayName);
    }

    void DrawIcon(Vector3 world, Sprite sprite, Color color, string title)
    {
        if (usedIcons == icons.Count) icons.Add(Instantiate(iconPrefab, iconParent));
        Image icon = icons[usedIcons++];

        Vector2 position = ToView(world);

        icon.gameObject.SetActive(true);
        icon.sprite = sprite;
        icon.color = color;
        icon.rectTransform.anchoredPosition = ClampToView(position);

        // the crosshair is at zero, so the length is the distance to it
        if (position.magnitude < snapBest)
        {
            snapBest = position.magnitude;
            snapName = title;
            snapPoint = world;
        }
    }

    void DrawPlayer()
    {
        Transform player = health.transform;
        Vector2 facing = sketch.ToMap(player.forward);

        playerIcon.rectTransform.anchoredPosition = ClampToView(ToView(player.position));
        playerIcon.rectTransform.localRotation =
            Quaternion.Euler(0f, 0f, Mathf.Atan2(facing.y, facing.x) * Mathf.Rad2Deg - 90f);
    }

    Vector2 ToView(Vector3 world) => (sketch.ToMap(world) - look) * zoom;

    // Icons outside the view wait at its edge, so the player knows which way to go.
    Vector2 ClampToView(Vector2 position)
    {
        Vector2 half = view.rect.size * 0.5f - Vector2.one * 16f;
        position.x = Mathf.Clamp(position.x, -half.x, half.x);
        position.y = Mathf.Clamp(position.y, -half.y, half.y);
        return position;
    }

    #endregion

    #region Waypoint

    void UpdateWaypoint()
    {
        if (placeAction.action.WasPressedThisFrame())
            SetWaypoint(snapName != null ? snapPoint : PointUnderCrosshair());

        if (removeAction.action.WasPressedThisFrame())
            HasWaypoint = false;
    }

    public void SetWaypoint(Vector3 point)
    {
        Waypoint = point;
        HasWaypoint = true;
    }

    // Moved onto the nearest walkable spot, so it can't end up inside a wall.
    Vector3 PointUnderCrosshair()
    {
        Vector3 point = sketch.ToWorld(look);
        point.y = health.transform.position.y;

        if (NavMesh.SamplePosition(point, out NavMeshHit hit, 20f, NavMesh.AllAreas))
            return hit.position;
        return point;
    }

    #endregion
}