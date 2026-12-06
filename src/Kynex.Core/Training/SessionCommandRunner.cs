using System;
using System.Threading;
using System.Threading.Tasks;

namespace Kynex.Core.Training;

/// <summary>
/// Runs a session command in one store transaction. <see cref="WorkoutSessionCommands"/> gives its runner to
/// <see cref="WorkoutCorrectionCommands"/>, so a correction counts in the same revision and raises the same event.
/// </summary>
/// <param name="operation">The operation name for the failure report.</param>
/// <param name="work">The command.</param>
/// <param name="cancellationToken">Cancels the command before it starts.</param>
/// <returns>The result.</returns>
internal delegate Task<SessionCommandResult> SessionCommandRunner(string operation, Func<IWorkoutSessionUnit, SessionCommandResult> work, CancellationToken cancellationToken);
