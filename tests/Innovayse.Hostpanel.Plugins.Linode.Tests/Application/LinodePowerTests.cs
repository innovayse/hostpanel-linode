using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Linode.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Linode.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Linode.Tests.Support;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Linode.Tests.Application;

/// <summary>
/// Start, stop, reboot, suspend and unsuspend: the state is read first, a repeat is a success, and a suspended instance
/// is kept off.
/// </summary>
public sealed class LinodePowerTests
{
    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// Builds a suspend context for an instance.
    /// </summary>
    /// <param name="instance">The instance.</param>
    /// <returns>The context.</returns>
    private static PanelSuspendContext Suspend(FakeInstance instance)
    {
        var service = ProviderHarness.Service(ProviderHarness.Reference(instance));
        return new PanelSuspendContext(ProviderHarness.Server(), service, "overdue");
    }

    /// <summary>
    /// Starting an instance that is off boots it and waits until the platform shows it running.
    /// </summary>
    [Fact]
    public async Task Start_OfflineInstance_BootsAndWaitsForIt()
    {
        var instance = Harness.Cloud.AddInstance("web-0142", "offline");
        Harness.Cloud.ActionPolls = 2;

        var result = await Harness.Provider.StartServerAsync(ProviderHarness.On(instance), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal("running", instance.Status);
        Assert.Equal(2, Harness.Clock.Pauses);
    }

    /// <summary>
    /// A running instance is not booted again.
    /// </summary>
    [Fact]
    public async Task Start_RunningInstance_IsAlreadyApplied()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");

        var result = await Harness.Provider.StartServerAsync(ProviderHarness.On(instance), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(0, Harness.Cloud.Count(HttpMethod.Post, $"linode/instances/{instance.Id}/boot"));
    }

    /// <summary>
    /// A suspended instance is refused with AccessDenied and nothing is sent to start it.
    /// </summary>
    [Fact]
    public async Task Start_SuspendedInstance_IsRefusedWithAccessDenied()
    {
        var instance = Harness.Cloud.AddInstance("web-0142", "offline");
        await Harness.MarkAsync(instance, LinodeMark.Suspended);

        var result = await Harness.Provider.StartServerAsync(ProviderHarness.On(instance), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
        Assert.Equal(0, Harness.Cloud.Count(HttpMethod.Post, $"linode/instances/{instance.Id}/boot"));
    }

    /// <summary>
    /// An instance that is still being changed is thrown, not acted on, so the host retries when it has settled.
    /// </summary>
    /// <param name="status">The status of the instance.</param>
    [Theory]
    [InlineData("booting")]
    [InlineData("busy")]
    [InlineData("shutting_down")]
    [InlineData("surprise")]
    public async Task Start_InstanceThatIsNotSettled_Throws(string status)
    {
        var instance = Harness.Cloud.AddInstance("web-0142", status);

        var thrown = await Assert.ThrowsAsync<LinodeApiException>(
            () => Harness.Provider.StartServerAsync(ProviderHarness.On(instance), CancellationToken.None));

        Assert.Equal(LinodeApiFailureKind.Unsettled, thrown.Kind);
        Assert.Equal(0, Harness.Cloud.Count(HttpMethod.Post, $"linode/instances/{instance.Id}/boot"));
    }

    /// <summary>
    /// A boot that the platform does not show within the bounded wait is thrown after ninety seconds on the clock.
    /// </summary>
    [Fact]
    public async Task Start_NeverShownRunning_ThrowsAfterTheBoundedWait()
    {
        var instance = Harness.Cloud.AddInstance("web-0142", "offline");
        Harness.Cloud.ActionPolls = 1000;

        var thrown = await Assert.ThrowsAsync<LinodeApiException>(
            () => Harness.Provider.StartServerAsync(ProviderHarness.On(instance), CancellationToken.None));

        Assert.Equal(LinodeApiFailureKind.Unsettled, thrown.Kind);
        Assert.Equal(30, Harness.Clock.Pauses);
        Assert.Equal(TimeSpan.FromSeconds(90), Harness.Clock.Elapsed);
    }

    /// <summary>
    /// A reference that is not an instance id is an instance the platform does not hold.
    /// </summary>
    /// <param name="reference">The reference.</param>
    [Theory]
    [InlineData("0")]
    [InlineData("0042")]
    [InlineData("00000000-0000-4000-8000-000000000001")]
    public async Task Start_ReferenceThatIsNotAnId_IsNotFoundWithoutARequest(string reference)
    {
        var context = new PanelAccountContext(ProviderHarness.Server(), ProviderHarness.Service(reference));

        var result = await Harness.Provider.StartServerAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
        Assert.Empty(Harness.Cloud.Requests);
    }

    /// <summary>
    /// Stopping a running instance shuts it down and waits until the platform shows it off.
    /// </summary>
    [Fact]
    public async Task Stop_RunningInstance_ShutsDownAndWaitsForIt()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");

        var result = await Harness.Provider.StopServerAsync(ProviderHarness.On(instance), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal("offline", instance.Status);
        Assert.Equal(1, Harness.Clock.Pauses);
    }

    /// <summary>
    /// An instance that is off is not shut down again.
    /// </summary>
    /// <param name="status">The status word of an instance that is off.</param>
    [Theory]
    [InlineData("offline")]
    [InlineData("stopped")]
    public async Task Stop_InstanceThatIsOff_IsAlreadyApplied(string status)
    {
        var instance = Harness.Cloud.AddInstance("web-0142", status);

        var result = await Harness.Provider.StopServerAsync(ProviderHarness.On(instance), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(0, Harness.Cloud.Count(HttpMethod.Post, $"linode/instances/{instance.Id}/shutdown"));
    }

    /// <summary>
    /// A reboot of a running instance is sent once and does not wait.
    /// </summary>
    [Fact]
    public async Task Reboot_RunningInstance_RestartsWithoutWaiting()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");

        var result = await Harness.Provider.RebootServerAsync(ProviderHarness.On(instance), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(1, Harness.Cloud.Count(HttpMethod.Post, $"linode/instances/{instance.Id}/reboot"));
        Assert.Equal(0, Harness.Clock.Pauses);
    }

    /// <summary>
    /// A reboot repeats the work every time it is asked.
    /// </summary>
    [Fact]
    public async Task Reboot_Repeated_RestartsEveryTime()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");

        await Harness.Provider.RebootServerAsync(ProviderHarness.On(instance), CancellationToken.None);
        await Harness.Provider.RebootServerAsync(ProviderHarness.On(instance), CancellationToken.None);

        Assert.Equal(2, Harness.Cloud.Count(HttpMethod.Post, $"linode/instances/{instance.Id}/reboot"));
    }

    /// <summary>
    /// An instance that is off is started, not restarted, so the reboot is refused with Other.
    /// </summary>
    [Fact]
    public async Task Reboot_OfflineInstance_IsRefusedWithOther()
    {
        var instance = Harness.Cloud.AddInstance("web-0142", "offline");

        var result = await Harness.Provider.RebootServerAsync(ProviderHarness.On(instance), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Equal(0, Harness.Cloud.Count(HttpMethod.Post, $"linode/instances/{instance.Id}/reboot"));
    }

    /// <summary>
    /// A suspended instance is not rebooted.
    /// </summary>
    [Fact]
    public async Task Reboot_SuspendedInstance_IsRefusedWithAccessDenied()
    {
        var instance = Harness.Cloud.AddInstance("web-0142", "offline");
        await Harness.MarkAsync(instance, LinodeMark.Suspended);

        var result = await Harness.Provider.RebootServerAsync(ProviderHarness.On(instance), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
    }

    /// <summary>
    /// A suspension marks the instance in the plugin store first and shuts it down second, and writes no tag, so a
    /// client cannot start it between the two steps and no tag of the instance is replaced.
    /// </summary>
    [Fact]
    public async Task Suspend_RunningInstance_MarksBeforeItShutsDownAndLeavesTheTagsAlone()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        instance.Tags.Add("customer-tag");

        var result = await Harness.Provider.SuspendServerAsync(Suspend(instance), CancellationToken.None);

        var changes = Harness.Cloud.Requests.Where(request => request.Method != HttpMethod.Get).ToList();
        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Single(changes);
        Assert.EndsWith("/shutdown", changes[0].Path, StringComparison.Ordinal);
        Assert.True(await Harness.IsMarkedAsync(instance, LinodeMark.Suspended));
        Assert.False(await Harness.IsMarkedAsync(instance, LinodeMark.Suspended));
        Assert.Equal(new[] { "hostpanel-service-42", "customer-tag" }, instance.Tags);
        Assert.Equal("offline", instance.Status);
    }

    /// <summary>
    /// An instance that is off is only marked.
    /// </summary>
    [Fact]
    public async Task Suspend_OfflineInstance_OnlyMarks()
    {
        var instance = Harness.Cloud.AddInstance("web-0142", "offline");

        var result = await Harness.Provider.SuspendServerAsync(Suspend(instance), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.True(await Harness.IsMarkedAsync(instance, LinodeMark.Suspended));
        Assert.Equal(0, Harness.Cloud.Count(HttpMethod.Post, $"linode/instances/{instance.Id}/shutdown"));
    }

    /// <summary>
    /// A suspension whose shutdown failed leaves the mark in place, and the retry finishes the shutdown.
    /// </summary>
    [Fact]
    public async Task Suspend_ShutdownFailsOnce_RetryFinishesTheShutdown()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        Harness.Cloud.Override = request => request.Path.EndsWith("/shutdown", StringComparison.Ordinal)
            ? FakeLinode.Error(HttpStatusCode.InternalServerError)
            : null;
        await Assert.ThrowsAsync<LinodeApiException>(
            () => Harness.Provider.SuspendServerAsync(Suspend(instance), CancellationToken.None));
        Harness.Cloud.Override = null;

        var retry = await Harness.Provider.SuspendServerAsync(Suspend(instance), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, retry.Outcome);
        Assert.Equal("offline", instance.Status);
        Assert.True(await Harness.IsMarkedAsync(instance, LinodeMark.Suspended));
    }

    /// <summary>
    /// Lifting a suspension clears the mark only, leaves the tags alone, and does not boot the instance.
    /// </summary>
    [Fact]
    public async Task Unsuspend_SuspendedInstance_ClearsTheMarkAndLeavesItOff()
    {
        var instance = Harness.Cloud.AddInstance("web-0142", "offline");
        await Harness.MarkAsync(instance, LinodeMark.Suspended);
        instance.Tags.Add("customer-tag");

        var result = await Harness.Provider.UnsuspendServerAsync(ProviderHarness.On(instance), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(new[] { "hostpanel-service-42", "customer-tag" }, instance.Tags);
        Assert.Equal("offline", instance.Status);
        Assert.Equal(0, Harness.Cloud.Count(HttpMethod.Post, $"linode/instances/{instance.Id}/boot"));
    }

    /// <summary>
    /// An instance that is not suspended is already unsuspended.
    /// </summary>
    [Fact]
    public async Task Unsuspend_InstanceThatIsNotSuspended_IsAlreadyApplied()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");

        var result = await Harness.Provider.UnsuspendServerAsync(ProviderHarness.On(instance), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
    }

    /// <summary>
    /// A power change is logged with the service id and nothing else about the instance.
    /// </summary>
    [Fact]
    public async Task Stop_Success_LogsTheServiceIdOnly()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");

        await Harness.Provider.StopServerAsync(ProviderHarness.On(instance), CancellationToken.None);

        var line = Assert.Single(Harness.Log.Entries, entry => entry.Level == LogLevel.Information);
        Assert.Equal("Linode instance of service 42 shut down.", line.Text);
    }
}
