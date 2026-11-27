namespace SaigonBite.Core.Accounts;

using SaigonBite.Core.Domain;
using SaigonBite.Core.Shared;

/// <summary>FR3 / NFR4: role checks happen in the business layer, not only in the UI.</summary>
public sealed class AuthorizationService
{
    public void EnsureRole(Actor actor, params Role[] allowed)
    {
        if (!allowed.Contains(actor.Role))
            throw new BusinessRuleException("FR3", $"Role {actor.Role} is not allowed to perform this function (403).");
    }
}
