using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations.Rigging;

// One-time tool: moves everything that hangs off the old player skeleton onto
// a new one. Has to live in a folder called Editor.
//
// Both models are put in the same pose first. Bones of two skeletons don't
// point the same way, so copying local offsets across would turn every socket.
public class PlayerModelSwap : EditorWindow
{
    Animator player;
    Avatar oldAvatar;     // the one the old model was imported with
    Animator newModel;    // the new model, already in the scene
    Transform oldHips;

    readonly Dictionary<Transform, Transform> boneMap = new Dictionary<Transform, Transform>();
    readonly HashSet<Transform> oldBones = new HashSet<Transform>();

    [MenuItem("Tools/Player Model Swap")]
    static void Open() => GetWindow<PlayerModelSwap>("Model Swap");

    void OnGUI()
    {
        player = (Animator)EditorGUILayout.ObjectField("Player", player, typeof(Animator), true);
        oldAvatar = (Avatar)EditorGUILayout.ObjectField("Old avatar", oldAvatar, typeof(Avatar), false);
        newModel = (Animator)EditorGUILayout.ObjectField("New model", newModel, typeof(Animator), true);
        oldHips = (Transform)EditorGUILayout.ObjectField("Old hips", oldHips, typeof(Transform), true);

        GUI.enabled = player != null && oldAvatar != null && newModel != null && oldHips != null && !Application.isPlaying;
        if (GUILayout.Button("1. Match pose")) MatchPose();
        EditorGUILayout.HelpBox("The new model should now stand exactly in the old one, arms included. Only continue if it does.", MessageType.Info);
        if (GUILayout.Button("2. Swap")) Swap();
        GUI.enabled = true;
    }

    void Swap()
    {
        if (!MapBones()) return;

        if (PrefabUtility.IsPartOfPrefabInstance(newModel))
            PrefabUtility.UnpackPrefabInstance(PrefabUtility.GetOutermostPrefabInstanceRoot(newModel),
                PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

        FixHandTargets();   // before Relink, it needs to know the old hands
        Relink();
        MoveSockets();
        Finish();
    }

    void MatchPose()
    {
        Transform oldRoot = oldHips.parent;
        newModel.transform.SetPositionAndRotation(oldRoot.position, oldRoot.rotation);

        HumanPose pose = new HumanPose();
        using (HumanPoseHandler from = new HumanPoseHandler(oldAvatar, oldRoot))
            from.GetHumanPose(ref pose);
        using (HumanPoseHandler to = new HumanPoseHandler(newModel.avatar, newModel.transform))
            to.SetHumanPose(ref pose);
    }

    // The old skeleton goes by its Mixamo names, the new one by its avatar.
    bool MapBones()
    {
        boneMap.Clear();
        oldBones.Clear();

        Dictionary<string, Transform> oldByRole = MixamoBonesByRole(oldHips);
        Dictionary<string, Transform> newByRole = BonesByRole(newModel.avatar, newModel.transform);

        foreach (KeyValuePair<string, Transform> bone in oldByRole)
            if (newByRole.TryGetValue(bone.Key, out Transform match)) boneMap[bone.Value] = match;

        // the skeleton itself, by its name prefix. Everything else under it is ours.
        string prefix = oldHips.name.Substring(0, oldHips.name.IndexOf(':') + 1);
        foreach (Transform t in oldHips.GetComponentsInChildren<Transform>(true))
            if (prefix != "" && t.name.StartsWith(prefix)) oldBones.Add(t);

        Debug.Log($"[Swap] old bones: {oldByRole.Count}, new avatar: {newByRole.Count}, " +
                  $"matched: {boneMap.Count}, old skeleton: {oldBones.Count}");

        if (boneMap.ContainsKey(oldHips) && oldBones.Count > 0) return true;
        Debug.LogError("Couldn't match the skeletons - nothing was changed on the player.");
        return false;
    }

    static Dictionary<string, Transform> MixamoBonesByRole(Transform hips)
    {
        // what Mixamo calls it -> what Unity calls it
        Dictionary<string, string> roles = new Dictionary<string, string>
        {
            { "Hips", "Hips" }, { "Spine", "Spine" }, { "Spine1", "Chest" }, { "Spine2", "UpperChest" },
            { "Neck", "Neck" }, { "Head", "Head" }
        };

        string[] joints = { "Proximal", "Intermediate", "Distal" };
        foreach (string side in new[] { "Left", "Right" })
        {
            roles[side + "Shoulder"] = side + "Shoulder";
            roles[side + "Arm"] = side + "UpperArm";
            roles[side + "ForeArm"] = side + "LowerArm";
            roles[side + "Hand"] = side + "Hand";
            roles[side + "UpLeg"] = side + "UpperLeg";
            roles[side + "Leg"] = side + "LowerLeg";
            roles[side + "Foot"] = side + "Foot";
            roles[side + "ToeBase"] = side + "Toes";

            foreach (string finger in new[] { "Thumb", "Index", "Middle", "Ring", "Pinky" })
                for (int i = 0; i < 3; i++)
                    roles[$"{side}Hand{finger}{i + 1}"] = $"{side} {(finger == "Pinky" ? "Little" : finger)} {joints[i]}";
        }

        Dictionary<string, Transform> byRole = new Dictionary<string, Transform>();
        foreach (Transform t in hips.GetComponentsInChildren<Transform>(true))
        {
            string plain = t.name.Substring(t.name.IndexOf(':') + 1);
            if (roles.TryGetValue(plain, out string role)) byRole[role] = t;
        }
        return byRole;
    }

    // "LeftHand" -> the transform that is the left hand in this model.
    static Dictionary<string, Transform> BonesByRole(Avatar avatar, Transform root)
    {
        Dictionary<string, Transform> byName = new Dictionary<string, Transform>();
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            byName[t.name] = t;

        Dictionary<string, Transform> byRole = new Dictionary<string, Transform>();
        if (avatar == null) return byRole;

        foreach (HumanBone bone in avatar.humanDescription.human)
            if (byName.TryGetValue(bone.boneName, out Transform t)) byRole[bone.humanName] = t;
        return byRole;
    }

    // Finger tips and the like have no match, so go up until something does.
    Transform NewBoneFor(Transform oldBone)
    {
        while (oldBone != null)
        {
            if (boneMap.TryGetValue(oldBone, out Transform found)) return found;
            oldBone = oldBone.parent;
        }
        return boneMap[oldHips];
    }

    void MoveSockets()
    {
        List<Transform> sockets = new List<Transform>();
        foreach (Transform bone in oldBones)
            foreach (Transform child in bone)
                if (!oldBones.Contains(child)) sockets.Add(child);

        foreach (Transform socket in sockets)
        {
            Transform oldBone = socket.parent;
            Transform newBone = NewBoneFor(oldBone);
            Vector3 offset = socket.position - oldBone.position;

            socket.SetParent(newBone, true);              // keeps its rotation and size
            socket.position = newBone.position + offset;  // the arms aren't the same length
            Debug.Log($"[Swap] socket {socket.name}: {oldBone.name} -> {newBone.name}");
        }
    }

    // The hand is turned to match its IK target. The new hand bone points
    // another way, so it gets a target of its own with the difference in it.
    void FixHandTargets()
    {
        foreach (TwoBoneIKConstraint ik in player.GetComponentsInChildren<TwoBoneIKConstraint>(true))
        {
            Transform tip = ik.data.tip;
            Transform target = ik.data.target;
            if (tip == null || target == null || !boneMap.TryGetValue(tip, out Transform newTip)) continue;

            Transform turned = new GameObject($"{target.name} ({newTip.name})").transform;
            turned.SetParent(target, false);
            turned.localRotation = Quaternion.Inverse(tip.rotation) * newTip.rotation;

            TwoBoneIKConstraintData data = ik.data;
            data.target = turned;
            ik.data = data;
            EditorUtility.SetDirty(ik);
            Debug.Log($"[Swap] {ik.name} now follows {turned.name}");
        }
    }

    // Anything in the scene that points at an old bone gets the new one.
    void Relink()
    {
        foreach (GameObject root in player.gameObject.scene.GetRootGameObjects())
            foreach (Component c in root.GetComponentsInChildren<Component>(true))
                RelinkComponent(c);
    }

    void RelinkComponent(Component c)
    {
        if (c == null || c is Transform || c is SkinnedMeshRenderer) return;

        SerializedObject so = new SerializedObject(c);
        SerializedProperty p = so.GetIterator();
        bool changed = false;

        while (p.Next(true))
        {
            if (p.propertyType != SerializedPropertyType.ObjectReference) continue;
            Transform t = p.objectReferenceValue as Transform;
            if (t == null || !oldBones.Contains(t)) continue;

            p.objectReferenceValue = NewBoneFor(t);
            changed = true;
            Debug.Log($"[Swap] {c.name} / {c.GetType().Name}: {t.name} -> {p.objectReferenceValue.name}", c);
        }

        if (changed) so.ApplyModifiedPropertiesWithoutUndo();
    }

    void Finish()
    {
        Transform visual = oldHips.parent;
        Avatar avatar = newModel.avatar;
        GameObject model = newModel.gameObject;

        foreach (Transform t in model.GetComponentsInChildren<Transform>(true))
            if (t.gameObject.layer == 0) t.gameObject.layer = player.gameObject.layer;

        model.transform.SetParent(visual, true);
        DestroyImmediate(newModel);      // two Animators would fight
        player.avatar = avatar;

        // kept but hidden, until it's all been checked
        foreach (SkinnedMeshRenderer r in visual.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            if (r.rootBone != null && oldBones.Contains(r.rootBone)) r.gameObject.SetActive(false);
        oldHips.gameObject.SetActive(false);

        EditorUtility.SetDirty(player);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
        Debug.Log("[Swap] done. Check the player, then delete the old meshes and the old hips.");
    }
}