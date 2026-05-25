using PcmHacking;
using PcmTui.Models;

namespace PcmTui.Services;

/// <summary>
/// Runs the PCM logging session on a background thread and raises an event
/// each time a new row of data arrives.
/// </summary>
public class LiveDataService : IDisposable
{
    public event Action<List<LiveDataRow>>? DataReceived;
    public event Action<string>?            StatusChanged;

    private readonly Vehicle     vehicle;
    private readonly bool        mock;
    private CancellationTokenSource cts = new();
    private Task?                loggingTask;
    private double               hz;
    private DateTime             lastTick = DateTime.UtcNow;

    // Current values exposed for RAM write context
    public double CurrentRpm  { get; private set; }
    public double CurrentLoad { get; private set; }

    private static readonly string[] ParameterIds =
    [
        "EngineSpeed", "ThrottlePosition", "MAPSensor", "MAFSensor",
        "IATSensor", "ECTSensor", "EngineLoad", "IgnitionTiming",
        "KnockRetardDegrees", "ShortTermFTLeftBank", "LongTermFTLeftBank",
        "ShortTermFTRightBank", "LongTermFTRightBank",
        "O2LeftUpstream", "O2RightUpstream",
        "VehicleSpeedSensor", "FuelingMode", "InjectorPWMLeftBankAverage",
    ];

    public LiveDataService(Vehicle vehicle, bool mock)
    {
        this.vehicle = vehicle;
        this.mock    = mock;
    }

    public void Start()
    {
        cts = new CancellationTokenSource();
        loggingTask = mock ? RunMockLoop(cts.Token) : RunLiveLoop(cts.Token);
    }

    public void Stop()
    {
        cts.Cancel();
        loggingTask?.Wait(2000);
    }

    public double Hz => hz;

    // ── Live PCM loop ─────────────────────────────────────────────────────

    private async Task RunLiveLoop(CancellationToken ct)
    {
        try
        {
            string paramsDir = Path.Combine(AppContext.BaseDirectory, "Parameters");
            var db = new ParameterDatabase(paramsDir);
            db.LoadDatabase();

            var osidResponse = await vehicle.QueryOperatingSystemId(ct);
            uint osid = osidResponse.Status == ResponseStatus.Success ? osidResponse.Value : 0;

            var profile = BuildProfile(db, osid);
            var canLogger = new CanLogger(db, new NullLogger());
            var logger = vehicle.CreateLogger(osid, canLogger, profile.Columns, new NullLogger());

            if (!await logger.StartLogging())
            {
                StatusChanged?.Invoke("Failed to start logging");
                return;
            }

            StatusChanged?.Invoke($"Logging  OSID:{osid:X8}");

            while (!ct.IsCancellationRequested)
            {
                var row = await logger.GetNextRow();
                if (row != null)
                {
                    var values = row.ToList();
                    UpdateHz();
                    var display = BuildDisplayRows(profile.Columns.ToList(), values);
                    DataReceived?.Invoke(display);
                }
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { StatusChanged?.Invoke($"Error: {ex.Message}"); }
    }

    // ── Mock loop — generates realistic oscillating values ────────────────

    private async Task RunMockLoop(CancellationToken ct)
    {
        StatusChanged?.Invoke("Mock mode  P01  OSID:0x00BC6D4E");
        var rng   = new Random(42);
        double t  = 0;
        double rpm = 850;

        while (!ct.IsCancellationRequested)
        {
            await Task.Delay(100, ct).ContinueWith(_ => { });

            t    += 0.1;
            rpm   = 850 + Math.Sin(t * 0.3) * 200 + rng.NextDouble() * 30;
            double tps  = Math.Max(0, Math.Sin(t * 0.2) * 15 + rng.NextDouble() * 2);
            double map  = 30 + tps * 0.8 + Math.Sin(t * 0.4) * 5;
            double maf  = 3 + tps * 0.4 + rng.NextDouble() * 0.3;
            double iat  = 35 + Math.Sin(t * 0.05) * 3;
            double ect  = 89 + Math.Sin(t * 0.02) * 1;
            double load = map / 105.0 * 100;
            double ign  = 24 + Math.Sin(t * 0.5) * 2;
            double knk  = rng.NextDouble() < 0.02 ? rng.NextDouble() * 3 : 0;
            double stftL = (rng.NextDouble() - 0.5) * 4;
            double ltftL = -0.8 + Math.Sin(t * 0.01) * 0.5;
            double stftR = (rng.NextDouble() - 0.5) * 4;
            double ltftR = -0.6 + Math.Sin(t * 0.01) * 0.4;
            double o2L  = 0.45 + Math.Sin(t * 2) * 0.35 + rng.NextDouble() * 0.05;
            double o2R  = 0.45 + Math.Sin(t * 2 + 0.3) * 0.35 + rng.NextDouble() * 0.05;
            double vss  = 0;
            double mode = tps > 5 ? 1 : 0;
            double ipw  = 2.1 + tps * 0.05;

            CurrentRpm  = rpm;
            CurrentLoad = map;

            UpdateHz();

            var rows = new List<LiveDataRow>
            {
                Row("Engine Speed",        $"{rpm:0}",      "RPM",  false),
                Row("Throttle Position",   $"{tps:0.0}",    "%",    false),
                Row("MAP Sensor",          $"{map:0.0}",    "kPa",  false),
                Row("MAF Sensor",          $"{maf:0.00}",   "g/s",  false),
                Row("IAT Sensor",          $"{iat:0.0}",    "°C",   false),
                Row("ECT Sensor",          $"{ect:0.0}",    "°C",   false),
                Row("Engine Load",         $"{load:0.0}",   "%",    false),
                Row("Ignition Timing",     $"{ign:0.0}",    "°",    false),
                Row("Knock Retard",        $"{knk:0.0}",    "°",    knk > 1),
                Row("STFT Left",           $"{stftL:+0.0;-0.0}", "%", Math.Abs(stftL) > 5),
                Row("LTFT Left",           $"{ltftL:+0.0;-0.0}", "%", Math.Abs(ltftL) > 5),
                Row("STFT Right",          $"{stftR:+0.0;-0.0}", "%", Math.Abs(stftR) > 5),
                Row("LTFT Right",          $"{ltftR:+0.0;-0.0}", "%", Math.Abs(ltftR) > 5),
                Row("O2 Left",             $"{o2L:0.000}",  "V",    false),
                Row("O2 Right",            $"{o2R:0.000}",  "V",    false),
                Row("VSS",                 $"{vss:0.0}",    "mph",  false),
                Row("Fueling Mode",        mode > 0 ? "PE" : "CL", "", false),
                Row("INJ PW Left",         $"{ipw:0.00}",   "ms",   false),
            };

            DataReceived?.Invoke(rows);
        }
    }

    // ── Helpers ───────────────────────────────────────────────────────────

    private void UpdateHz()
    {
        var now    = DateTime.UtcNow;
        double elapsed = (now - lastTick).TotalSeconds;
        if (elapsed > 0) hz = 0.9 * hz + 0.1 * (1.0 / elapsed);
        lastTick = now;
    }

    private static LiveDataRow Row(string name, string value, string units, bool alert) =>
        new() { Name = name, Value = value, Units = units, Alert = alert };

    private static LogProfile BuildProfile(ParameterDatabase db, uint osid)
    {
        var profile = new LogProfile();
        foreach (string id in ParameterIds)
        {
            if (!db.TryGetParameter<PidParameter>(id, out var param)) continue;
            var conv = param.Conversions.FirstOrDefault();
            if (conv == null || !param.IsSupported(osid)) continue;
            profile.AddColumn(new LogColumn(param, conv, false));
        }
        return profile;
    }

    private static List<LiveDataRow> BuildDisplayRows(List<LogColumn> columns, List<string> values)
    {
        var rows = new List<LiveDataRow>();
        for (int i = 0; i < Math.Min(columns.Count, values.Count); i++)
        {
            rows.Add(new LiveDataRow
            {
                Name  = columns[i].Parameter.Name,
                Value = values[i],
                Units = columns[i].Conversion.Units,
            });
        }
        return rows;
    }

    public void Dispose() => Stop();
}

/// <summary>Discards all log output — used internally by LiveDataService.</summary>
file class NullLogger : ILogger
{
    public void AddUserMessage(string message) { }
    public void AddDebugMessage(string message) { }
    public void StatusUpdateActivity(string activity) { }
    public void StatusUpdateTimeRemaining(string remaining) { }
    public void StatusUpdatePercentDone(string percent) { }
    public void StatusUpdateRetryCount(string retries) { }
    public void StatusUpdateProgressBar(double completed, bool visible) { }
    public void StatusUpdateKbps(string kbps) { }
    public void StatusUpdateReset() { }
}
