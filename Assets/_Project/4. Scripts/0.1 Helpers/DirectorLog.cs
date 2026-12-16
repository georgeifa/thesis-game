using System.Globalization;
using System.IO;
using UnityEngine;

// Writes one CSV per run: a sample every second, plus a row whenever
// something happens. This is how the Director gets tuned from evidence
// instead of from memory, and where the Results chapter's intensity graph
// comes from.
//
// Alert and Director state changes are noticed by polling, so neither of
// those scripts needs to know this exists. Things only the caller knows
// about (a spawn, a withdrawal, a soldier lost) come in through Event().
public class DirectorLog : MonoBehaviour
{
    public static DirectorLog Instance { get; private set; }

    [SerializeField] EnemySpawnService spawner;
    [SerializeField] float sampleInterval = 1f;
    [Tooltip("Off = no file at all.")]
    [SerializeField] bool writeLog = true;

    StreamWriter writer;
    float nextSample;

    AlertTier lastTier;
    AIDirector.DirectorState lastState;

    public string FilePath { get; private set; }

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        if (!writeLog) return;

        string folder = Path.Combine(Application.persistentDataPath, "DirectorLogs");
        Directory.CreateDirectory(folder);

        FilePath = Path.Combine(folder, $"run_{System.DateTime.Now:yyyy-MM-dd_HH-mm-ss}.csv");

        writer = new StreamWriter(FilePath);
        writer.AutoFlush = true;   // one line a second - cheap, and nothing lost if play mode stops
        writer.WriteLine("time,alert,intensity,director,cost,budget,alive,director_alive,event");

        lastTier = AlertState.Current;
        if (AIDirector.Instance != null) lastState = AIDirector.Instance.State;

        Debug.Log($"[DirectorLog] writing to {FilePath}");
    }

    void Update()
    {
        if (writer == null) return;

        AlertTier tier = AlertState.Current;
        if (tier != lastTier)
        {
            Row($"alert {lastTier}->{tier}");
            lastTier = tier;
        }

        AIDirector d = AIDirector.Instance;
        if (d != null && d.State != lastState)
        {
            Row($"director {lastState}->{d.State}");
            lastState = d.State;
        }

        if (Time.timeSinceLevelLoad >= nextSample)
        {
            nextSample = Time.timeSinceLevelLoad + sampleInterval;
            Row("");
        }
    }

    // Static and null-safe like the other reporters - one line at the call
    // site, and nothing breaks if there's no logger in the scene.
    public static void Event(string what)
    {
        if (Instance != null) Instance.Row(what);
    }

    void Row(string evt)
    {
        if (writer == null) return;

        AIDirector d = AIDirector.Instance;

        // InvariantCulture, or a machine set to a comma-decimal language
        // writes 0,50 and breaks every column after it.
        writer.WriteLine(string.Format(CultureInfo.InvariantCulture,
            "{0:0.0},{1},{2:0.00},{3},{4},{5:0.0},{6},{7},{8}",
            Time.timeSinceLevelLoad,
            AlertState.Current,
            d != null ? d.Intensity : 0f,
            d != null ? d.State.ToString() : "-",
            d != null ? d.CountedCost : 0,
            d != null ? d.Budget : 0f,
            spawner != null ? spawner.AliveCount : 0,
            spawner != null ? spawner.DirectorAliveCount : 0,
            evt));
    }

    void OnDestroy()
    {
        if (writer != null)
        {
            writer.Close();
            writer = null;
        }

        if (Instance == this) Instance = null;
    }
}