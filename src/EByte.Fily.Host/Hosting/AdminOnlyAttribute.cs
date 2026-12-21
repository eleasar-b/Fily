using EByte.Fily.Contracts.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace EByte.Fily.Host.Hosting;

/// <summary>Lets only administrators call a controller or action; everyone else gets 403.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
internal sealed class AdminOnlyAttribute : Attribute, IAuthorizationFilter
{
    /// <summary>Answers 403 when the signed-in person is not an administrator.</summary>
    /// <param name="context">The authorization filter context.</param>
    public void OnAuthorization(AuthorizationFilterContext context)
    {
        if (!context.HttpContext.GetUserAccount().IsAdmin)
        {
            context.Result = new StatusCodeResult(StatusCodes.Status403Forbidden);
        }
    }
}
