using Innovayse.Hostpanel.Plugins.Linode.Domain;

namespace Innovayse.Hostpanel.Plugins.Linode.Tests.Domain;

/// <summary>
/// The small value rules: sizes, SSH keys and the root password.
/// </summary>
public sealed class LinodeValuesTests
{
    /// <summary>
    /// Sizes are scaled to bytes, and a missing, negative or overflowing figure gives none.
    /// </summary>
    [Fact]
    public void Sizes_ScaleToBytesAndRejectUnusableFigures()
    {
        Assert.Equal(1024L * 1024, LinodeSizes.FromMegabytes(1));
        Assert.Equal(1024L * 1024 * 1024, LinodeSizes.FromGigabytes(1));
        Assert.Null(LinodeSizes.FromMegabytes(null));
        Assert.Null(LinodeSizes.FromMegabytes(-1));
        Assert.Null(LinodeSizes.FromGigabytes(long.MaxValue));
        Assert.Equal(0L, LinodeSizes.FromGigabytes(0));
    }

    /// <summary>
    /// Only one OpenSSH key on one line is accepted.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="expected">Whether the key is accepted.</param>
    [Theory]
    [InlineData("ssh-ed25519 AAAAC3Nza owner@example.test", true)]
    [InlineData("ecdsa-sha2-nistp256 AAAA", true)]
    [InlineData("sk-ssh-ed25519@openssh.com AAAA", true)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData("rsa AAAA", false)]
    [InlineData("ssh-rsa AAAA\nssh-rsa BBBB", false)]
    public void SshKeys_IsValid_AcceptsOneOpenSshKey(string key, bool expected)
    {
        Assert.Equal(expected, LinodeSshKeys.IsValid(key));
    }

    /// <summary>
    /// A key longer than the limit is refused.
    /// </summary>
    [Fact]
    public void SshKeys_IsValid_RefusesAKeyAboveTheLimit()
    {
        Assert.False(LinodeSshKeys.IsValid("ssh-rsa " + new string('A', LinodeSshKeys.MaxKeyLength)));
    }

    /// <summary>
    /// The password limits are inclusive.
    /// </summary>
    [Fact]
    public void RootPassword_IsWithinLimits_IsInclusive()
    {
        Assert.True(new LinodeRootPassword(new string('a', LinodeRootPassword.MinLength)).IsWithinLimits);
        Assert.True(new LinodeRootPassword(new string('a', LinodeRootPassword.MaxLength)).IsWithinLimits);
        Assert.False(new LinodeRootPassword(new string('a', LinodeRootPassword.MinLength - 1)).IsWithinLimits);
        Assert.False(new LinodeRootPassword(new string('a', LinodeRootPassword.MaxLength + 1)).IsWithinLimits);
    }

    /// <summary>
    /// The platform wants at least seven characters, so six are too few.
    /// </summary>
    [Fact]
    public void RootPassword_IsWithinLimits_NeedsSevenCharacters()
    {
        Assert.Equal(7, LinodeRootPassword.MinLength);
        Assert.False(new LinodeRootPassword("abcdef").IsWithinLimits);
        Assert.True(new LinodeRootPassword("abcdefg").IsWithinLimits);
    }

    /// <summary>
    /// The password prints masked, alone and inside the record that holds it.
    /// </summary>
    [Fact]
    public void RootPassword_PrintsMasked()
    {
        var password = new LinodeRootPassword("Sample-pass-9154");
        var created = new LinodeNewInstance(
            "web-0142",
            "us-east",
            "g6-nanode-1",
            "linode/x",
            42,
            null,
            password,
            LinodeInstanceOptions.Default);

        Assert.DoesNotContain("Sample-pass-9154", password.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("Sample-pass-9154", created.ToString(), StringComparison.Ordinal);
        Assert.Contains("***", password.ToString(), StringComparison.Ordinal);
    }
}
