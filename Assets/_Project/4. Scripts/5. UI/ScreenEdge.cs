using UnityEngine;

// Where a point in the world goes on the screen. If it's off screen it's
// pushed back to the edge, and the angle says which way it is.
// The enemy markers use it, and the waypoint arrow will too.
public static class ScreenEdge
{
    // margin is a fraction of the screen height. Returns true if the point is
    // on screen by itself.
    public static bool Place(Camera cam, Vector3 world, float margin, out Vector3 screen, out float angle)
    {
        Vector3 p = cam.WorldToScreenPoint(world);
        Vector2 centre = new Vector2(Screen.width, Screen.height) * 0.5f;
        Vector2 half = centre - Vector2.one * (margin * Screen.height);

        Vector2 dir = (Vector2)p - centre;

        // Points behind a perspective camera come out mirrored. An orthographic
        // one doesn't do that, and with ours half the map is behind it.
        bool behind = p.z < 0f && !cam.orthographic;
        if (behind) dir = -dir;

        bool onScreen = !behind && Mathf.Abs(dir.x) <= half.x && Mathf.Abs(dir.y) <= half.y;

        if (!onScreen)
        {
            // stretch or shrink the direction until it touches the nearest edge
            float toSide = half.x / Mathf.Max(Mathf.Abs(dir.x), 0.001f);
            float toTop = half.y / Mathf.Max(Mathf.Abs(dir.y), 0.001f);
            dir *= Mathf.Min(toSide, toTop);
        }

        screen = centre + dir;
        angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        return onScreen;
    }
}