namespace Kynex.Core.Updates;

/// <summary>
/// What the app start did with a download that the user asked for and that no run of this process works on: the process
/// ended during the transfer, the device restarted, or the user stopped the app.
/// </summary>
public enum TransferRecovery
{
    /// <summary>Android keeps the job and runs it again later.</summary>
    JobPending = 0,

    /// <summary>No job was waiting, so Kynex scheduled the job again to resume the download.</summary>
    Rescheduled = 1,

    /// <summary>No job was waiting, and Android refused a new job. The user can tap Download.</summary>
    NotRescheduled = 2,

    /// <summary>The user stopped the app, for example in the Task Manager. Kynex removed the download as a cancel.</summary>
    StoppedByUser = 3,
}
