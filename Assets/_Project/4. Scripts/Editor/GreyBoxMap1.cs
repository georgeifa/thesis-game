using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;

// Builds the grey box of map 1 from the plan: floor, outer edge, cliffs, slot
// markers and patrol points. One unit is one metre. After that everything is a
// normal object and can be moved or deleted by hand.
//
// Has to live in a folder called Editor.
public class GreyBoxMap1 : EditorWindow
{
    int groundLayer;
    int wallLayer;
    Material groundMaterial;
    Material wallMaterial;
    float cliffHeight = 4f;
    float turn;   // the plan is drawn as seen on screen, so it turns with the camera

    // x is right on the screen, y is up on the screen
    static readonly Vector2[] Edge =
    {
        new(-70, -62), new(-46, -80), new(-6, -84), new(30, -88), new(62, -72), new(84, -44),
        new(94, -8), new(96, 30), new(90, 66), new(58, 78), new(22, 84), new(-20, 76),
        new(-52, 72), new(-84, 56), new(-106, 30), new(-102, 0), new(-88, -30)
    };

    static readonly Vector2[][] Cliffs =
    {
        new Vector2[] { new(-17.7f, -24.9f), new(-23.3f, -15.2f), new(-32.5f, -13.1f), new(-40.5f, -17.1f), new(-42.9f, -27.7f), new(-37.3f, -37.5f), new(-29.9f, -42.9f), new(-20.4f, -45.4f), new(-16.8f, -35.4f) },
        new Vector2[] { new(-23.6f, 10.1f), new(-20.8f, 20.2f), new(-21.6f, 28.5f), new(-28, 28.3f), new(-35, 22.3f), new(-41.1f, 12.6f), new(-43.6f, 1), new(-38.5f, -3.8f), new(-30.3f, -0.5f) },
        new Vector2[] { new(-1.8f, 66.2f), new(-5.2f, 70.4f), new(-13.1f, 71.7f), new(-21.8f, 69.5f), new(-26.3f, 64.4f), new(-26, 59.2f), new(-18.2f, 57.9f), new(-10.8f, 57.6f), new(-2.9f, 60.8f) },
        new Vector2[] { new(50.7f, 37.8f), new(43.6f, 43), new(32.1f, 41), new(23.1f, 34.7f), new(20.2f, 27.1f), new(20.5f, 19.4f), new(30.4f, 17.9f), new(41.8f, 20.8f), new(48.3f, 29.1f) },
        new Vector2[] { new(49.3f, -27.5f), new(53.1f, -16.7f), new(53, -6.3f), new(44, -6.1f), new(34.4f, -9.1f), new(27.5f, -19.9f), new(27.4f, -29.8f), new(31, -37.6f), new(40.5f, -34.3f) },
        new Vector2[] { new(-67.4f, -4), new(-67.7f, -1.1f), new(-71.2f, -0.5f), new(-74.6f, -0.3f), new(-76.2f, -2.8f), new(-76.4f, -5.3f), new(-74.8f, -7.9f), new(-71.2f, -7.6f), new(-68, -6.7f) },
        new Vector2[] { new(18.5f, -33.7f), new(13, -32), new(9.5f, -33.3f), new(7.2f, -36.1f), new(11.7f, -40.2f), new(16.3f, -43.6f), new(22.1f, -44.7f), new(23.2f, -41.2f), new(23, -37.6f) },
        new Vector2[] { new(53.1f, 72), new(51.3f, 75.1f), new(47.2f, 77), new(42.8f, 76), new(38.8f, 73.9f), new(38.8f, 70.1f), new(42.3f, 67.5f), new(47.1f, 67.5f), new(51.4f, 68.8f) },
        new Vector2[] { new(-64.4f, 32), new(-67.6f, 37.1f), new(-72.3f, 39.7f), new(-75.4f, 36.2f), new(-76.4f, 31), new(-74.3f, 25.1f), new(-70.1f, 22.4f), new(-66, 22), new(-63.5f, 26) },
        new Vector2[] { new(93, 28), new(92, 33.4f), new(88.9f, 36.2f), new(85.8f, 34.2f), new(83.9f, 30.4f), new(83.5f, 25.4f), new(85.7f, 21.5f), new(88.9f, 19.4f), new(92, 22.6f) },
        new Vector2[] { new(-5.1f, 16.4f), new(-8.1f, 19.2f), new(-11.4f, 19.2f), new(-13.3f, 17), new(-11.8f, 13.2f), new(-9.4f, 10.3f), new(-6.4f, 9.3f), new(-4, 10.2f), new(-2.9f, 13) },
        new Vector2[] { new(33.6f, -60), new(33.2f, -56.6f), new(30.7f, -54.9f), new(27.8f, -55.1f), new(26.5f, -58.4f), new(26.5f, -61.6f), new(27.9f, -64.6f), new(30.7f, -65.1f), new(32.9f, -63) },
        new Vector2[] { new(-47.1f, -54), new(-51.4f, -53.3f), new(-55.5f, -52.8f), new(-58.7f, -56.2f), new(-61.4f, -60.1f), new(-58.2f, -62.1f), new(-55, -64.1f), new(-50.3f, -61.8f), new(-47.1f, -58.1f) },
        new Vector2[] { new(7.6f, 36.7f), new(8.4f, 41.2f), new(6.9f, 44.1f), new(4.2f, 44.3f), new(1.4f, 41.4f), new(-0.5f, 37), new(0.3f, 33.3f), new(2.2f, 31), new(5.2f, 33.4f) },
        new Vector2[] { new(51.9f, 9), new(50.1f, 12.9f), new(47, 14.6f), new(44.9f, 12.2f), new(43.5f, 9.1f), new(44.7f, 4.9f), new(47.4f, 2.2f), new(50, 3.1f), new(51.4f, 5.5f) }
    };

    static readonly Vector2 Pad = new Vector2(12, -68);
    static readonly Vector2[] Large = { new(-62, -22), new(-46, 44), new(24, 60), new(70, 4), new(6, -4) };
    static readonly Vector2[] Small = { new(-32, -60), new(-90, 18), new(-12, 36), new(68, 52), new(56, -46) };

    static readonly Vector2[] RouteWest = { new(-32, -60), new(-56, -28), new(-90, 18), new(-52, 46), new(-12, 36), new(-3, -1) };
    static readonly Vector2[] RouteEast = { new(24, 52), new(68, 52), new(76, 8), new(56, -46), new(16, -6) };

    [MenuItem("Tools/Grey Box Map 1")]
    static void Open()
    {
        GreyBoxMap1 window = GetWindow<GreyBoxMap1>("Grey Box");
        if (Camera.main != null) window.turn = Camera.main.transform.eulerAngles.y;
    }

    void OnGUI()
    {
        EditorGUILayout.HelpBox("Use the same layers as the floor and the walls of the test scene.", MessageType.Info);
        groundLayer = EditorGUILayout.LayerField("Ground layer", groundLayer);
        wallLayer = EditorGUILayout.LayerField("Wall layer", wallLayer);
        groundMaterial = (Material)EditorGUILayout.ObjectField("Ground material", groundMaterial, typeof(Material), false);
        wallMaterial = (Material)EditorGUILayout.ObjectField("Wall material", wallMaterial, typeof(Material), false);
        cliffHeight = EditorGUILayout.FloatField("Cliff height", cliffHeight);
        turn = EditorGUILayout.FloatField("Camera Y rotation", turn);

        if (GUILayout.Button("Build")) Build();
    }

    void Build()
    {
        Transform root = new GameObject("Map1").transform;
        Undo.RegisterCreatedObjectUndo(root.gameObject, "Grey box");

        MakeFloor(root);
        MakeEdge(root);

        Transform cliffs = Group("Cliffs", root);
        for (int i = 0; i < Cliffs.Length; i++) MakeCliff(cliffs, i);

        Transform slots = Group("Slots", root);
        for (int i = 0; i < Large.Length; i++) MakeSlot(slots, $"Slot {(char)('A' + i)}", Large[i], SlotSize.Large);
        for (int i = 0; i < Small.Length; i++) MakeSlot(slots, $"Slot {i + 1}", Small[i], SlotSize.Small);
        Marker("Pad position", slots, Pad);

        MakeRoute(root, "Patrol West", RouteWest);
        MakeRoute(root, "Patrol East", RouteEast);

        // turned last, so everything above could use plain plan coordinates
        root.rotation = Quaternion.Euler(0f, turn, 0f);
        Selection.activeTransform = root;
    }

    #region Shapes

    void MakeFloor(Transform root)
    {
        List<Vector2> outline = Smooth(Edge);
        List<Vector3> v = new List<Vector3>();

        for (int i = 0; i < outline.Count; i++)
            Triangle(v, Vector3.zero, At(outline[(i + 1) % outline.Count], 0f), At(outline[i], 0f));

        MakeObject("Floor", root, v, groundLayer, groundMaterial);
    }

    // A wall all round. Low at the bottom of the screen, where it would stand
    // between the camera and the player, high at the top.
    void MakeEdge(Transform root)
    {
        List<Vector2> outline = Smooth(Edge);
        List<Vector3> v = new List<Vector3>();

        for (int i = 0; i < outline.Count; i++)
        {
            Vector2 a = outline[i];
            Vector2 b = outline[(i + 1) % outline.Count];
            float ha = EdgeHeight(a);
            float hb = EdgeHeight(b);

            Quad(v, At(b, 0f), At(b, hb), At(a, ha), At(a, 0f));                        // facing in
            Quad(v, At(a, ha), At(b, hb), At(b * 1.12f, hb), At(a * 1.12f, ha));         // top
        }

        NotWalkable(MakeObject("Edge", root, v, wallLayer, wallMaterial));
    }

    static float EdgeHeight(Vector2 p) => Mathf.Lerp(1.5f, 7f, Mathf.InverseLerp(-85f, 60f, p.y));

    void MakeCliff(Transform parent, int index)
    {
        List<Vector2> outline = Smooth(Cliffs[index]);

        Vector2 middle = Vector2.zero;
        foreach (Vector2 p in outline) middle += p / outline.Count;

        List<Vector3> v = new List<Vector3>();
        for (int i = 0; i < outline.Count; i++)
        {
            Vector2 a = outline[i] - middle;
            Vector2 b = outline[(i + 1) % outline.Count] - middle;

            Quad(v, At(a, 0f), At(a, cliffHeight), At(b, cliffHeight), At(b, 0f));       // side
            Triangle(v, Vector3.up * cliffHeight, At(b, cliffHeight), At(a, cliffHeight)); // top
            Triangle(v, Vector3.up * 0.5f, At(b, 0.5f), At(a, 0.5f));                      // see below
        }

        // It's hollow. Without the second lid just above the floor, the NavMesh
        // finds room for an enemy inside the cliff.
        GameObject cliff = MakeObject($"Cliff {index + 1}", parent, v, wallLayer, wallMaterial);
        cliff.transform.localPosition = At(middle, 0f);
        NotWalkable(cliff);
    }

    static Vector3 At(Vector2 plan, float height) => new Vector3(plan.x, height, plan.y);

    static void Triangle(List<Vector3> v, Vector3 a, Vector3 b, Vector3 c)
    {
        v.Add(a);
        v.Add(b);
        v.Add(c);
    }

    static void Quad(List<Vector3> v, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        Triangle(v, a, b, c);
        Triangle(v, a, c, d);
    }

    // Rounds the outline off, a few points between every two of the plan.
    static List<Vector2> Smooth(Vector2[] p)
    {
        List<Vector2> result = new List<Vector2>();
        for (int i = 0; i < p.Length; i++)
        {
            Vector2 a = p[(i + p.Length - 1) % p.Length];
            Vector2 b = p[i];
            Vector2 c = p[(i + 1) % p.Length];
            Vector2 d = p[(i + 2) % p.Length];

            for (int step = 0; step < 4; step++)
            {
                float t = step / 4f;
                result.Add(0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t)
                                   + (3f * b - a - 3f * c + d) * (t * t * t)));
            }
        }
        return result;
    }

    #endregion

    #region Objects

    static GameObject MakeObject(string title, Transform parent, List<Vector3> vertices, int layer, Material material)
    {
        int[] triangles = new int[vertices.Count];
        for (int i = 0; i < triangles.Length; i++) triangles[i] = i;

        Mesh mesh = new Mesh { name = title };
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        GameObject obj = new GameObject(title);
        obj.transform.SetParent(parent, false);
        obj.layer = layer;
        obj.AddComponent<MeshFilter>().sharedMesh = mesh;
        obj.AddComponent<MeshRenderer>().sharedMaterial = material;
        obj.AddComponent<MeshCollider>().sharedMesh = mesh;
        return obj;
    }

    // Nothing should ever stand on top of it, and the map draws it dark.
    static void NotWalkable(GameObject obj)
    {
        NavMeshModifier modifier = obj.AddComponent<NavMeshModifier>();
        modifier.overrideArea = true;
        modifier.area = 1;
    }

    static Transform Group(string title, Transform parent)
    {
        Transform group = new GameObject(title).transform;
        group.SetParent(parent, false);
        return group;
    }

    static Transform Marker(string title, Transform parent, Vector2 plan)
    {
        Transform marker = Group(title, parent);
        marker.localPosition = At(plan, 0f);
        return marker;
    }

    static void MakeSlot(Transform parent, string title, Vector2 plan, SlotSize size)
    {
        Marker(title, parent, plan).gameObject.AddComponent<ObjectiveSlot>().size = size;
    }

    static void MakeRoute(Transform root, string title, Vector2[] points)
    {
        Transform route = Group(title, root);
        for (int i = 0; i < points.Length; i++) Marker($"Point {i + 1}", route, points[i]);
    }

    #endregion
}
