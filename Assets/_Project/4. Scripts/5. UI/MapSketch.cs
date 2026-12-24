using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Draws the map picture once, from the NavMesh: walkable ground is light,
// blocked areas inside the level are dark, outside stays empty.
//
// It's drawn already turned to match the camera, so up on the map is up on
// the screen. ToMap and ToWorld go between the two, in metres.
public class MapSketch : MonoBehaviour
{
    [SerializeField] float pixelsPerMetre = 4f;
    [Tooltip("Big levels get fewer pixels per metre instead of a bigger texture.")]
    [SerializeField] int maxTextureSize = 1024;

    [Header("Colours")]
    [SerializeField] Color32 groundColor = new Color32(168, 134, 96, 235);
    [SerializeField] Color32 stripeColor = new Color32(150, 119, 85, 235);
    [SerializeField] Color32 blockedColor = new Color32(62, 46, 34, 245);

    public Texture2D Picture { get; private set; }
    public Vector2 Centre { get; private set; }
    public Vector2 Size { get; private set; }

    Vector3 right;
    Vector3 up;
    int width;
    int height;

    public Vector2 ToMap(Vector3 world) => new Vector2(Vector3.Dot(world, right), Vector3.Dot(world, up));
    public Vector3 ToWorld(Vector2 map) => right * map.x + up * map.y;

    public void Build(Camera cam)
    {
        right = Flat(cam.transform.right);
        up = Flat(cam.transform.forward);

        NavMeshTriangulation mesh = NavMesh.CalculateTriangulation();
        if (mesh.vertices.Length == 0)
        {
            Debug.LogError($"{name}: no NavMesh in the scene - the map will be empty.");
            return;
        }

        // everything in map space first, to find out how big the level is
        Vector2[] points = new Vector2[mesh.vertices.Length];
        Vector2 min = Vector2.positiveInfinity;
        Vector2 max = Vector2.negativeInfinity;
        for (int i = 0; i < points.Length; i++)
        {
            points[i] = ToMap(mesh.vertices[i]);
            min = Vector2.Min(min, points[i]);
            max = Vector2.Max(max, points[i]);
        }

        // a bit of room all round, so the flood fill below can get past the edges
        min -= Vector2.one * 2f;
        max += Vector2.one * 2f;
        Size = max - min;
        Centre = (min + max) * 0.5f;

        float scale = Mathf.Min(pixelsPerMetre, maxTextureSize / Mathf.Max(Size.x, Size.y));
        width = Mathf.CeilToInt(Size.x * scale);
        height = Mathf.CeilToInt(Size.y * scale);

        for (int i = 0; i < points.Length; i++)
            points[i] = (points[i] - min) * scale;

        bool[] walkable = new bool[width * height];
        for (int i = 0; i < mesh.indices.Length; i += 3)
            FillTriangle(walkable, points[mesh.indices[i]], points[mesh.indices[i + 1]], points[mesh.indices[i + 2]]);

        Paint(walkable, FindOutside(walkable));
    }

    static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v.normalized;
    }

    void FillTriangle(bool[] walkable, Vector2 a, Vector2 b, Vector2 c)
    {
        int minX = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x))));
        int maxX = Mathf.Min(width - 1, Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x))));
        int minY = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y))));
        int maxY = Mathf.Min(height - 1, Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y))));

        for (int y = minY; y <= maxY; y++)
            for (int x = minX; x <= maxX; x++)
                if (IsInside(new Vector2(x + 0.5f, y + 0.5f), a, b, c))
                    walkable[y * width + x] = true;
    }

    // On the same side of all three edges.
    static bool IsInside(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        float ab = Side(p, a, b);
        float bc = Side(p, b, c);
        float ca = Side(p, c, a);

        bool anyNegative = ab < 0f || bc < 0f || ca < 0f;
        bool anyPositive = ab > 0f || bc > 0f || ca > 0f;
        return !(anyNegative && anyPositive);
    }

    static float Side(Vector2 p, Vector2 a, Vector2 b) =>
        (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x);

    // Flood fill from the corner. What it can't reach and can't be walked on
    // is something standing inside the level.
    bool[] FindOutside(bool[] walkable)
    {
        bool[] outside = new bool[walkable.Length];
        Stack<int> open = new Stack<int>();
        open.Push(0);

        while (open.Count > 0)
        {
            int i = open.Pop();
            if (outside[i] || walkable[i]) continue;
            outside[i] = true;

            int x = i % width;
            int y = i / width;
            if (x > 0) open.Push(i - 1);
            if (x < width - 1) open.Push(i + 1);
            if (y > 0) open.Push(i - width);
            if (y < height - 1) open.Push(i + width);
        }

        return outside;
    }

    void Paint(bool[] walkable, bool[] outside)
    {
        Color32[] pixels = new Color32[walkable.Length];
        Color32 clear = new Color32(0, 0, 0, 0);

        for (int i = 0; i < pixels.Length; i++)
        {
            if (walkable[i]) pixels[i] = i / width % 8 < 2 ? stripeColor : groundColor;
            else pixels[i] = outside[i] ? clear : blockedColor;
        }

        Picture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        Picture.wrapMode = TextureWrapMode.Clamp;
        Picture.SetPixels32(pixels);
        Picture.Apply();
    }

    void OnDestroy()
    {
        if (Picture != null) Destroy(Picture);
    }
}