using Asp.Versioning;
using Microsoft.AspNetCore.Mvc;
using Milvasoft.Components.Rest.MilvaResponse;
using Milvasoft.DataAccess.EfCore.Utils.LookupModels;
using Milvonion.Application.Dtos;
using Milvonion.Application.Interfaces;
using Milvonion.Application.Utils.Attributes;
using Milvonion.Application.Utils.Constants;
using Milvonion.Application.Utils.Extensions;
using Milvonion.Application.Utils.PermissionManager;
using Milvonion.Domain.Enums;

namespace Milvonion.Api.Controllers;

/// <summary>
/// Endpoints for lookup.
/// </summary>
/// <param name="lookupService"></param>
[ApiController]
[Route(GlobalConstant.FullRoute)]
[ApiVersion(GlobalConstant.CurrentApiVersion)]
[ApiExplorerSettings(GroupName = "v1.0")]
[UserTypeAuth(UserType.Manager | UserType.AppUser)]
public class LookupsController(ILookupService lookupService) : ControllerBase
{
    /// <summary>
    /// Permissions that may read the lookup of each entity (any one of them is enough). An entity that is not listed can be
    /// read only by a super admin: add it here together with <c>AllowedEntityNamesForLookup</c> of the appsettings.
    /// </summary>
    private static readonly Dictionary<string, string[]> _lookupEntityPermissions = new(StringComparer.Ordinal)
    {
        ["User"] = [PermissionCatalog.UserManagement.List, PermissionCatalog.UserManagement.Detail, PermissionCatalog.UserManagement.Create, PermissionCatalog.UserManagement.Update],
        ["Role"] = [PermissionCatalog.RoleManagement.List, PermissionCatalog.RoleManagement.Detail, PermissionCatalog.RoleManagement.Create, PermissionCatalog.RoleManagement.Update],
    };

    private readonly ILookupService _lookupService = lookupService;

    /// <summary>
    /// It is a dynamic endpoint that client applications can use to fetch data into comboboxes. Please review the documentation for usage information.
    /// Every requested entity needs one of its own management permissions.
    /// </summary>
    /// <param name="request"></param>
    /// <returns></returns>
    [HttpPatch]
    [Auth]
    public async Task<ListResponse<object>> GetLookupsAsync(LookupRequest request)
    {
        if (!CanReadLookups(request))
            HttpContext.Response.ThrowWithForbidden();

        var lookups = await _lookupService.GetLookupsAsync(request);

        return ListResponse<object>.Success(lookups);
    }

    /// <summary>
    /// Get enum lookups.
    /// </summary>
    /// <param name="enumName"></param>
    /// <returns></returns>
    [HttpGet("enum")]
    public ListResponse<EnumLookupModel> GetEnumLookups(string enumName)
    {
        var response = _lookupService.GetEnumLookups(enumName);

        return response;
    }

    private bool CanReadLookups(LookupRequest request)
    {
        var permissions = HttpContext.GetCurrentUserPermissions().ToHashSet();

        if (permissions.Contains(PermissionCatalog.App.SuperAdmin))
            return true;

        return (request.Parameters ?? []).All(parameter => _lookupEntityPermissions.TryGetValue(parameter.EntityName ?? string.Empty, out var allowed) && allowed.Any(permissions.Contains));
    }
}
