using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Milvonion.Domain;
using Milvonion.Domain.Enums;
using Milvonion.IntegrationTests.TestBase;
using System.Net;
using System.Net.Http.Json;

namespace Milvonion.IntegrationTests.ControllersTests;

/// <summary>
/// Client driven queries: a list can be sorted and filtered only by the properties marked <c>[Filterable]</c>, and a lookup
/// needs a management permission of the entity it reads.
/// </summary>
[Collection(nameof(MilvonionApiCollection))]
[Trait("Controller Integration Tests", "Integration tests for the sorting, filtering and lookup rules.")]
public class ListQueryTests(MilvonionApiFactory factory) : IntegrationTestBase(factory)
{
    [Theory]
    [InlineData("users", "UserName")]
    [InlineData("users", "LockoutEnd")]
    [InlineData("roles", "Name")]
    [InlineData("languages", "Code")]
    [InlineData("activityLogs", "UserName")]
    [InlineData("featureFlags", "Key")]
    [InlineData("cms/namespaces", "Slug")]
    [InlineData("cms/resourceGroups", "Slug")]
    [InlineData("cms/contents", "KeyAlias")]
    [InlineData("cms/contents/by/key", "KeyAlias")]
    [InlineData("account/notifications", "SeenDate")]
    public async Task Lists_SortedByAFilterableProperty_ShouldBe200(string path, string sortBy)
    {
        // Arrange
        var root = await _factory.LoginAsRootAsync();

        // Act
        var httpResponse = await PatchAsync(root.Client, path, new { pageNumber = 1, rowCount = 5, sorting = new { sortBy, type = 0 } });

        // Assert
        httpResponse.StatusCode.Should().Be(HttpStatusCode.OK, await httpResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Users_SortedByAPropertyThatIsNotFilterable_ShouldBeRejected()
    {
        // Arrange
        var root = await _factory.LoginAsRootAsync();

        // Act
        var httpResponse = await PatchAsync(root.Client, "users", new { pageNumber = 1, rowCount = 5, sorting = new { sortBy = "Email", type = 0 } });

        // Assert
        httpResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Lookups_ShouldNeedAPermissionOfTheRequestedEntity()
    {
        // Arrange: a user who may list roles only.
        var roleId = await CreateRoleWithRoleListPermissionAsync();
        var user = await _factory.CreateAndLoginUserAsync(UserType.Manager, roleId);
        var userWithoutRole = await _factory.CreateAndLoginUserAsync();
        var root = await _factory.LoginAsRootAsync();

        // Act
        var roleResponse = await PatchAsync(user.Client, "lookups", Lookup("Role", "Name"));
        var userResponse = await PatchAsync(user.Client, "lookups", Lookup("User", "UserName"));
        var withoutRoleResponse = await PatchAsync(userWithoutRole.Client, "lookups", Lookup("Role", "Name"));
        var rootResponse = await PatchAsync(root.Client, "lookups", Lookup("User", "UserName"));
        var passwordResponse = await PatchAsync(root.Client, "lookups", Lookup("User", "PasswordHash"));

        // Assert
        roleResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        userResponse.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        withoutRoleResponse.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        rootResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        passwordResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    private static object Lookup(string entityName, string propertyName) => new { parameters = new[] { new { entityName, requestedPropertyNames = new[] { "Id", propertyName } } } };

    private static Task<HttpResponseMessage> PatchAsync(HttpClient client, string path, object body)
        => client.PatchAsJsonAsync($"{TestApi.Base}/{path}", body, TestApi.Json, TestContext.Current.CancellationToken);

    private Task<int> CreateRoleWithRoleListPermissionAsync() => _factory.DbAsync(async db =>
    {
        var permissionId = await db.Permissions.Where(p => p.PermissionGroup == "RoleManagement" && p.Name == "List")
                                               .Select(p => p.Id)
                                               .SingleAsync(TestContext.Current.CancellationToken);

        var role = new Role
        {
            Name = $"role{TestApi.Unique()}",
            CreationDate = DateTime.UtcNow,
            RolePermissionRelations = [new RolePermissionRelation { PermissionId = permissionId }]
        };

        await db.Roles.AddAsync(role, TestContext.Current.CancellationToken);

        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        return role.Id;
    });
}
