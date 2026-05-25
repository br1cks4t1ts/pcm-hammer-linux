using PcmHacking;
using PcmTui.Models;
using PcmTui.Services;
using PcmTui.Views;
using Terminal.Gui;

// ── Args ──────────────────────────────────────────────────────────────────────

string port    = GetArg(args, "--port") ?? "/dev/ttyUSB0";
bool   mock    = args.Contains("--mock");
bool   verbose = args.Contains("--verbose");

// ── Connect ───────────────────────────────────────────────────────────────────

var consoleLogger = new TuiLogger();

Device device = mock
    ? LinuxDeviceFactory.CreateMockDevice(consoleLogger)
    : LinuxDeviceFactory.CreateSerialDevice(port, consoleLogger);

if (!await device.Initialize())
{
    Console.Error.WriteLine("Failed to initialize device.");
    return 1;
}

var protocol = new Protocol();
var notifier = new ToolPresentNotifier(device, protocol, consoleLogger);
var vehicle  = new Vehicle(device, protocol, consoleLogger, notifier, string.Empty);

if (!await vehicle.ResetConnection())
{
    Console.Error.WriteLine("Failed to connect to PCM.");
    return 1;
}

// ── TUI ───────────────────────────────────────────────────────────────────────

Application.Init();

var liveDataView = new LiveDataView();
var tuneView     = new TuneView();

string statusText = mock ? "● Mock" : $"● {port}";

var statusLabel = new Label
{
    Text  = $" {statusText}   0.0 Hz   F1 Help   Q Quit",
    X     = 0,
    Y     = Pos.AnchorEnd(1),
    Width = Dim.Fill(),
};

tuneView.CellChanged += (table, row, col, value) =>
{
    statusLabel.Text = $" {statusText}  RAM write: {table.Name}[{table.LoadAxis[row]}kPa,{table.RpmAxis[col]}rpm] = {value:0.00}   Q Quit";
    statusLabel.SetNeedsDisplay();
};

var window = new Window("PCM Hammer Linux")
{
    X      = 0,
    Y      = 0,
    Width  = Dim.Fill(),
    Height = Dim.Fill(),
};

window.Add(liveDataView, tuneView, statusLabel);
tuneView.LoadTables([TuneTable.DemoVe(), TuneTable.DemoSpark(), TuneTable.DemoAfr()]);

window.KeyDown += (e) =>
{
    if (e.KeyEvent.Key == Key.q || e.KeyEvent.Key == Key.Q)
    {
        Application.RequestStop();
        e.Handled = true;
    }
};

// Start live data service
var liveService = new LiveDataService(vehicle, mock);

liveService.StatusChanged += status =>
    Application.MainLoop.Invoke(() =>
    {
        statusLabel.Text = $" {status}   {liveService.Hz:0.0} Hz   F1 Help   Q Quit";
        statusLabel.SetNeedsDisplay();
    });

liveService.DataReceived += data =>
    Application.MainLoop.Invoke(() =>
    {
        liveDataView.Update(data);
        statusLabel.Text = $" {statusText}   {liveService.Hz:0.0} Hz   F1 Help   Q Quit";
        statusLabel.SetNeedsDisplay();
    });

liveService.Start();

Application.Run(window);
Application.Shutdown();

liveService.Stop();
liveService.Dispose();

return 0;

// ── Helpers ───────────────────────────────────────────────────────────────────

static string? GetArg(string[] args, string name)
{
    int i = Array.IndexOf(args, name);
    return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
}

// ── TuiLogger — discards noise during TUI operation ──────────────────────────

class TuiLogger : ILogger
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
