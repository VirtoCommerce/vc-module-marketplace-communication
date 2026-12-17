using System.Reflection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using VirtoCommerce.MarketplaceCommunicationModule.Core.Models;

namespace VirtoCommerce.MarketplaceCommunicationModule.Web.Filters;

/// <summary>
/// Returns 403 Forbidden with the error message when a marketplace communication API call is rejected
/// because the seller has no access to the message (<see cref="MessageAccessDeniedException"/>), instead of a 500.
/// Applies only to the controllers of this module.
/// </summary>
public class CommunicationApiExceptionFilter : IExceptionFilter
{
    private static readonly Assembly _moduleAssembly = typeof(CommunicationApiExceptionFilter).Assembly;

    public virtual void OnException(ExceptionContext context)
    {
        if (context.ExceptionHandled || !IsModuleController(context) || context.Exception is not MessageAccessDeniedException exception)
        {
            return;
        }

        context.Result = new ObjectResult(new { message = exception.Message })
        {
            StatusCode = StatusCodes.Status403Forbidden,
        };
        context.ExceptionHandled = true;
    }

    protected virtual bool IsModuleController(ExceptionContext context)
    {
        return context.ActionDescriptor is ControllerActionDescriptor descriptor && descriptor.ControllerTypeInfo.Assembly == _moduleAssembly;
    }
}
