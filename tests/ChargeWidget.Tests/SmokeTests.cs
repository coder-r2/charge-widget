namespace ChargeWidget.Tests;

public class SmokeTests
{
    [Fact]
    public void AppAssembly_IsReferencedAndNamedCorrectly()
    {
        var name = typeof(ChargeWidget.App).Assembly.GetName().Name;
        Assert.Equal("ChargeWidget", name);
    }
}
