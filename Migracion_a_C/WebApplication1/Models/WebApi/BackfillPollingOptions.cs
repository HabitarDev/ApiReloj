namespace Models.WebApi;

public class BackfillPollingOptions
{
    public const string SectionName = "BackfillPolling";

    public int WorkerIntervalMinutes { get; set; } = 30;
    public int WindowMinutes { get; set; } = 30;
    public int MaxResultsPerPage { get; set; } = 30;
    public int HttpTimeoutSeconds { get; set; } = 30;
    public bool RunOnStartup { get; set; } = true;

    public DateTimeOffset BootstrapStartUtc { get; set; } =
        new(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public int MaxWindowsPerRun { get; set; } = 5000;

    /// <summary>
    /// AcsEventCond.major / minor. Several Hikvision firmwares reject the search
    /// without them (400 MessageParametersLack "major"). 5 is the access-event
    /// category (fingerprint, face and card verifications); minor 0 means all.
    /// </summary>
    public int AcsEventMajor { get; set; } = 5;
    public int AcsEventMinor { get; set; } = 0;
}
