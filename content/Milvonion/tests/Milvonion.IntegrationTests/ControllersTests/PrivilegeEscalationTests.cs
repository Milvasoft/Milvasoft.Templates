using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Milvasoft.Types.Structs;
using Milvonion.Application.Features.Roles.CreateRole;
using Milvonion.Application.Features.Roles.UpdateRole;
using Milvonion.Application.Features.Users.CreateUser;
using Milvonion.Application.Features.Users.UpdateUser;
using Milvonion.Application.Utils.PermissionManager;
using Milvonion.Domain;
using Milvonion.Domain.Enums;
using Milvonion.IntegrationTests.TestBase;
using System.Net;

namespace Milvonion.IntegrationTests.ControllersTests;

/// <summary>
/// A manager who may manage users and roles but is not a super admin (a "moderator") cannot hand out, edit or take away
/// more than they hold.
/// </summary>
[Collection(nameof(MilvonionApiCollection))]
[Trait("Controller Integration Tests", "Integration tests for the privilege escalation rules of the user and role endpoints.")]
public class PrivilegeEscalationTests(MilvonionApiFactory factory) : IntegrationTestBase(factory)
{
    private const int _superAdminRoleId = 1;
    private const int _superAdminPermissionId = 1;
    private const string _newPassword = "Reset1234!";

    private static readonly string[] _moderatorPermissions =
    [
        PermissionCatalog.UserManagement.List, PermissionCatalog.UserManagement.Detail, PermissionCatalog.UserManagement.Create,
        PermissionCatalog.UserManagement.Update, PermissionCatalog.UserManagement.Delete, PermissionCatalog.RoleManagement.List,
        PermissionCatalog.RoleManagement.Detail, PermissionCatalog.RoleManagement.Create, PermissionCatalog.RoleManagement.Update,
        PermissionCatalog.RoleManagement.Delete
    ];

    [Fact]
    public async Task UpdateUserAsync_OwnRoles_ShouldBe403()
    {
        // Arrange
        var (moderator, moderatorRoleId) = await CreateModeratorAsync();

        // Act
        var (httpResponse, _) = await moderator.Client.PutAsync<int>("users/user", RoleChange(moderator.Id, moderatorRoleId, _superAdminRoleId));

        // Assert
        httpResponse.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await RoleIdsAsync(moderator.Id)).Should().Equal(moderatorRoleId);
    }

    [Fact]
    public async Task UpdateUserAsync_AssigningRoles_ShouldAllowOnlyRolesWithinTheCallersPermissions()
    {
        // Arrange
        var (moderator, moderatorRoleId) = await CreateModeratorAsync();
        var target = await _factory.CreateUserAsync();

        // Act
        var (superAdminResponse, _) = await moderator.Client.PutAsync<int>("users/user", RoleChange(target.Id, _superAdminRoleId));
        var (ownRoleResponse, _) = await moderator.Client.PutAsync<int>("users/user", RoleChange(target.Id, moderatorRoleId));

        // Assert
        superAdminResponse.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        ownRoleResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        (await RoleIdsAsync(target.Id)).Should().Equal(moderatorRoleId);
    }

    [Fact]
    public async Task UpdateUserAsync_OfASuperAdmin_ShouldBe403ForEveryChange()
    {
        // Arrange
        var (moderator, _) = await CreateModeratorAsync();
        var superAdmin = await _factory.CreateUserAsync(userType: UserType.Manager, roleIds: _superAdminRoleId);

        // Act
        var (demoteResponse, _) = await moderator.Client.PutAsync<int>("users/user", RoleChange(superAdmin.Id));
        var (lockResponse, _) = await moderator.Client.PutAsync<int>("users/user", new UpdateUserCommand { Id = superAdmin.Id, Lockout = new UpdateProperty<bool>(true) });
        var (renameResponse, _) = await moderator.Client.PutAsync<int>("users/user", new UpdateUserCommand { Id = superAdmin.Id, Name = new UpdateProperty<string>("Renamed") });
        var (deleteResponse, _) = await moderator.Client.DeleteAsync<int>($"users/user?UserId={superAdmin.Id}");

        // Assert
        new[] { demoteResponse, lockResponse, renameResponse, deleteResponse }.Should().OnlyContain(r => r.StatusCode == HttpStatusCode.Forbidden);

        var row = await _factory.GetUserRowAsync(superAdmin.UserName);

        row.LockoutEnd.Should().BeNull();
        row.Name.Should().Be(superAdmin.Name);
        row.IsDeleted.Should().BeFalse();
        (await RoleIdsAsync(superAdmin.Id)).Should().Equal(_superAdminRoleId);
    }

    [Fact]
    public async Task UpdateUserAsync_PasswordReset_ShouldBeAllowedForAppUsersButNotForOtherManagers()
    {
        // Arrange
        var (moderator, _) = await CreateModeratorAsync();
        var (otherModerator, _) = await CreateModeratorAsync();
        var appUser = await _factory.CreateUserAsync();
        var root = await _factory.LoginAsRootAsync();

        // Act
        var (managerResponse, _) = await moderator.Client.PutAsync<int>("users/user", PasswordReset(otherModerator.Id));
        var (appUserResponse, _) = await moderator.Client.PutAsync<int>("users/user", PasswordReset(appUser.Id));
        var (bySuperAdminResponse, _) = await root.Client.PutAsync<int>("users/user", PasswordReset(otherModerator.Id));

        // Assert
        managerResponse.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        appUserResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        bySuperAdminResponse.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task AddUserAsync_WithTheSuperAdminRole_ShouldBe403AndCreateNothing()
    {
        // Arrange
        var (moderator, _) = await CreateModeratorAsync();
        var userName = $"esc{TestApi.Unique()}";

        // Act
        var (httpResponse, _) = await moderator.Client.PostAsync<int>("users/user", new CreateUserCommand
        {
            UserName = userName,
            Name = "Test",
            Surname = "User",
            Password = TestApi.DefaultPassword,
            UserType = UserType.Manager,
            RoleIdList = [_superAdminRoleId]
        });

        // Assert
        httpResponse.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await _factory.GetUserRowAsync(userName)).Should().BeNull();
    }

    [Fact]
    public async Task RoleEndpoints_WithPermissionsTheCallerDoesNotHold_ShouldBe403()
    {
        // Arrange
        var (moderator, moderatorRoleId) = await CreateModeratorAsync();
        var ownPermissionIds = await PermissionIdsAsync(moderatorRoleId);
        var strongerRoleId = await CreateRoleAsync([_superAdminPermissionId]);

        // Act
        var (createResponse, _) = await moderator.Client.PostAsync<int>("roles/role", new CreateRoleCommand { Name = $"esc{TestApi.Unique()}", PermissionIdList = [_superAdminPermissionId] });
        var (extendResponse, _) = await moderator.Client.PutAsync<int>("roles/role", new UpdateRoleCommand { Id = moderatorRoleId, PermissionIdList = new UpdateProperty<List<int>>([.. ownPermissionIds, _superAdminPermissionId]) });
        var (renameResponse, _) = await moderator.Client.PutAsync<int>("roles/role", new UpdateRoleCommand { Id = strongerRoleId, Name = new UpdateProperty<string>("renamed") });
        var (deleteResponse, _) = await moderator.Client.DeleteAsync<int>($"roles/role?RoleId={strongerRoleId}");
        var (allowedResponse, _) = await moderator.Client.PostAsync<int>("roles/role", new CreateRoleCommand { Name = $"ok{TestApi.Unique()}", PermissionIdList = ownPermissionIds });

        // Assert
        new[] { createResponse, extendResponse, renameResponse, deleteResponse }.Should().OnlyContain(r => r.StatusCode == HttpStatusCode.Forbidden);
        allowedResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        (await PermissionIdsAsync(moderatorRoleId)).Should().BeEquivalentTo(ownPermissionIds);
        (await PermissionIdsAsync(strongerRoleId)).Should().Equal(_superAdminPermissionId);
    }

    private static UpdateUserCommand RoleChange(int userId, params int[] roleIds) => new() { Id = userId, RoleIdList = new UpdateProperty<List<int>>([.. roleIds]) };

    private static UpdateUserCommand PasswordReset(int userId) => new() { Id = userId, NewPassword = new UpdateProperty<string>(_newPassword) };

    /// <summary>A logged in manager whose only role carries the user and role management permissions.</summary>
    private async Task<(TestUser Moderator, int RoleId)> CreateModeratorAsync()
    {
        var permissions = await _factory.DbAsync(db => db.Permissions.Select(p => new { p.Id, p.Name, p.PermissionGroup }).ToListAsync(TestContext.Current.CancellationToken));

        var permissionIds = permissions.Where(p => _moderatorPermissions.Contains($"{p.PermissionGroup}.{p.Name}"))
                                       .Select(p => p.Id)
                                       .ToList();

        permissionIds.Should().HaveCount(_moderatorPermissions.Length);

        var roleId = await CreateRoleAsync(permissionIds);

        return (await _factory.CreateAndLoginUserAsync(UserType.Manager, roleId), roleId);
    }

    private async Task<int> CreateRoleAsync(List<int> permissionIds)
    {
        var role = new Role
        {
            Name = $"role{TestApi.Unique()}",
            CreationDate = DateTime.UtcNow,
            RolePermissionRelations = [.. permissionIds.Select(id => new RolePermissionRelation { PermissionId = id })]
        };

        await _factory.DbAsync(async db =>
        {
            await db.Roles.AddAsync(role, TestContext.Current.CancellationToken);

            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        });

        return role.Id;
    }

    private Task<List<int>> PermissionIdsAsync(int roleId)
        => _factory.DbAsync(db => db.RolePermissionRelations.Where(r => r.RoleId == roleId).Select(r => r.PermissionId).ToListAsync(TestContext.Current.CancellationToken));

    private Task<List<int>> RoleIdsAsync(int userId)
        => _factory.DbAsync(db => db.UserRoleRelations.Where(r => r.UserId == userId).Select(r => r.RoleId).ToListAsync(TestContext.Current.CancellationToken));
}
