using PolarDev.Reports;

namespace PolarDev.Reports.Core.Tests;

public sealed class ReportsTests
{
    [Fact]
    public void Assembly_identifies_the_core_package()
    {
        Assert.Equal("PolarReports", Reports.Name);
        Assert.Equal("PolarDev.Reports.Core", typeof(Reports).Assembly.GetName().Name);
    }
}
