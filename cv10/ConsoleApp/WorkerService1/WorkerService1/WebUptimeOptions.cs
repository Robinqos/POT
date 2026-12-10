namespace WebUptimeWorker;

public class WebUptimeOptions
{
    public const string SectionName = "WebUptime";

    public List<string> Urls { get; set; } = new();
    public int IntervalSeconds { get; set; } = 10;
}
