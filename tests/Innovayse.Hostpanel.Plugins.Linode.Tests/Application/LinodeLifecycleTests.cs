using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.Linode.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Linode.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Linode.Tests.Support;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Linode.Tests.Application;

/// <summary>
/// Terminate and rebuild: a terminate really deletes and counts an instance as gone only on the platform's own not
/// found answer, and a rebuild applies the password the host sent.
/// </summary>
public sealed class LinodeLifecycleTests
{
    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// Builds a terminate context for a reference.
    /// </summary>
    /// <param name="reference">The reference of the instance.</param>
    /// <returns>The context.</returns>
    private static PanelTerminateContext Terminate(string? reference)
    {
        return new PanelTerminateContext(ProviderHarness.Server(), ProviderHarness.Service(reference), "cancelled");
    }

    /// <summary>
    /// Builds a rebuild context for an instance.
    /// </summary>
    /// <param name="instance">The instance.</param>
    /// <param name="image">The image id.</param>
    /// <param name="password">The root password.</param>
    /// <param name="sshKey">An SSH public key, or <see langword="null"/> for none.</param>
    /// <returns>The context.</returns>
    private static VirtualServerRebuildContext Rebuild(
        FakeInstance instance,
        string image,
        string password = ProviderHarness.SamplePassword,
        string? sshKey = null)
    {
        return new VirtualServerRebuildContext(
            ProviderHarness.Server(),
            ProviderHarness.Service(ProviderHarness.Reference(instance)),
            image,
            password)
        {
            SshPublicKey = sshKey,
        };
    }

    /// <summary>
    /// A terminate deletes the instance, waits until the platform no longer holds it, and answers Succeeded.
    /// </summary>
    [Fact]
    public async Task Terminate_ExistingInstance_DeletesItAndWaitsUntilItIsGone()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");

        var result = await Harness.Provider.TerminateServerAsync(
            Terminate(ProviderHarness.Reference(instance)),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Empty(Harness.Cloud.Instances);
        Assert.Equal(1, Harness.Clock.Pauses);
    }

    /// <summary>
    /// A terminate clears the marks of the deleted instance, so the plugin store holds nothing of it.
    /// </summary>
    [Fact]
    public async Task Terminate_MarkedInstance_ClearsItsMarks()
    {
        var instance = Harness.Cloud.AddInstance("web-0142", "offline");
        await Harness.MarkAsync(instance, LinodeMark.Suspended);
        await Harness.MarkAsync(instance, LinodeMark.WasRunning);

        var result = await Harness.Provider.TerminateServerAsync(
            Terminate(ProviderHarness.Reference(instance)),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.False(await Harness.IsMarkedAsync(instance, LinodeMark.Suspended));
        Assert.False(await Harness.IsMarkedAsync(instance, LinodeMark.WasRunning));
    }

    /// <summary>
    /// An instance the platform itself answers is not there is already terminated.
    /// </summary>
    [Fact]
    public async Task Terminate_InstanceTheCloudDoesNotHold_IsAlreadyApplied()
    {
        var result = await Harness.Provider.TerminateServerAsync(Terminate("999999"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(1, Harness.Cloud.Count(HttpMethod.Delete, "linode/instances/999999"));
    }

    /// <summary>
    /// A reference the host never got from this plugin is already terminated, and nothing is sent.
    /// </summary>
    /// <param name="reference">The reference, or <see langword="null"/> for none.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("web-0142")]
    [InlineData("0042")]
    public async Task Terminate_ReferenceThatIsNotAnId_IsAlreadyAppliedWithoutARequest(string? reference)
    {
        var result = await Harness.Provider.TerminateServerAsync(Terminate(reference), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Empty(Harness.Cloud.Requests);
    }

    /// <summary>
    /// A not found answer that is not the platform's own, one of a proxy in front of it or one with another reason, is
    /// never taken for a deleted instance: the instance may still exist and be billed, so the call throws.
    /// </summary>
    /// <param name="body">The body of the answer.</param>
    [Theory]
    [InlineData("")]
    [InlineData("<html><body>404 Not Found</body></html>")]
    [InlineData("{\"errors\":[{\"reason\":\"Linode not found\"}]}")]
    [InlineData("{\"errors\":[{\"reason\":\"Not found\"},{\"reason\":\"Not found\"}]}")]
    [InlineData("{\"errors\":[{\"field\":\"x\"}]}")]
    [InlineData("{\"errors\":[]}")]
    [InlineData("{\"error\":\"Not found\"}")]
    [InlineData("[\"errors\"]")]
    public async Task Terminate_NotFoundThatIsNotTheCloudsOwn_Throws(string body)
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        Harness.Cloud.Override = request => request.Method == HttpMethod.Delete
            ? new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new StringContent(body) }
            : null;

        await Assert.ThrowsAsync<LinodeApiException>(
            () => Harness.Provider.TerminateServerAsync(
                Terminate(ProviderHarness.Reference(instance)),
                CancellationToken.None));

        Assert.Single(Harness.Cloud.Instances);
    }

    /// <summary>
    /// A token that may not delete is a refusal, and the instance is still there.
    /// </summary>
    [Fact]
    public async Task Terminate_ForbiddenToken_IsRefusedWithAccessDenied()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        Harness.Cloud.Override = request => request.Method == HttpMethod.Delete
            ? FakeLinode.Error(HttpStatusCode.Forbidden)
            : null;

        var result = await Harness.Provider.TerminateServerAsync(
            Terminate(ProviderHarness.Reference(instance)),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
        Assert.Single(Harness.Cloud.Instances);
    }

    /// <summary>
    /// A delete the platform accepts but does not carry out within ninety seconds on the clock is thrown, never
    /// counted as done.
    /// </summary>
    [Fact]
    public async Task Terminate_InstanceStaysAfterTheDelete_ThrowsAfterTheBoundedWait()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        Harness.Cloud.ActionPolls = 1000;

        var thrown = await Assert.ThrowsAsync<LinodeApiException>(
            () => Harness.Provider.TerminateServerAsync(
                Terminate(ProviderHarness.Reference(instance)),
                CancellationToken.None));

        Assert.Equal(LinodeApiFailureKind.Unsettled, thrown.Kind);
        Assert.Equal(30, Harness.Clock.Pauses);
        Assert.Equal(TimeSpan.FromSeconds(90), Harness.Clock.Elapsed);
        Assert.Single(Harness.Cloud.Instances);
    }

    /// <summary>
    /// A rebuild sends the image and the password in the body, waits through the read that still shows the instance as
    /// it was and the one that shows it rebuilding, and answers no generated password.
    /// </summary>
    [Fact]
    public async Task Rebuild_RunningInstance_AppliesTheImageAndThePassword()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");

        var result = await Harness.Provider.RebuildServerAsync(
            Rebuild(instance, "linode/debian12", "Another-pass-5521"),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Null(result.Value!.GeneratedPassword);
        Assert.Equal("linode/debian12", instance.Image);
        Assert.Equal("Another-pass-5521", instance.RootPassword);
        Assert.Equal(1, Harness.Cloud.Count(HttpMethod.Post, $"linode/instances/{instance.Id}/rebuild"));
        Assert.Equal(2, Harness.Clock.Pauses);
    }

    /// <summary>
    /// A rebuild with a key sends it to be authorized for root.
    /// </summary>
    [Fact]
    public async Task Rebuild_WithAKey_AuthorizesTheKey()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        const string key = "ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAAISAMPLEKEYONLY owner@example.test";

        var result = await Harness.Provider.RebuildServerAsync(
            Rebuild(instance, "linode/debian12", sshKey: key),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(new[] { key }, instance.AuthorizedKeys);
    }

    /// <summary>
    /// A rebuild without a key sends no key member.
    /// </summary>
    [Fact]
    public async Task Rebuild_WithoutAKey_AuthorizesNothing()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");

        await Harness.Provider.RebuildServerAsync(Rebuild(instance, "linode/debian12"), CancellationToken.None);

        Assert.Null(instance.AuthorizedKeys);
    }

    /// <summary>
    /// A key that is not one OpenSSH key is refused with Other before the rebuild is sent.
    /// </summary>
    [Fact]
    public async Task Rebuild_KeyThatIsNotAnOpenSshKey_IsRefusedAndSendsNoRebuild()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");

        var result = await Harness.Provider.RebuildServerAsync(
            Rebuild(instance, "linode/debian12", sshKey: "ssh-rsa AAAA\nruncmd: [reboot]"),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Equal(0, Harness.Cloud.Count(HttpMethod.Post, $"linode/instances/{instance.Id}/rebuild"));
    }

    /// <summary>
    /// A rebuild the platform never shows is thrown after ninety seconds on the clock, because the plugin cannot tell
    /// it from a rebuild that did not happen.
    /// </summary>
    [Fact]
    public async Task Rebuild_ChangeNeverShows_Throws()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        Harness.Cloud.StaleReads = 1000;

        var thrown = await Assert.ThrowsAsync<LinodeApiException>(
            () => Harness.Provider.RebuildServerAsync(Rebuild(instance, "linode/debian12"), CancellationToken.None));

        Assert.Equal(LinodeApiFailureKind.Unsettled, thrown.Kind);
        Assert.Equal(TimeSpan.FromSeconds(90), Harness.Clock.Elapsed);
    }

    /// <summary>
    /// An image that cannot be installed is refused as unknown and nothing is erased.
    /// </summary>
    /// <param name="image">The image id.</param>
    [Theory]
    [InlineData("")]
    [InlineData("ubuntu")]
    [InlineData("private/12345")]
    [InlineData("linode/centos7")]
    public async Task Rebuild_ImageThatCannotBeInstalled_IsRefusedWithImageUnknown(string image)
    {
        var instance = Harness.Cloud.AddInstance("web-0142");

        var result = await Harness.Provider.RebuildServerAsync(Rebuild(instance, image), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.ImageUnknown, result.Reason);
        Assert.Equal(0, Harness.Cloud.Requests.Count(request => request.Method != HttpMethod.Get));
    }

    /// <summary>
    /// A password outside the platform's length limits is refused and nothing is erased.
    /// </summary>
    /// <param name="password">The password.</param>
    [Theory]
    [InlineData("short")]
    [InlineData("sixsix")]
    public async Task Rebuild_PasswordOutsideTheLimits_IsRefusedWithPasswordRejected(string password)
    {
        var instance = Harness.Cloud.AddInstance("web-0142");

        var result = await Harness.Provider.RebuildServerAsync(
            Rebuild(instance, "linode/debian12", password),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.PasswordRejected, result.Reason);
        Assert.Equal(0, Harness.Cloud.Requests.Count(request => request.Method != HttpMethod.Get));
    }

    /// <summary>
    /// A suspended instance is not rebuilt.
    /// </summary>
    [Fact]
    public async Task Rebuild_SuspendedInstance_IsRefusedWithAccessDenied()
    {
        var instance = Harness.Cloud.AddInstance("web-0142", "offline");
        await Harness.MarkAsync(instance, LinodeMark.Suspended);

        var result = await Harness.Provider.RebuildServerAsync(
            Rebuild(instance, "linode/debian12"),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
        Assert.Equal(0, Harness.Cloud.Count(HttpMethod.Post, $"linode/instances/{instance.Id}/rebuild"));
    }

    /// <summary>
    /// A rebuild repeats the work every time it is asked, as the contract says.
    /// </summary>
    [Fact]
    public async Task Rebuild_Repeated_RebuildsEveryTime()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");

        await Harness.Provider.RebuildServerAsync(Rebuild(instance, "linode/debian12"), CancellationToken.None);
        await Harness.Provider.RebuildServerAsync(Rebuild(instance, "linode/debian12"), CancellationToken.None);

        Assert.Equal(2, Harness.Cloud.Count(HttpMethod.Post, $"linode/instances/{instance.Id}/rebuild"));
    }

    /// <summary>
    /// A rebuild that is logged names the service id only.
    /// </summary>
    [Fact]
    public async Task Rebuild_Success_LogsTheServiceIdOnly()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");

        await Harness.Provider.RebuildServerAsync(Rebuild(instance, "linode/debian12"), CancellationToken.None);

        var line = Assert.Single(Harness.Log.Entries, entry => entry.Level == LogLevel.Information);
        Assert.Equal("Linode instance of service 42 rebuilt.", line.Text);
    }
}
