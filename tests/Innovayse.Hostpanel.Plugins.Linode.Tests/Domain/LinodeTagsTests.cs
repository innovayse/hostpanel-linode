using Innovayse.Hostpanel.Plugins.Linode.Domain;

namespace Innovayse.Hostpanel.Plugins.Linode.Tests.Domain;

/// <summary>
/// The tags the plugin keeps on an instance.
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
    /// A tag is recognised by its exact text only.
    /// </summary>
    [Fact]
    public void Checks_RecogniseTheExactTagOnly()
    {
        Assert.True(LinodeTags.IsSuspended(["x", "hostpanel-suspended"]));
        Assert.False(LinodeTags.IsSuspended(["Hostpanel-Suspended", "hostpanel-suspended-x"]));
        Assert.True(LinodeTags.WasRunningBeforeChange(["hostpanel-was-running"]));
        Assert.False(LinodeTags.WasRunningBeforeChange(["hostpanel-suspended"]));
        Assert.True(LinodeTags.IsOwnedBy(["hostpanel-service-42"], 42));
        Assert.False(LinodeTags.IsOwnedBy(["hostpanel-service-420"], 42));
        Assert.False(LinodeTags.IsOwnedBy([], 42));
    }

    /// <summary>
    /// Adding a tag keeps the others and does not repeat the tag.
    /// </summary>
    [Fact]
    public void With_Present_AddsTheTagOnceAndKeepsTheOthers()
    {
        var tags = LinodeTags.With(["a", LinodeTags.Suspended], LinodeTags.Suspended, true);

        Assert.Equal(new[] { "a", LinodeTags.Suspended }, tags);
    }

    /// <summary>
    /// Removing a tag keeps the others.
    /// </summary>
    [Fact]
    public void With_Absent_RemovesTheTagAndKeepsTheOthers()
    {
        var tags = LinodeTags.With(["a", LinodeTags.WasRunning, "b"], LinodeTags.WasRunning, false);

        Assert.Equal(new[] { "a", "b" }, tags);
    }
}
