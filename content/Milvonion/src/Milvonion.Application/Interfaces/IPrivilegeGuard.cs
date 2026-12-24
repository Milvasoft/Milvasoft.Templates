namespace Milvonion.Application.Interfaces;

/// <summary>
/// Stops privilege escalation through the user and role management handlers: a caller can hand out or manage only what
/// they hold themselves, so only a super admin can give, edit or take away the super admin role and permission. The
/// caller's permissions are read from the database (their current roles), not from the token.
/// </summary>
public interface IPrivilegeGuard
{
    /// <summary>
    /// True when the caller holds the super admin permission.
    /// </summary>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task<bool> IsSuperAdminAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// True when the caller holds every given permission.
    /// </summary>
    /// <param name="permissionIds"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task<bool> CanGrantPermissionsAsync(IEnumerable<int> permissionIds, CancellationToken cancellationToken = default);

    /// <summary>
    /// True when the caller holds every permission the given roles carry: required to assign, edit or delete a role.
    /// </summary>
    /// <param name="roleIds"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task<bool> CanManageRolesAsync(IEnumerable<int> roleIds, CancellationToken cancellationToken = default);

    /// <summary>
    /// True when the caller holds every permission the given user has through their roles: required to edit, lock or delete
    /// the user. A user that does not exist has no permissions.
    /// </summary>
    /// <param name="userId"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task<bool> CanManageUserAsync(int userId, CancellationToken cancellationToken = default);
}
