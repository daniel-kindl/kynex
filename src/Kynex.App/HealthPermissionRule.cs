using System.Collections.Generic;
using System.Linq;

namespace Kynex.App;

/// <summary>
/// Decides before a request whether Android shows the Health Connect permission request (issue #72). Android shows no
/// request for a permission that the user denied twice, and it then gives no rationale for it. Before the first request,
/// Android also gives no rationale, so the decision needs to know that Kynex asked before. After a request, a missing
/// rationale is the result of the deny that the user just gave, so the answer after a request is never
/// <see cref="HealthPermissionAnswer.NoPrompt"/>. Thus a denied request never opens another screen.
/// </summary>
public static class HealthPermissionRule
{
    /// <summary>Decides whether Android shows the request.</summary>
    /// <param name="askedBefore">A value indicating whether Kynex asked for the permissions before on this install.</param>
    /// <param name="permissions">The permissions of the sync, before the request.</param>
    /// <returns>
    /// False when Kynex asked before, a permission is missing, and Android gives no rationale for each missing permission.
    /// Then only the Health Connect settings can allow them. True in each other case.
    /// </returns>
    public static bool ShowsRequest(bool askedBefore, IReadOnlyCollection<HealthPermissionState> permissions)
    {
        HealthPermissionState[] missing = [.. permissions.Where(static permission => !permission.Granted)];
        return !askedBefore || missing.Length == 0 || missing.Any(static permission => permission.Rationale);
    }

    /// <summary>Reads the answer after a request that Android showed.</summary>
    /// <param name="permissions">The permissions of the sync, after the request.</param>
    /// <returns><see cref="HealthPermissionAnswer.Granted"/> or <see cref="HealthPermissionAnswer.Denied"/>.</returns>
    public static HealthPermissionAnswer AnswerAfterRequest(IReadOnlyCollection<HealthPermissionState> permissions)
    {
        return permissions.All(static permission => permission.Granted) ? HealthPermissionAnswer.Granted : HealthPermissionAnswer.Denied;
    }
}
