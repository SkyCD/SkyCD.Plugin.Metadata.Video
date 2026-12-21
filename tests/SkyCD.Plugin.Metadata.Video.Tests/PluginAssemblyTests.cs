using SkyCD.SDK.Attributes;
using SkyCD.SDK.Scanning.Metadata.Gathering;
using Xunit;

namespace SkyCD.Plugin.Metadata.Video.Tests;

public sealed class PluginAssemblyTests
{
    [Fact]
    public void AssemblyExposesPluginCapabilities()
    {
        var capability = typeof(VideoMetadataPlugin);
        Assert.True(typeof(IMetadataGathererCapability).IsAssignableFrom(capability));
        Assert.Contains(capability.Assembly.GetCustomAttributesData(),
            attribute => attribute.AttributeType == typeof(PluginIdAttribute));
    }
}
