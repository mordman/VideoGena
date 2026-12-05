using CssVideoApi.Domain.Entities;
using CssVideoApi.Domain.Exceptions;

namespace CssVideoApi.Domain.Tests;

public class ScenarioTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_ValidScenario_SetsTimestamps()
    {
        var scenario = Scenario.Create("Демо", "описание", TestScripts.HelloGuide(), Now);

        Assert.NotEqual(Guid.Empty, scenario.Id);
        Assert.Equal("Демо", scenario.Name);
        Assert.Equal(Now, scenario.CreatedAtUtc);
        Assert.Equal(Now, scenario.UpdatedAtUtc);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithoutName_Throws(string? name)
    {
        Assert.Throws<DomainException>(() => Scenario.Create(name, null, TestScripts.HelloGuide(), Now));
    }

    [Fact]
    public void Create_NameTooLong_Throws()
    {
        Assert.Throws<DomainException>(() =>
            Scenario.Create(new string('а', 101), null, TestScripts.HelloGuide(), Now));
    }

    [Fact]
    public void Update_ChangesFieldsAndBumpsTimestamp()
    {
        var scenario = Scenario.Create("Демо", null, TestScripts.HelloGuide(), Now);
        var updatedScript = TestScripts.HelloGuide();

        scenario.Update("Новое имя", "новое описание", updatedScript, Now.AddMinutes(1));

        Assert.Equal("Новое имя", scenario.Name);
        Assert.Equal("новое описание", scenario.Description);
        Assert.Equal(Now.AddMinutes(1), scenario.UpdatedAtUtc);
        Assert.Same(updatedScript, scenario.Script);
    }

    [Fact]
    public void Create_DescriptionTooLong_Throws()
    {
        Assert.Throws<DomainException>(() =>
            Scenario.Create("Демо", new string('а', 501), TestScripts.HelloGuide(), Now));
    }

    [Fact]
    public void Update_DescriptionTooLong_Throws()
    {
        var scenario = Scenario.Create("Демо", null, TestScripts.HelloGuide(), Now);

        Assert.Throws<DomainException>(() =>
            scenario.Update("Демо", new string('а', 501), TestScripts.HelloGuide(), Now));
    }
}
