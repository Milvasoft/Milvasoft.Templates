using FluentAssertions;
using Milvonion.Domain;

namespace Milvonion.UnitTests.UtilsTests;

[Trait("Utils Unit Tests", "Hashes of the session tokens.")]
public class SessionTokenHashTests
{
    [Fact]
    public void Of_ShouldBeTheLowercaseHexSha256()
    {
        // Act
        var hash = SessionTokenHash.Of("abc");

        // Assert
        hash.Should().Be("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad");
        hash.Should().HaveLength(SessionTokenHash.Length);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Of_WithoutAToken_ShouldBeNull(string token) => SessionTokenHash.Of(token).Should().BeNull();

    [Fact]
    public void Matches_ShouldAcceptOnlyTheTokenItself()
    {
        // Arrange
        var stored = SessionTokenHash.Of("token");

        // Assert: the stored hash is not accepted as the token, and a missing value never matches.
        SessionTokenHash.Matches(stored, "token").Should().BeTrue();
        SessionTokenHash.Matches(stored, "other").Should().BeFalse();
        SessionTokenHash.Matches(stored, stored).Should().BeFalse();
        SessionTokenHash.Matches(stored, null).Should().BeFalse();
        SessionTokenHash.Matches(null, null).Should().BeFalse();
        SessionTokenHash.Matches("token", "token").Should().BeFalse();
    }
}
