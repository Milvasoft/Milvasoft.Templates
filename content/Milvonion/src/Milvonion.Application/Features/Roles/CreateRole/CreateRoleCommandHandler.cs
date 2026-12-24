using Mapster;
using Milvasoft.Components.CQRS.Command;
using Milvasoft.Components.Rest.MilvaResponse;
using Milvasoft.Core.Abstractions;
using Milvasoft.Interception.Interceptors.Logging;

namespace Milvonion.Application.Features.Roles.CreateRole;

/// <summary>
/// Handles the creation of the role.
/// </summary>
/// <param name="RoleRepository"></param>
/// <param name="PrivilegeGuard"></param>
[Log]
[UserActivityTrack(UserActivity.CreateRole)]
public record CreateRoleCommandHandler(IMilvonionRepositoryBase<Role> RoleRepository,
                                       IPrivilegeGuard PrivilegeGuard) : IInterceptable, ICommandHandler<CreateRoleCommand, int>
{
    private readonly IMilvonionRepositoryBase<Role> _roleRepository = RoleRepository;
    private readonly IPrivilegeGuard _privilegeGuard = PrivilegeGuard;

    /// <inheritdoc/>
    public async Task<Response<int>> Handle(CreateRoleCommand request, CancellationToken cancellationToken)
    {
        // A new role cannot carry permissions the caller does not hold.
        if (!await _privilegeGuard.CanGrantPermissionsAsync(request.PermissionIdList, cancellationToken))
            return Response<int>.Error(0, MessageKey.Forbidden);

        var role = request.Adapt<Role>();

        role.RolePermissionRelations = request.PermissionIdList?.Select(permissionId => new RolePermissionRelation { PermissionId = permissionId }).ToList();

        await _roleRepository.AddAsync(role, cancellationToken);

        return Response<int>.Success(role.Id);
    }
}
