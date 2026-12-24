using FluentAssertions;
using Milvonion.Application.Utils.Extensions;

namespace Milvonion.UnitTests.UtilsTests;

[Trait("Utils Unit Tests", "The environment gates fail closed.")]
public class EnvironmentGateTests
{
    [Theory]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("prod", true)]
    [InlineData("Prod", true)]
    [InlineData("production", true)]
    [InlineData("staging", true)]
    [InlineData("dev", false)]
    [InlineData(" Dev ", false)]
    [InlineData("local", false)]
    [InlineData("test", false)]
    public void IsProductionEnvironment_ShouldTreatEverythingButTheKnownNonProductionValuesAsProduction(string milvaEnvironment, bool expected)
    {
        // Act
        var result = MilvonionExtensions.IsProductionEnvironment(milvaEnvironment);

        // Assert
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData("dev", "Development", true)]
    [InlineData("local", "development", true)]
    [InlineData("dev", "Production", false)]
    [InlineData("dev", null, false)]
    [InlineData("test", "Development", false)]
    [InlineData("prod", "Development", false)]
    [InlineData(null, "Development", false)]
    [InlineData("", "Development", false)]
    public void AreDeveloperToolsEnabled_ShouldNeedADeveloperEnvironmentAndTheDevelopmentHost(string milvaEnvironment, string hostEnvironment, bool expected)
    {
        // Act
        var result = MilvonionExtensions.AreDeveloperToolsEnabled(milvaEnvironment, hostEnvironment);

        // Assert
        result.Should().Be(expected);
    }
}
