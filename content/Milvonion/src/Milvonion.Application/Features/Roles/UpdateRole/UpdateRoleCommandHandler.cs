using Milvasoft.Components.CQRS.Command;
using Milvasoft.Components.Rest.MilvaResponse;
using Milvasoft.Core.Abstractions;
using Milvasoft.Interception.Ef.Transaction;
using Milvasoft.Interception.Interceptors.Logging;

namespace Milvonion.Application.Features.Roles.UpdateRole;

/// <summary>
/// Handles the update of the role.
/// </summary>
/// <param name="RoleRepository"></param>
/// <param name="RolePermissionRelationRepository"></param>
/// <param name="PrivilegeGuard"></param>
[Log]
[Transaction]
[UserActivityTrack(UserActivity.UpdateRole)]
public record UpdateRoleCommandHandler(IMilvonionRepositoryBase<Role> RoleRepository,
                                       IMilvonionRepositoryBase<RolePermissionRelation> RolePermissionRelationRepository,
                                       IPrivilegeGuard PrivilegeGuard) : IInterceptable, ICommandHandler<UpdateRoleCommand, int>
{
    private readonly IMilvonionRepositoryBase<Role> _roleRepository = RoleRepository;
    private readonly IMilvonionRepositoryBase<RolePermissionRelation> _rolePermissionRelationRepository = RolePermissionRelationRepository;
    private readonly IPrivilegeGuard _privilegeGuard = PrivilegeGuard;

    /// <inheritdoc/>
    public async Task<Response<int>> Handle(UpdateRoleCommand request, CancellationToken cancellationToken)
    {
        // The caller can edit only a role whose current permissions they hold, and cannot add permissions they do not hold.
        if (!await _privilegeGuard.CanManageRolesAsync([request.Id], cancellationToken))
            return Response<int>.Error(0, MessageKey.Forbidden);

        if (request.PermissionIdList.IsUpdated && !await _privilegeGuard.CanGrantPermissionsAsync(request.PermissionIdList.Value, cancellationToken))
            return Response<int>.Error(0, MessageKey.Forbidden);

        var setPropertyBuilder = _roleRepository.GetUpdatablePropertiesBuilder(request);

        await _roleRepository.ExecuteUpdateAsync(request.Id, setPropertyBuilder, cancellationToken: cancellationToken);

        if (request.PermissionIdList.IsUpdated)
        {
            await _rolePermissionRelationRepository.ExecuteDeleteAsync(rl => rl.RoleId == request.Id, cancellationToken: cancellationToken);

            var addedEntities = request.PermissionIdList.Value?.Distinct()
                                                               .Select(permissionId => new RolePermissionRelation { RoleId = request.Id, PermissionId = permissionId })
                                                               .ToList();

            if (addedEntities?.Count > 0)
                await _rolePermissionRelationRepository.BulkAddAsync(addedEntities, null, cancellationToken);
        }

        return Response<int>.Success(request.Id);
    }
}
