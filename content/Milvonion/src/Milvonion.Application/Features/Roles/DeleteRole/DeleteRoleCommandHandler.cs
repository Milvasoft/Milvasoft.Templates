using Milvasoft.Components.CQRS.Command;
using Milvasoft.Components.Rest.MilvaResponse;
using Milvasoft.Core.Abstractions;
using Milvasoft.Interception.Interceptors.Logging;

namespace Milvonion.Application.Features.Roles.DeleteRole;

/// <summary>
/// Handles the deletion of the role.
/// </summary>
/// <param name="RoleRepository"></param>
/// <param name="PrivilegeGuard"></param>
[Log]
[UserActivityTrack(UserActivity.DeleteRole)]
public record DeleteRoleCommandHandler(IMilvonionRepositoryBase<Role> RoleRepository,
                                       IPrivilegeGuard PrivilegeGuard) : IInterceptable, ICommandHandler<DeleteRoleCommand, int>
{
    private readonly IMilvonionRepositoryBase<Role> _roleRepository = RoleRepository;
    private readonly IPrivilegeGuard _privilegeGuard = PrivilegeGuard;

    /// <inheritdoc/>
    public async Task<Response<int>> Handle(DeleteRoleCommand request, CancellationToken cancellationToken)
    {
        var role = await _roleRepository.GetForDeleteAsync(request.RoleId, cancellationToken: cancellationToken);

        if (role == null)
            return Response<int>.Error(0, MessageKey.RoleNotFound);

        if (!await _privilegeGuard.CanManageRolesAsync([request.RoleId], cancellationToken))
            return Response<int>.Error(0, MessageKey.Forbidden);

        await _roleRepository.DeleteAsync(role, cancellationToken: cancellationToken);

        return Response<int>.Success(request.RoleId);
    }
}
