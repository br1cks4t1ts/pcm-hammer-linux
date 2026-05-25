using PcmHacking;
using PcmCli;

const string Usage = """
Usage: pcm-cli <command> [options]

Commands:
  log    Stream live data from the PCM to stdout as CSV
  read   Read the full PCM flash and save to a .bin file
  write  Write a .bin file to the PCM flash

Options:
  --port <path>      Serial port device (default: /dev/ttyUSB0)
  --output <file>    Output file path (read command)
  --input <file>     Input file path (write command)
  --profile <file>   Log profile XML (log command, optional)
  --verbose          Show debug output on stderr
  --confirm          Required for write command (safety interlock)
  --mock             Use simulated PCM instead of real hardware (for testing)

Examples:
  pcm-cli log --port /dev/ttyUSB0
  pcm-cli log --mock
  pcm-cli read --port /dev/ttyUSB0 --output backup.bin
  pcm-cli read --mock --output backup.bin
  pcm-cli write --port /dev/ttyUSB0 --input modified.bin --confirm
""";

// Parse arguments
string command   = args.Length > 0 ? args[0] : "--help";
string port      = GetArg(args, "--port") ?? "/dev/ttyUSB0";
string? output   = GetArg(args, "--output");
string? input    = GetArg(args, "--input");
string? profile  = GetArg(args, "--profile");
bool verbose     = args.Contains("--verbose");
bool confirm     = args.Contains("--confirm");
bool mock        = args.Contains("--mock");

if (command is "--help" or "-h" or "help")
{
    Console.WriteLine(Usage);
    return 0;
}

if (command is not ("log" or "read" or "write"))
{
    Console.Error.WriteLine($"Unknown command: {command}");
    Console.Error.WriteLine(Usage);
    return 1;
}

var logger = new ConsoleLogger(verbose);
var cts    = new CancellationTokenSource();

Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cts.Cancel();
    Console.Error.WriteLine("\nCancelled.");
};

// Connect to device
Device device = mock
    ? LinuxDeviceFactory.CreateMockDevice(logger)
    : LinuxDeviceFactory.CreateSerialDevice(port, logger);

logger.AddUserMessage(mock ? "Using mock PCM (no hardware required)." : $"Connecting on {port}...");

if (!await device.Initialize())
{
    Console.Error.WriteLine("Failed to initialize device. Check the port and adapter.");
    return 1;
}

logger.AddUserMessage($"Device: {device.GetDeviceType()}");

// Connect to vehicle
var protocol = new Protocol();
var notifier = new ToolPresentNotifier(device, protocol, logger);
var vehicle  = new Vehicle(device, protocol, logger, notifier, string.Empty);

logger.AddUserMessage("Connecting to PCM...");
if (!await vehicle.ResetConnection())
{
    Console.Error.WriteLine("Failed to connect to PCM.");
    return 1;
}

logger.AddUserMessage("Connected.");

return command switch
{
    "log"   => await RunLog(vehicle, logger, profile, cts.Token),
    "read"  => await RunRead(vehicle, logger, output, cts.Token),
    "write" => await RunWrite(vehicle, logger, input, confirm, cts.Token),
    _       => 1
};

// ── log ──────────────────────────────────────────────────────────────────────

static async Task<int> RunLog(Vehicle vehicle, ConsoleLogger logger, string? profileFile, CancellationToken ct)
{
    string paramsDir = Path.Combine(AppContext.BaseDirectory, "Parameters");
    var db = new ParameterDatabase(paramsDir);
    db.LoadDatabase();

    logger.AddUserMessage("Querying PCM operating system ID...");
    var osidResponse = await vehicle.QueryOperatingSystemId(ct);
    uint osid = osidResponse.Status == ResponseStatus.Success ? osidResponse.Value : 0;

    if (osid != 0)
        logger.AddUserMessage($"OSID: 0x{osid:X8}");
    else
        logger.AddUserMessage("Could not read OSID, using 0 (parameters marked 'all' will still work).");

    LogProfile logProfile = profileFile != null
        ? new LogProfileReader(db, osid, logger).Read(profileFile)
        : BuildDefaultProfile(db, osid, logger);

    if (logProfile.IsEmpty)
    {
        Console.Error.WriteLine("No parameters loaded. Check the Parameters directory or provide a --profile file.");
        return 1;
    }

    var canLogger = new CanLogger(db, logger);
    Logger log = vehicle.CreateLogger(osid, canLogger, logProfile.Columns, logger);

    logger.AddUserMessage("Starting logging session...");
    if (!await log.StartLogging())
    {
        Console.Error.WriteLine("Failed to start logging.");
        return 1;
    }

    // CSV header
    Console.WriteLine(string.Join(",", log.GetColumnNames().Select(EscapeCsv)));
    logger.AddUserMessage("Logging. Press Ctrl+C to stop.");

    while (!ct.IsCancellationRequested)
    {
        try
        {
            var row = await log.GetNextRow();
            if (row != null)
                Console.WriteLine(string.Join(",", row.Select(EscapeCsv)));
        }
        catch (OperationCanceledException) { break; }
        catch (Exception ex) { Console.Error.WriteLine($"[WARN] {ex.Message}"); }
    }

    return 0;
}

// ── read ─────────────────────────────────────────────────────────────────────

static async Task<int> RunRead(Vehicle vehicle, ConsoleLogger logger, string? outputFile, CancellationToken ct)
{
    if (outputFile == null)
    {
        Console.Error.WriteLine("--output <file> is required for the read command.");
        return 1;
    }

    var rm = new ReadManager(
        logger,
        vehicle,
        invoke:                     action => { action(); return Task.CompletedTask; },
        promptForFilePath:          () => Task.FromResult(outputFile),
        promptForOperatingSystemId: () =>
        {
            Console.Write("Enter OSID (hex): 0x");
            string? line = Console.ReadLine();
            return Task.FromResult(Convert.ToUInt32(line?.Trim() ?? "0", 16));
        },
        alert:          (msg, title) => { Console.Error.WriteLine($"[{title}] {msg}"); return Task.CompletedTask; },
        promptForYesNo: (msg, title) =>
        {
            Console.Write($"[{title}] {msg} (y/N): ");
            return Task.FromResult(Console.ReadLine()?.Trim().ToLower() == "y");
        },
        cancellationToken: ct);

    bool success = await rm.Read(outputFile);
    if (success) logger.AddUserMessage($"Saved to {outputFile}");
    return success ? 0 : 1;
}

// ── write ────────────────────────────────────────────────────────────────────

static async Task<int> RunWrite(Vehicle vehicle, ConsoleLogger logger, string? inputFile, bool confirm, CancellationToken ct)
{
    if (inputFile == null)
    {
        Console.Error.WriteLine("--input <file> is required for the write command.");
        return 1;
    }

    if (!File.Exists(inputFile))
    {
        Console.Error.WriteLine($"File not found: {inputFile}");
        return 1;
    }

    if (!confirm)
    {
        Console.Error.WriteLine("Writing to the PCM is destructive. Add --confirm to proceed.");
        Console.Error.WriteLine("Make sure you have a backup from 'pcm-cli read' first.");
        return 1;
    }

    var wm = new WriteManager(
        logger,
        vehicle,
        WriteType.Full,
        alert:          (msg, title) => { Console.Error.WriteLine($"[{title}] {msg}"); return Task.CompletedTask; },
        promptForYesNo: (msg, title) =>
        {
            Console.Write($"[{title}] {msg} (y/N): ");
            return Task.FromResult(Console.ReadLine()?.Trim().ToLower() == "y");
        },
        cancellationToken: ct);

    bool success = await wm.Write(inputFile);
    return success ? 0 : 1;
}

// ── helpers ──────────────────────────────────────────────────────────────────

static LogProfile BuildDefaultProfile(ParameterDatabase db, uint osid, ILogger logger)
{
    var profile = new LogProfile();

    string[] defaults =
    [
        "EngineSpeed",
        "ThrottlePosition",
        "MAPSensor",
        "MAFSensor",
        "IATSensor",
        "ECTSensor",
        "EngineLoad",
        "IgnitionTiming",
        "KnockRetardDegrees",
        "ShortTermFTLeftBank",
        "LongTermFTLeftBank",
        "ShortTermFTRightBank",
        "LongTermFTRightBank",
        "O2LeftUpstream",
        "O2RightUpstream",
        "VehicleSpeedSensor",
        "FuelingMode",
        "InjectorPWMLeftBankAverage",
    ];

    foreach (string id in defaults)
    {
        if (!db.TryGetParameter<PidParameter>(id, out var param))
        {
            logger.AddDebugMessage($"Parameter not found: {id}");
            continue;
        }

        Conversion? conversion = param.Conversions.FirstOrDefault();
        if (conversion == null)
        {
            logger.AddDebugMessage($"No conversion for: {id}");
            continue;
        }

        if (param.IsSupported(osid))
            profile.AddColumn(new LogColumn(param, conversion, false));
        else
            logger.AddDebugMessage($"Parameter not supported by this OSID: {id}");
    }

    logger.AddUserMessage($"Default profile: {profile.Columns.Count()} parameters.");
    return profile;
}

static string? GetArg(string[] args, string name)
{
    int i = Array.IndexOf(args, name);
    return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
}

static string EscapeCsv(string? value)
{
    if (value is null) return string.Empty;
    if (value.Contains(',') || value.Contains('"') || value.Contains('\n'))
        return $"\"{value.Replace("\"", "\"\"")}\"";
    return value;
}
