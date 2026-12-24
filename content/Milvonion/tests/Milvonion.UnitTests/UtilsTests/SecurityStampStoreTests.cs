using FluentAssertions;
using Milvasoft.Caching.Redis.Accessor;
using Milvonion.Application.Interfaces;
using Milvonion.Application.Utils.Helpers;
using Milvonion.Application.Utils.Models;
using Milvonion.Domain;
using Milvonion.Infrastructure.Services;
using Moq;

namespace Milvonion.UnitTests.UtilsTests;

/// <summary>
/// A rotation whose cache write fails must not leave the old stamp cached, because reads trust the cache for hours.
/// </summary>
[Trait("Utils Unit Tests", "Stamp rotation when the cache write fails.")]
public class SecurityStampStoreTests
{
    private const int _userId = 7;

    private readonly Mock<IRedisAccessor> _cache = new();
    private readonly Mock<IMilvonionRepositoryBase<User>> _users = new();
    private readonly CacheKeys _cacheKeys = new(new CacheKeyOptions());

    public SecurityStampStoreTests()
    {
        _cache.Setup(c => c.IsConnected()).Returns(true);
    }

    [Fact]
    public async Task RotateAsync_WhenTheCacheWriteSucceeds_ShouldNotDropTheEntry()
    {
        // Arrange
        _cache.Setup(c => c.SetAsync(It.IsAny<string>(), It.IsAny<object>(), It.IsAny<TimeSpan?>())).ReturnsAsync(true);

        // Act
        var stamp = await Store().RotateAsync(_userId, TestContext.Current.CancellationToken);

        // Assert
        stamp.Should().NotBeNullOrEmpty();
        _cache.Verify(c => c.RemoveAsync(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task RotateAsync_WhenTheCacheWriteThrows_ShouldRemoveTheOldEntry()
    {
        // Arrange
        _cache.Setup(c => c.SetAsync(It.IsAny<string>(), It.IsAny<object>(), It.IsAny<TimeSpan?>())).ThrowsAsync(new TimeoutException());

        // Act
        await Store().RotateAsync(_userId, TestContext.Current.CancellationToken);

        // Assert
        _cache.Verify(c => c.RemoveAsync(_cacheKeys.SecurityStamp(_userId)), Times.Once);
    }

    [Fact]
    public async Task RotateAsync_WhenTheCacheWriteIsRefused_ShouldRemoveTheOldEntry()
    {
        // Arrange
        _cache.Setup(c => c.SetAsync(It.IsAny<string>(), It.IsAny<object>(), It.IsAny<TimeSpan?>())).ReturnsAsync(false);

        // Act
        await Store().RotateAsync(_userId, TestContext.Current.CancellationToken);

        // Assert
        _cache.Verify(c => c.RemoveAsync(_cacheKeys.SecurityStamp(_userId)), Times.Once);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RotateAsync_WhenTheCacheIsUnreachable_ShouldFail(bool connected)
    {
        // Arrange
        _cache.Setup(c => c.IsConnected()).Returns(connected);
        _cache.Setup(c => c.SetAsync(It.IsAny<string>(), It.IsAny<object>(), It.IsAny<TimeSpan?>())).ThrowsAsync(new TimeoutException());
        _cache.Setup(c => c.RemoveAsync(It.IsAny<string>())).ThrowsAsync(new TimeoutException());

        // Act
        var act = () => Store().RotateAsync(_userId, TestContext.Current.CancellationToken);

        // Assert: a revocation that may not have taken effect is not reported as done.
        await act.Should().ThrowAsync<InvalidOperationException>();

        _cache.Verify(c => c.RemoveAsync(_cacheKeys.SecurityStamp(_userId)), connected ? Times.Once : Times.Never);
    }

    private SecurityStampStore Store() => new(_cache.Object, _users.Object, _cacheKeys);
}
