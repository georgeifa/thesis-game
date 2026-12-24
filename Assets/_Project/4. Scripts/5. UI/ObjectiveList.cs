using System.Collections.Generic;
using UnityEngine;

// Top left of the HUD. One row per objective in the mission's order, the ones
// it unlocks indented under it, and extraction at the bottom.
public class ObjectiveList : MonoBehaviour
{
    [SerializeField] ObjectiveRow rowPrefab;
    [Tooltip("How far an objective is pushed in under the one that unlocks it.")]
    [SerializeField] float indent = 24f;
    [Tooltip("The last row follows what the pad is doing.")]
    [SerializeField] ExtractionPad pad;

    // same order, rows[i] shows shown[i]
    readonly List<ObjectiveRow> rows = new List<ObjectiveRow>();
    readonly List<MissionObjective> shown = new List<MissionObjective>();
    ObjectiveRow extractionRow;
    float nextRefresh;

    void Update()
    {
        // ten times a second is plenty for a list
        if (Time.time < nextRefresh) return;
        nextRefresh = Time.time + 0.1f;

        MissionManager mission = MissionManager.Instance;
        if (mission == null || mission.Objectives.Count == 0) return;

        if (rows.Count == 0) BuildRows(mission.Objectives);

        for (int i = 0; i < rows.Count; i++)
        {
            MissionObjective o = shown[i];
            ObjectiveState state = CantBeDone(o) ? ObjectiveState.Failed : o.State;
            rows[i].Show(o.displayName, ProgressOf(o), state);
        }

        ShowExtraction();
    }

    void BuildRows(IReadOnlyList<MissionObjective> objectives)
    {
        foreach (MissionObjective o in objectives)
            if (o.prerequisite == null) AddRow(o, 0, objectives);

        if (shown.Count != objectives.Count)
            Debug.LogWarning($"{name}: an objective's prerequisite isn't in the mission list, so it can't be shown or unlocked.");

        extractionRow = Instantiate(rowPrefab, transform);
    }

    // The objective, then everything it unlocks one step further in.
    void AddRow(MissionObjective o, int depth, IReadOnlyList<MissionObjective> objectives)
    {
        ObjectiveRow row = Instantiate(rowPrefab, transform);
        row.Indent(depth * indent);
        rows.Add(row);
        shown.Add(o);

        foreach (MissionObjective next in objectives)
            if (next.prerequisite == o) AddRow(next, depth + 1, objectives);
    }

    void ShowExtraction()
    {
        string title = pad.State switch
        {
            PadState.Idle        => "CALL EXTRACTION",
            PadState.Malfunction => "PAD CHARGING",
            PadState.Ready       => "GET ON THE PAD",
            PadState.Teleporting => "EXTRACTING",
            _                    => "REACH EXTRACTION"
        };

        extractionRow.Show(title, pad.Timer > 0f ? Clock(pad.Timer) : "",
            pad.State == PadState.Locked ? ObjectiveState.Locked : ObjectiveState.Active);
    }

    // Locked behind something that failed stays Locked for the whole mission.
    // For the player that's failed too, not "later".
    bool CantBeDone(MissionObjective o)
    {
        if (o.State == ObjectiveState.Failed) return true;
        return o.State == ObjectiveState.Locked && CantBeDone(o.prerequisite);
    }

    string ProgressOf(MissionObjective o)
    {
        if (o.IsResolved || o.State == ObjectiveState.Locked) return "";

        bool active = o.State == ObjectiveState.Active;

        // an outpost that stood down keeps its kills, so keep showing them
        string text = active || o.Progress > 0f ? o.ProgressText : "";

        if (active && o.timeLimit > 0f) text += "  " + Clock(o.TimeLeft);
        return text;
    }

    static string Clock(float time)
    {
        int seconds = Mathf.CeilToInt(time);
        return $"{seconds / 60}:{seconds % 60:00}";
    }
}