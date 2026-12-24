using System.Collections.Generic;
using UnityEngine;

// "!" over an enemy that's calling the alarm, also through walls and from off
// screen - it's the one thing the player has a few seconds to stop.
// "?" over an enemy that heard something, only while the map is Covert.
//
// Nothing is stored on the enemies. They're pooled, so a marker kept on one
// would come back with its next life.
[DefaultExecutionOrder(200)]   // after the camera has moved
public class EnemyMarkers : MonoBehaviour
{
    [SerializeField] EnemySpawnService spawner;
    [SerializeField] EnemyMarker markerPrefab;
    [SerializeField] float height = 2.6f;
    [Tooltip("Gap to the edge of the screen, as a fraction of its height.")]
    [SerializeField] float edgeMargin = 0.07f;

    [Header("Colours")]
    [SerializeField] Color callingColor = new Color(1f, 0.25f, 0.2f);
    [SerializeField] Color suspiciousColor = new Color(1f, 0.8f, 0.2f);

    readonly List<Enemy> enemies = new List<Enemy>();
    readonly List<EnemyMarker> markers = new List<EnemyMarker>();
    Camera cam;
    int used;

    void Start()
    {
        cam = Camera.main;
    }

    void LateUpdate()
    {
        used = 0;
        spawner.GetAliveEnemies(enemies);

        foreach (Enemy enemy in enemies)
        {
            if (IsCalling(enemy)) Mark(enemy, "!", callingColor, true);
            else if (IsSuspicious(enemy)) Mark(enemy, "?", suspiciousColor, false);
        }

        for (int i = used; i < markers.Count; i++)
            markers[i].gameObject.SetActive(false);
    }

    // Only while it can still be stopped. Once the call is out, killing him
    // doesn't take it back, even though the clip is still playing.
    bool IsCalling(Enemy enemy) => enemy.IsAlerting && !enemy.AlertCallSent;

    bool IsSuspicious(Enemy enemy)
    {
        if (AlertState.Current != AlertTier.Covert) return false;
        return enemy.CurrentState == AIState.Investigate || enemy.CurrentState == AIState.LookAround;
    }

    void Mark(Enemy enemy, string symbol, Color color, bool showOffScreen)
    {
        Vector3 head = enemy.transform.position + Vector3.up * height;
        bool onScreen = ScreenEdge.Place(cam, head, edgeMargin, out Vector3 screen, out float angle);
        if (!onScreen && !showOffScreen) return;

        if (used == markers.Count) markers.Add(Instantiate(markerPrefab, transform));
        EnemyMarker marker = markers[used++];

        marker.gameObject.SetActive(true);
        marker.transform.position = screen;
        marker.Show(symbol, color);
        marker.PointAt(!onScreen, angle);
    }
}