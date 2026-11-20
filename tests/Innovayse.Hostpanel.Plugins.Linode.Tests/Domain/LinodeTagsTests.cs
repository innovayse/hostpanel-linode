using Innovayse.Hostpanel.Plugins.Linode.Domain;

namespace Innovayse.Hostpanel.Plugins.Linode.Tests.Domain;

/// <summary>
/// The one tag the plugin keeps on an instance.
/// </summary>
public sealed class LinodeTagsTests
{
    /// <summary>
    /// The service tag is the prefix and the service id.
    /// </summary>
    [Fact]
    public void ForService_BuildsThePrefixedTag()
    {
        Assert.Equal("hostpanel-service-42", LinodeTags.ForService(42));
    }

    /// <summary>
    /// The service tag is recognised by its exact text only.
    /// </summary>
    [Fact]
    public void IsOwnedBy_RecognisesTheExactTagOnly()
    {
        Assert.True(LinodeTags.IsOwnedBy(["x", "hostpanel-service-42"], 42));
        Assert.False(LinodeTags.IsOwnedBy(["hostpanel-service-420"], 42));
        Assert.False(LinodeTags.IsOwnedBy(["Hostpanel-Service-42"], 42));
        Assert.False(LinodeTags.IsOwnedBy([], 42));
    }
}
