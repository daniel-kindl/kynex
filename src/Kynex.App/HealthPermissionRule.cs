using System.Collections.Generic;
using System.Linq;

namespace Kynex.App;

/// <summary>
/// Decides before a request whether Android shows the Health Connect permission request (issue #72). A deny gives the
/// permission a rationale. A second deny removes the rationale, and Android then shows no more request for the permission.
/// A permission that the user never denied, for example after only a closed request, also has no rationale, but Android
/// still asks for it. So a missing permission with no rationale shows no request only when it had a rationale before.
/// After a request, a missing rationale is the result of the deny that the user just gave, so the answer after a request
/// is never <see cref="HealthPermissionAnswer.NoPrompt"/>. Thus a denied request never opens another screen.
/// </summary>
public static class HealthPermissionRule
{
    /// <summary>Decides whether Android shows the request.</summary>
    /// <param name="permissions">The permissions of the sync, before the request.</param>
    /// <returns>
    /// False when a permission is missing, and each missing permission had a rationale before and has none now. Then only
    /// the Health Connect settings can allow them. True in each other case.
    /// </returns>
    public static bool ShowsRequest(IReadOnlyCollection<HealthPermissionState> permissions)
    {
        HealthPermissionState[] missing = [.. permissions.Where(static permission => !permission.Granted)];
        return missing.Length == 0 || missing.Any(static permission => permission.Rationale || !permission.RationaleBefore);
    }

    /// <summary>Reads the answer after a request that Android showed.</summary>
    /// <param name="permissions">The permissions of the sync, after the request.</param>
    /// <returns><see cref="HealthPermissionAnswer.Granted"/> or <see cref="HealthPermissionAnswer.Denied"/>.</returns>
    public static HealthPermissionAnswer AnswerAfterRequest(IReadOnlyCollection<HealthPermissionState> permissions)
    {
        return permissions.All(static permission => permission.Granted) ? HealthPermissionAnswer.Granted : HealthPermissionAnswer.Denied;
    }
}
