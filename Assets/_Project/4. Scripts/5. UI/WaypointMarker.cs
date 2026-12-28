using TMPro;
using UnityEngine;

// The waypoint in the world: a pin with the distance on it. Off screen it
// waits at the edge with an arrow pointing the way.
[DefaultExecutionOrder(200)]   // after the camera has moved
public class WaypointMarker : MonoBehaviour
{
    [SerializeField] MapPanel map;
    [SerializeField] Transform player;

    [Header("Marker")]
    [SerializeField] RectTransform marker;
    [SerializeField] RectTransform arrowPivot;
    [SerializeField] TMP_Text distanceText;
    [SerializeField] float height = 2f;
    [Tooltip("Gap to the edge of the screen, as a fraction of its height.")]
    [SerializeField] float edgeMargin = 0.07f;

    Camera cam;
    int shownDistance = -1;

    void Start()
    {
        cam = Camera.main;
    }

    void LateUpdate()
    {
        // the map shows it already, and the panel would be underneath
        bool show = map.HasWaypoint && !map.IsOpen;
        marker.gameObject.SetActive(show);
        if (!show) return;

        bool onScreen = ScreenEdge.Place(cam, map.Waypoint + Vector3.up * height, edgeMargin,
                                         out Vector3 screen, out float angle);
        marker.position = screen;
        arrowPivot.gameObject.SetActive(!onScreen);
        arrowPivot.localRotation = Quaternion.Euler(0f, 0f, angle);

        Vector3 way = map.Waypoint - player.position;
        way.y = 0f;
        int distance = Mathf.RoundToInt(way.magnitude);
        if (distance != shownDistance)
        {
            shownDistance = distance;
            distanceText.text = $"{distance} m";
        }
    }
}