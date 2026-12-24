using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Milvonion.Api.AppStartup;
using Milvonion.Application.Features.Account.ChangePassword;
using Milvonion.Application.Utils.Constants;
using Milvonion.Domain;
using Milvonion.Infrastructure.Persistence;
using Milvonion.Infrastructure.Persistence.Context;
using Milvonion.IntegrationTests.TestBase;
using Npgsql;
using System.Net;

namespace Milvonion.IntegrationTests.ControllersTests;

/// <summary>
/// The seeded root user signs in under the same rules as everyone else although its row is protected by the seed triggers.
/// Each test changes that user, so each one seeds its own database.
/// </summary>
[Collection(nameof(MilvonionApiCollection))]
[Trait("Controller Integration Tests", "Integration tests for the lockout, password change and row protection of the root user.")]
public class RootUserTests(MilvonionApiFactory factory) : IntegrationTestBase(factory)
{
    [Fact]
    public async Task WrongPasswords_ShouldLockTheRootUser()
    {
        // Arrange
        await using var host = await CreateSeededHostAsync();

        var client = host.CreateClientWithAddress();

        // Act
        var statusCodes = new List<HttpStatusCode>();

        for (var i = 0; i < 5; i++)
        {
            var (httpResponse, _) = await client.RequestLoginAsync(GlobalConstant.RootUsername, "wrong-password");

            statusCodes.Add(httpResponse.StatusCode);
        }

        var (rightPasswordResponse, _) = await client.RequestLoginAsync(GlobalConstant.RootUsername, TestApi.RootPassword);

        // Assert
        statusCodes.Take(4).Should().OnlyContain(s => s == HttpStatusCode.Unauthorized);
        statusCodes[4].Should().Be(HttpStatusCode.BadRequest);
        rightPasswordResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest, "the account is locked");

        var root = await ReadRootAsync(host);

        root.LockoutEnd.Should().BeAfter(DateTimeOffset.UtcNow);
    }

    [Fact]
    public async Task ChangePasswordAsync_ShouldWorkForTheRootUser()
    {
        // Arrange
        await using var host = await CreateSeededHostAsync();

        var root = await host.LoginAsync(GlobalConstant.RootUsername, TestApi.RootPassword);

        var request = new ChangePasswordCommand
        {
            UserName = GlobalConstant.RootUsername,
            OldPassword = TestApi.RootPassword,
            NewPassword = "N3w!pass"
        };

        // Act
        var (changeResponse, _) = await root.Client.PutAsync("account/password/change", request);
        var oldTokenResponse = await root.Client.GetAsync($"{TestApi.Base}/account/detail", TestContext.Current.CancellationToken);
        var (newLoginResponse, _) = await host.CreateClientWithAddress().RequestLoginAsync(GlobalConstant.RootUsername, request.NewPassword);

        // Assert
        changeResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        oldTokenResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        newLoginResponse.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task SeedTriggers_ShouldStillProtectTheRestOfTheRootUsersRow()
    {
        // Arrange
        await using var host = await CreateSeededHostAsync();

        using var scope = host.Services.CreateScope();

        var dbContext = scope.ServiceProvider.GetRequiredService<MilvonionDbContext>();

        // Act
        var rename = () => dbContext.Users.Where(u => u.Id == 1).ExecuteUpdateAsync(s => s.SetProperty(u => u.UserName, "renamed"), TestContext.Current.CancellationToken);
        var renameWithAccountColumn = () => dbContext.Users.Where(u => u.Id == 1).ExecuteUpdateAsync(s => s.SetProperty(u => u.AccessFailedCount, 1).SetProperty(u => u.UserName, "renamed"), TestContext.Current.CancellationToken);
        var renameRole = () => dbContext.Roles.Where(r => r.Id == 1).ExecuteUpdateAsync(s => s.SetProperty(r => r.Name, "renamed"), TestContext.Current.CancellationToken);
        var delete = () => dbContext.Users.Where(u => u.Id == 1).ExecuteDeleteAsync(TestContext.Current.CancellationToken);

        // Assert
        await rename.Should().ThrowAsync<PostgresException>().WithMessage("*Seed records cannot be modified.*");
        await renameWithAccountColumn.Should().ThrowAsync<PostgresException>().WithMessage("*Seed records cannot be modified.*");
        await renameRole.Should().ThrowAsync<PostgresException>().WithMessage("*Seed records cannot be modified.*");
        await delete.Should().ThrowAsync<PostgresException>().WithMessage("*Seed records cannot be deleted.*");
    }

    private async Task<WebApplicationFactory<IApiMarker>> CreateSeededHostAsync()
    {
        // Another cache prefix: the root user has id 1 in every database, and the hosts share one Redis.
        var host = _factory.CreateHost(new()
        {
            [MilvonionApiFactory.ConnectionStringKey] = await _factory.CreateEmptyDatabaseAsync(),
            ["CacheKeys:Prefix"] = $"root-tests-{TestApi.Unique()}"
        });

        using var scope = host.Services.CreateScope();

        var migrator = new DatabaseMigrator(scope.ServiceProvider);

        await migrator.SeedDefaultDataAsync(TestApi.RootPassword, TestContext.Current.CancellationToken);

        await migrator.CreateTriggersAsync(TestContext.Current.CancellationToken);

        return host;
    }

    private static async Task<User> ReadRootAsync(WebApplicationFactory<IApiMarker> host)
    {
        using var scope = host.Services.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<MilvonionDbContext>().Users.AsNoTracking().SingleAsync(u => u.Id == 1, TestContext.Current.CancellationToken);
    }
}
