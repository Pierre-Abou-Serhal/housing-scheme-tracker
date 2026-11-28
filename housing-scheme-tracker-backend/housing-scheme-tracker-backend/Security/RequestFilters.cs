using Common.Exceptions;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace housing_scheme_tracker_backend.Security;

/// <summary>
/// Refuses every endpoint except those marked <see cref="AllowWhilePasswordChangeRequiredAttribute"/>
/// while the user must replace a temporary password (FSD §4.6): <c>PASSWORD_CHANGE_REQUIRED</c>.
/// </summary>
public sealed class PasswordChangeRequiredFilter : IAsyncAuthorizationFilter
{
    public Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        Boolean allowed = context.ActionDescriptor.EndpointMetadata.OfType<AllowWhilePasswordChangeRequiredAttribute>().Any();

        if (!allowed
            && context.HttpContext.User.Identity?.IsAuthenticated == true
            && context.HttpContext.User.MustChangePasswordOf())
        {
            throw new PasswordChangeRequiredException();
        }

        return Task.CompletedTask;
    }
}

/// <summary>
/// Requires a valid <c>X-CSRF-Token</c> header on every POST, PUT, PATCH and DELETE (TSD §5.4), except
/// endpoints marked <c>[IgnoreAntiforgeryToken]</c> (sign-in and the operator API). Failures are
/// <c>403 CSRF_FAILED</c>.
/// </summary>
public sealed class CsrfFilter(IAntiforgery antiforgery) : IAsyncAuthorizationFilter
{
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        String method = context.HttpContext.Request.Method;
        if (HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method) || HttpMethods.IsTrace(method))
        {
            return;
        }

        if (context.ActionDescriptor.EndpointMetadata.OfType<IAntiforgeryPolicy>().LastOrDefault() is IgnoreAntiforgeryTokenAttribute)
        {
            return;
        }

        try
        {
            await antiforgery.ValidateRequestAsync(context.HttpContext);
        }
        catch (AntiforgeryValidationException)
        {
            throw new CsrfFailedException();
        }
    }
}
