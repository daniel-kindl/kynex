using System.Threading;

namespace Kynex.Core.Training;

/// <summary>
/// The setting Timer alerts, held in memory for the cues, which read it at the moment of a cue and cannot wait for the store.
/// The host loads it at the start and Settings sets it. A thread may read it while another sets it.
/// </summary>
public sealed class TimerAlertPreference
{
    private int _mode = (int)TimerAlertMode.SoundAndVibration;

    /// <summary>Gets or sets the setting. An undefined value is ignored.</summary>
    public TimerAlertMode Mode
    {
        get => (TimerAlertMode)Volatile.Read(ref _mode);
        set
        {
            if (System.Enum.IsDefined(value))
            {
                Volatile.Write(ref _mode, (int)value);
            }
        }
    }
}
