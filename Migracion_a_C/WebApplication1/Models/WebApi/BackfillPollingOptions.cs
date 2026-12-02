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

    /// <summary>
    /// Upper bound of windows processed per run. When the backlog is larger the run
    /// processes this many, persists the cursor and reports "catch_up_pendiente";
    /// the next run continues from there (gradual history import).
    /// </summary>
    public int MaxWindowsPerRun { get; set; } = 31;

    /// <summary>
    /// Window size used to catch up a backlog (bootstrap or long gaps). Steady
    /// state keeps WindowMinutes. A large window is cheap: each one is paginated.
    /// </summary>
    public int CatchUpWindowMinutes { get; set; } = 1440;

    /// <summary>Delay before the next scheduled run while a backlog is pending.</summary>
    public int CatchUpIntervalSeconds { get; set; } = 60;

    /// <summary>
    /// AcsEventCond.major / minor. Several Hikvision firmwares reject the search
    /// without them (400 MessageParametersLack "major"). 5 is the access-event
    /// category (fingerprint, face and card verifications); minor 0 means all.
    /// </summary>
    public int AcsEventMajor { get; set; } = 5;
    public int AcsEventMinor { get; set; } = 0;
}
