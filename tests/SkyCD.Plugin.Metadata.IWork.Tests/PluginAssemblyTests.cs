using SkyCD.SDK.Capabilities.Media;
using SkyCD.SDK.Attributes;
using Xunit;

namespace SkyCD.Plugin.Metadata.IWork.Tests;

public sealed class PluginAssemblyTests
{
    [Fact]
    public void AssemblyExposesPluginCapabilities()
    {
        var capability = typeof(IWorkMetadataPlugin);
        Assert.True(typeof(IMetadataGatherer).IsAssignableFrom(capability));
        Assert.Contains(capability.Assembly.GetCustomAttributesData(),
            attribute => attribute.AttributeType == typeof(PluginIdAttribute));
    }
}
