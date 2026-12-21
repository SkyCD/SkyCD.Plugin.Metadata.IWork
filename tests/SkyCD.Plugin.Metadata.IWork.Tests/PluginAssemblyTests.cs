using SkyCD.SDK.Scanning.Metadata.Gathering;
using SkyCD.SDK.Attributes;
using Xunit;

namespace SkyCD.Plugin.Metadata.IWork.Tests;

public sealed class PluginAssemblyTests
{
    [Fact]
    public void AssemblyExposesPluginCapabilities()
    {
        var capability = typeof(IWorkMetadataPlugin);
        Assert.True(typeof(IMetadataGathererCapability).IsAssignableFrom(capability));
        Assert.Contains(capability.Assembly.GetCustomAttributesData(),
            attribute => attribute.AttributeType == typeof(PluginIdAttribute));
    }
}
