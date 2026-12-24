using Milvonion.Application.Interfaces;
using Milvonion.Application.Utils.Extensions;
using Milvonion.Application.Utils.PermissionManager;
using Milvonion.Domain;

namespace Milvonion.Infrastructure.Services;

/// <summary>
/// Default implementation of <see cref="IPrivilegeGuard"/>. Fails closed: a caller without a user id holds nothing. The only
/// exception is the development seed, which creates the first users and roles before anyone can sign in; it is recognized by
/// the missing caller together with <see cref="MilvonionExtensions.AreDeveloperToolsEnabled()"/>, never true in a deployment.
/// </summary>
/// <param name="currentUser"></param>
/// <param name="userRoleRelationRepository"></param>
/// <param name="rolePermissionRelationRepository"></param>
public class PrivilegeGuard(ICurrentUser currentUser,
                            IMilvonionRepositoryBase<UserRoleRelation> userRoleRelationRepository,
                            IMilvonionRepositoryBase<RolePermissionRelation> rolePermissionRelationRepository) : IPrivilegeGuard
{
    private readonly ICurrentUser _currentUser = currentUser;
    private readonly IMilvonionRepositoryBase<UserRoleRelation> _userRoleRelationRepository = userRoleRelationRepository;
    private readonly IMilvonionRepositoryBase<RolePermissionRelation> _rolePermissionRelationRepository = rolePermissionRelationRepository;

    private CallerPrivileges _caller;

    /// <inheritdoc/>
    public async Task<bool> IsSuperAdminAsync(CancellationToken cancellationToken = default)
        => (await GetCallerAsync(cancellationToken)).IsSuperAdmin;

    /// <inheritdoc/>
    public async Task<bool> CanGrantPermissionsAsync(IEnumerable<int> permissionIds, CancellationToken cancellationToken = default)
    {
        var caller = await GetCallerAsync(cancellationToken);

        return caller.IsSuperAdmin || (permissionIds ?? []).All(caller.PermissionIds.Contains);
    }

    /// <inheritdoc/>
    public async Task<bool> CanManageRolesAsync(IEnumerable<int> roleIds, CancellationToken cancellationToken = default)
    {
        if (await IsSuperAdminAsync(cancellationToken))
            return true;

        var distinctRoleIds = (roleIds ?? []).Distinct().ToList();

        if (distinctRoleIds.Count == 0)
            return true;

        var permissions = await _rolePermissionRelationRepository.GetAllAsync(rp => distinctRoleIds.Contains(rp.RoleId),
                                                                              projection: rp => new RolePermissionRelation { PermissionId = rp.PermissionId },
                                                                              cancellationToken: cancellationToken);

        return await CanGrantPermissionsAsync(permissions.Select(rp => rp.PermissionId), cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<bool> CanManageUserAsync(int userId, CancellationToken cancellationToken = default)
    {
        if (await IsSuperAdminAsync(cancellationToken))
            return true;

        return await CanManageRolesAsync(await GetRoleIdsAsync(userId, cancellationToken), cancellationToken);
    }

    /// <summary>
    /// Reads the caller's permissions once per scope (request).
    /// </summary>
    private async Task<CallerPrivileges> GetCallerAsync(CancellationToken cancellationToken)
    {
        if (_caller is not null)
            return _caller;

        var callerId = _currentUser.Id;

        if (callerId is null)
        {
            _caller = new CallerPrivileges(!_currentUser.IsAuthenticated && MilvonionExtensions.AreDeveloperToolsEnabled(), []);

            return _caller;
        }

        var roleIds = await GetRoleIdsAsync(callerId.Value, cancellationToken);

        var permissions = await _rolePermissionRelationRepository.GetAllAsync(rp => roleIds.Contains(rp.RoleId),
                                                                              projection: rp => new { rp.PermissionId, rp.Permission.Name, rp.Permission.PermissionGroup },
                                                                              cancellationToken: cancellationToken);

        var isSuperAdmin = permissions.Any(p => p.Name == nameof(PermissionCatalog.App.SuperAdmin) && p.PermissionGroup == nameof(PermissionCatalog.App));

        _caller = new CallerPrivileges(isSuperAdmin, [.. permissions.Select(p => p.PermissionId)]);

        return _caller;
    }

    private async Task<List<int>> GetRoleIdsAsync(int userId, CancellationToken cancellationToken)
    {
        var relations = await _userRoleRelationRepository.GetAllAsync(r => r.UserId == userId,
                                                                      projection: r => new UserRoleRelation { RoleId = r.RoleId },
                                                                      cancellationToken: cancellationToken);

        return [.. relations.Select(r => r.RoleId).Distinct()];
    }

    private sealed record CallerPrivileges(bool IsSuperAdmin, HashSet<int> PermissionIds);
}
