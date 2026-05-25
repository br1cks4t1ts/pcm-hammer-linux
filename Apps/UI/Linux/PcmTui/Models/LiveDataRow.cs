namespace PcmTui.Models;

public class LiveDataRow
{
    public string Name    { get; set; } = string.Empty;
    public string Value   { get; set; } = "--";
    public string Units   { get; set; } = string.Empty;
    public bool   Alert   { get; set; }
}
