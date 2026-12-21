using UnityEngine;
using UnityEngine.InputSystem;

// Scruffy on-screen readout of everything the mission systems are doing.
//
// OnGUI on purpose: no Canvas, no prefab, no wiring, and it gets deleted
// before submission. It allocates every frame and nobody cares. Do not copy
// this pattern for real UI.
//
// F2 toggles it.
public class MissionDebugOverlay : MonoBehaviour
{
    [SerializeField] bool show = true;
    [SerializeField] PlayerInteractor interactor;
    [SerializeField] ExtractionPad pad;
    [SerializeField] EnemySpawnService spawner;

    GUIStyle style;

    void Update()
    {
        if (Keyboard.current != null && Keyboard.current.f2Key.wasPressedThisFrame)
            show = !show;
    }

    void OnGUI()
    {
        if (!show) return;

        MissionManager m = MissionManager.Instance;
        if (m == null) return;

        if (style == null)
            style = new GUIStyle(GUI.skin.label) { fontSize = 13, richText = true };

        int lines = 8 + m.ObjectivesTotal;
        GUILayout.BeginArea(new Rect(10, 10, 520, 30 + lines * 18), GUI.skin.box);

        GUILayout.Label($"<b>MISSION</b>   {(m.IsRunning ? "running" : "ended")}" +
                        $"   clock {Format(m.TimeLeft)}" +
                        $"   extraction {(m.ExtractionOpen ? "OPEN" : "locked")}", style);

        AlertState a = AlertState.Instance;
        if (a != null)
            GUILayout.Label($"ALERT  {a.Tier}   {a.TimeSinceActivity:0}s since activity", style);

        if (spawner != null && m.Player != null)
            GUILayout.Label($"ENEMIES  {spawner.AliveCount} alive   {spawner.DirectorAliveCount} from director" +
                            $"   cost near you {spawner.CountedCost(m.Player.position, 40f)}", style);
        
        AIDirector d = AIDirector.Instance;
        if (d != null)
            GUILayout.Label($"DIRECTOR  {d.State,-8} intensity {d.Intensity:0.00}   cost {d.CountedCost}/{d.Budget:0}", style);

        string prompt = interactor != null ? interactor.CurrentPrompt : null;
        GUILayout.Label(prompt != null ? $"[E]  {prompt}" : "<i>(nothing in range)</i>", style);

        GUILayout.Space(6);

        foreach (MissionObjective o in m.Objectives)
        {
            GUILayout.Label(Describe(o), style);
        }

        if (pad != null)
        {
            GUILayout.Space(4);
            GUILayout.Label($"{"EXTRACTION PAD",-22} {pad.State,-12} t-{pad.Timer:0.0}", style);
        }

        GUILayout.EndArea();
    }

    static string Describe(MissionObjective o)
    {
        string line = $"{o.displayName,-22} {o.State,-10} {o.Progress * 100f,3:0}%";

        if (o.State == ObjectiveState.Active && o.timeLimit > 0f)
            line += $"   t-{o.TimeLeft:0.0}";

        // Hold-specific extras, so the three phases of being away are visible.
        if (o is HoldZone h && o.State == ObjectiveState.Active)
            line += h.PlayerInside ? "   IN" : (h.Draining ? "   DRAINING" : "   grace");

        // A raw percentage is useless for a count.
        if (o is Eliminate e)
            line += $"   {e.Killed}/{e.killsRequired}";

        if (o is RestorePowerObjective p)
            line += $"   {p.On}/{p.Total}";

        if (o.alarmOnEnter && o.AlarmCountdown >= 0f)
            line += $"   ALARM {o.AlarmCountdown:0.0}";

        return line;
    }

    static string Format(float seconds)
    {
        int t = Mathf.Max(0, Mathf.FloorToInt(seconds));
        return $"{t / 60:00}:{t % 60:00}";
    }
}