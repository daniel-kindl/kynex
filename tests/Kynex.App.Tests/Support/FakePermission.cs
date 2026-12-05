using System.Threading.Tasks;

namespace Kynex.App.Tests.Support;

/// <summary>Counts the permission requests. The test sets the result on the fake source.</summary>
internal sealed class FakePermission : IBluetoothAccess
{
    public int Requests { get; private set; }

    /// <summary>Gets or sets what the user answers, for example a grant that makes the source available.</summary>
    public System.Action? Answer { get; set; }

    public Task RequestAsync()
    {
        Requests++;
        Answer?.Invoke();
        return Task.CompletedTask;
    }
}
