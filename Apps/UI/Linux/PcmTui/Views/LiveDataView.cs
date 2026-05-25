using Terminal.Gui;
using PcmTui.Models;

namespace PcmTui.Views;

public class LiveDataView : FrameView
{
    private readonly List<(Label name, Label value, Label units)> rows = [];

    private static readonly string[] RowNames =
    [
        "Engine Speed", "Throttle Pos", "MAP Sensor", "MAF Sensor",
        "IAT Sensor", "ECT Sensor", "Engine Load", "Ignition Timing",
        "Knock Retard", "STFT Left", "LTFT Left", "STFT Right", "LTFT Right",
        "O2 Left", "O2 Right", "VSS", "Fueling Mode", "INJ PW Left",
    ];

    public LiveDataView()
    {
        Title  = "Live Data";
        X      = 0;
        Y      = 0;
        Width  = Dim.Percent(30);
        Height = Dim.Fill(1);

        for (int i = 0; i < RowNames.Length; i++)
        {
            var nameLabel = new Label
            {
                Text  = RowNames[i],
                X     = 1,
                Y     = i,
                Width = 16,
            };

            var valueLabel = new Label
            {
                Text          = "--",
                X             = 17,
                Y             = i,
                Width         = 8,
                TextAlignment = TextAlignment.Right,
            };

            var unitsLabel = new Label
            {
                Text  = string.Empty,
                X     = 26,
                Y     = i,
                Width = 6,
            };

            Add(nameLabel, valueLabel, unitsLabel);
            rows.Add((nameLabel, valueLabel, unitsLabel));
        }
    }

    public void Update(List<LiveDataRow> data)
    {
        for (int i = 0; i < Math.Min(data.Count, rows.Count); i++)
        {
            var d = data[i];
            rows[i].value.Text = d.Value;
            rows[i].units.Text = d.Units;

            rows[i].value.ColorScheme = d.Alert
                ? Colors.ColorSchemes["Error"]
                : Colors.ColorSchemes["Base"];
        }

        SetNeedsDisplay();
    }
}
