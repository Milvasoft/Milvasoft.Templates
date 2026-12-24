using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Milvonion.Application.Utils.Extensions;

namespace Milvonion.Api.Utils;

/// <summary>
/// Closes the developer tooling (database reset, seed and init, export and import) everywhere except on a developer's
/// machine: the endpoint answers 404 unless <see cref="MilvonionExtensions.AreDeveloperToolsEnabled()"/>. Fails closed: a
/// deployed image runs in the Production host environment, so a missing or misspelled MILVA_ENV cannot open these endpoints.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false)]
public sealed class DeveloperToolsOnlyAttribute : Attribute, IResourceFilter
{
    /// <inheritdoc/>
    public void OnResourceExecuting(ResourceExecutingContext context)
    {
        if (!MilvonionExtensions.AreDeveloperToolsEnabled())
            context.Result = new NotFoundResult();
    }

    /// <inheritdoc/>
    public void OnResourceExecuted(ResourceExecutedContext context)
    {
    }
}
