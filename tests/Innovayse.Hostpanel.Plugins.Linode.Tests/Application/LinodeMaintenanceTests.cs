using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Linode.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Linode.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Linode.Tests.Support;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Linode.Tests.Application;

/// <summary>
/// The plan change and the root password reset, which take a running instance off for a while: the mark is set in
/// the plugin store first, and the running state is restored at the end, on a retry and after a refusal.
/// </summary>
public sealed class LinodeMaintenanceTests
{
    /// <summary>
    /// A password that is within the length limits and that the fake platform's strength check refuses; synthetic.
    /// </summary>
    private const string WeakPassword = "Weak-pass-1111";

    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// Builds a plan change context for an instance.
    /// </summary>
    /// <param name="instance">The instance.</param>
    /// <param name="plan">The id of the plan.</param>
    /// <returns>The context.</returns>
    private static PanelChangePackageContext ChangePlan(FakeInstance instance, string plan)
    {
        return new PanelChangePackageContext(
            ProviderHarness.Server(),
            ProviderHarness.Service(ProviderHarness.Reference(instance)),
            new PanelPackage(plan));
    }

    /// <summary>
    /// Builds a password reset context for an instance.
    /// </summary>
    /// <param name="instance">The instance.</param>
    /// <param name="password">The new password.</param>
    /// <returns>The context.</returns>
    private static PanelChangePasswordContext Reset(FakeInstance instance, string password = "New-pass-4417")
    {
        var context = ProviderHarness.On(instance);
        return new PanelChangePasswordContext(context.Server, context.Service, password);
    }

    /// <summary>
    /// A move of a running instance sets the mark first, resizes, and ends running with the mark cleared and the tags of
    /// the instance untouched: the plugin sends no tag write.
    /// </summary>
    [Fact]
    public async Task ChangePlan_RunningInstance_MarksFirstMovesAndRestoresTheState()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        instance.Tags.Add("customer-tag");

        var result = await Harness.Provider.ChangePlanAsync(
            ChangePlan(instance, "g6-standard-4"),
            CancellationToken.None);

        var changes = Harness.Cloud.Requests.Where(request => request.Method != HttpMethod.Get).ToList();
        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Single(changes);
        Assert.EndsWith("/resize", changes[0].Path, StringComparison.Ordinal);
        Assert.Contains("\"type\":\"g6-standard-4\"", changes[0].Body, StringComparison.Ordinal);
        Assert.Contains("\"allow_auto_disk_resize\":true", changes[0].Body, StringComparison.Ordinal);
        Assert.False(await Harness.IsMarkedAsync(instance, LinodeMark.WasRunning));
        Assert.Equal("g6-standard-4", instance.Plan);
        Assert.Equal("running", instance.Status);
        Assert.Equal(new[] { "hostpanel-service-42", "customer-tag" }, instance.Tags);
    }

    /// <summary>
    /// A platform that boots the instance itself after the resize is not raced: the plugin sends no boot of its own.
    /// </summary>
    [Fact]
    public async Task ChangePlan_PlatformBootsTheInstance_SendsNoBootOfItsOwn()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");

        var result = await Harness.Provider.ChangePlanAsync(
            ChangePlan(instance, "g6-standard-4"),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal("running", instance.Status);
        Assert.Equal(0, Harness.Cloud.Count(HttpMethod.Post, $"linode/instances/{instance.Id}/boot"));
        Assert.False(await Harness.IsMarkedAsync(instance, LinodeMark.WasRunning));
    }

    /// <summary>
    /// A platform that leaves the instance off after the resize is waited for, then thrown as unsettled with the mark
    /// kept, and the retry boots the instance and takes the mark off.
    /// </summary>
    [Fact]
    public async Task ChangePlan_PlatformLeavesTheInstanceOff_RetryBootsIt()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        Harness.Cloud.ResizeBoots = false;
        var thrown = await Assert.ThrowsAsync<LinodeApiException>(
            () => Harness.Provider.ChangePlanAsync(ChangePlan(instance, "g6-standard-4"), CancellationToken.None));
        Assert.Equal(LinodeApiFailureKind.Unsettled, thrown.Kind);
        Assert.Equal("offline", instance.Status);
        Assert.True(await Harness.IsMarkedAsync(instance, LinodeMark.WasRunning));

        var retry = await Harness.Provider.ChangePlanAsync(
            ChangePlan(instance, "g6-standard-4"),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, retry.Outcome);
        Assert.Equal("running", instance.Status);
        Assert.Equal(1, Harness.Cloud.Count(HttpMethod.Post, $"linode/instances/{instance.Id}/boot"));
        Assert.False(await Harness.IsMarkedAsync(instance, LinodeMark.WasRunning));
    }

    /// <summary>
    /// A platform that shows the new plan while the instance still runs does not end the plan change early: the plugin
    /// waits until it has seen the instance migrate, so it neither throws for an instance that is still moving nor
    /// takes the mark off before the move is over.
    /// </summary>
    [Fact]
    public async Task ChangePlan_PlatformShowsTheNewPlanBeforeTheInstanceMigrates_WaitsForTheMoveAndRestoresTheState()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        Harness.Cloud.ResizeLeadReads = 1;

        var result = await Harness.Provider.ChangePlanAsync(
            ChangePlan(instance, "g6-standard-4"),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal("g6-standard-4", instance.Plan);
        Assert.Equal("running", instance.Status);
        Assert.False(await Harness.IsMarkedAsync(instance, LinodeMark.WasRunning));
        Assert.Equal(0, Harness.Cloud.Count(HttpMethod.Post, $"linode/instances/{instance.Id}/boot"));
        Assert.Equal(Harness.Cloud.ResizeLeadReads + Harness.Cloud.ActionPolls, Harness.Clock.Pauses);
    }

    /// <summary>
    /// An instance that was off is not marked and stays off.
    /// </summary>
    [Fact]
    public async Task ChangePlan_OfflineInstance_StaysOffAndIsNotMarked()
    {
        var instance = Harness.Cloud.AddInstance("web-0142", "offline");

        var result = await Harness.Provider.ChangePlanAsync(
            ChangePlan(instance, "g6-standard-4"),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal("offline", instance.Status);
        Assert.Equal(0, Harness.Cloud.Count(HttpMethod.Post, $"linode/instances/{instance.Id}/boot"));
    }

    /// <summary>
    /// A resize that fails leaves the mark on the instance, and the retry resizes, brings the instance back and takes
    /// the mark off.
    /// </summary>
    [Fact]
    public async Task ChangePlan_ResizeFailsOnce_RetryRestoresTheRunningState()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        Harness.Cloud.Override = request => request.Path.EndsWith("/resize", StringComparison.Ordinal)
            ? FakeLinode.Error(HttpStatusCode.InternalServerError)
            : null;
        await Assert.ThrowsAsync<LinodeApiException>(
            () => Harness.Provider.ChangePlanAsync(ChangePlan(instance, "g6-standard-4"), CancellationToken.None));
        Assert.True(await Harness.IsMarkedAsync(instance, LinodeMark.WasRunning));
        Harness.Cloud.Override = null;

        var retry = await Harness.Provider.ChangePlanAsync(
            ChangePlan(instance, "g6-standard-4"),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, retry.Outcome);
        Assert.Equal("g6-standard-4", instance.Plan);
        Assert.Equal("running", instance.Status);
        Assert.False(await Harness.IsMarkedAsync(instance, LinodeMark.WasRunning));
    }

    /// <summary>
    /// A retry that finds the instance on the plan, off and marked, boots it and takes the mark off without resizing.
    /// </summary>
    [Fact]
    public async Task ChangePlan_RetryFindsTheInstanceOnThePlanOffAndMarked_BootsIt()
    {
        var instance = Harness.Cloud.AddInstance("web-0142", "offline", plan: "g6-standard-4");
        await Harness.MarkAsync(instance, LinodeMark.WasRunning);

        var result = await Harness.Provider.ChangePlanAsync(
            ChangePlan(instance, "g6-standard-4"),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal("running", instance.Status);
        Assert.False(await Harness.IsMarkedAsync(instance, LinodeMark.WasRunning));
        Assert.Equal(0, Harness.Cloud.Count(HttpMethod.Post, $"linode/instances/{instance.Id}/resize"));
    }

    /// <summary>
    /// A resize the platform refuses cleanly leaves the instance running and the mark off again.
    /// </summary>
    [Fact]
    public async Task ChangePlan_ResizeRefused_TakesTheMarkOffAndAnswersTheRefusal()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        Harness.Cloud.Override = request => request.Path.EndsWith("/resize", StringComparison.Ordinal)
            ? FakeLinode.Error(HttpStatusCode.Forbidden)
            : null;

        var result = await Harness.Provider.ChangePlanAsync(
            ChangePlan(instance, "g6-standard-4"),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
        Assert.Equal("running", instance.Status);
        Assert.False(await Harness.IsMarkedAsync(instance, LinodeMark.WasRunning));
    }

    /// <summary>
    /// An instance already on the plan is already moved, and nothing is sent.
    /// </summary>
    [Fact]
    public async Task ChangePlan_SamePlan_IsAlreadyApplied()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");

        var result = await Harness.Provider.ChangePlanAsync(
            ChangePlan(instance, "g6-nanode-1"),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(0, Harness.Cloud.Requests.Count(request => request.Method != HttpMethod.Get));
    }

    /// <summary>
    /// An instance that is still changing state is not reported as moved before it has settled.
    /// </summary>
    [Fact]
    public async Task ChangePlan_SamePlanWhileMigrating_Throws()
    {
        var instance = Harness.Cloud.AddInstance("web-0142", "migrating");

        await Assert.ThrowsAsync<LinodeApiException>(
            () => Harness.Provider.ChangePlanAsync(ChangePlan(instance, "g6-nanode-1"), CancellationToken.None));
    }

    /// <summary>
    /// A plan with a smaller disk is refused, because the plugin never shrinks a disk.
    /// </summary>
    [Fact]
    public async Task ChangePlan_SmallerDisk_IsRefusedWithOther()
    {
        var instance = Harness.Cloud.AddInstance("web-0142", plan: "g6-standard-4");

        var result = await Harness.Provider.ChangePlanAsync(
            ChangePlan(instance, "g6-nanode-1"),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Equal(0, Harness.Cloud.Requests.Count(request => request.Method != HttpMethod.Get));
    }

    /// <summary>
    /// A plan that does not exist, is sold out or is not in stock in the region of the instance is refused as unknown.
    /// </summary>
    /// <param name="plan">The id of the plan.</param>
    [Theory]
    [InlineData("g6-unknown-9")]
    [InlineData("g6-standard-1")]
    [InlineData("g6-dedicated-2")]
    public async Task ChangePlan_PlanThatCannotBeOrdered_IsRefusedWithPackageUnknown(string plan)
    {
        var instance = Harness.Cloud.AddInstance("web-0142");

        var result = await Harness.Provider.ChangePlanAsync(ChangePlan(instance, plan), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.PackageUnknown, result.Reason);
        Assert.Equal(0, Harness.Cloud.Requests.Count(request => request.Method != HttpMethod.Get));
    }

    /// <summary>
    /// The stock of the region of the instance decides, not the region of the settings.
    /// </summary>
    [Fact]
    public async Task ChangePlan_PlanOfTheRegionOfTheInstance_IsOrderable()
    {
        var instance = Harness.Cloud.AddInstance("web-0142", plan: "g6-nanode-1");
        instance.Region = "eu-west";

        var result = await Harness.Provider.ChangePlanAsync(
            ChangePlan(instance, "g6-standard-1"),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal("g6-standard-1", instance.Plan);
    }

    /// <summary>
    /// A suspended instance is not moved.
    /// </summary>
    [Fact]
    public async Task ChangePlan_SuspendedInstance_IsRefusedWithAccessDenied()
    {
        var instance = Harness.Cloud.AddInstance("web-0142", "offline");
        await Harness.MarkAsync(instance, LinodeMark.Suspended);

        var result = await Harness.Provider.ChangePlanAsync(
            ChangePlan(instance, "g6-standard-2"),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
    }

    /// <summary>
    /// A completed plan change is logged with the service id and nothing else about the instance.
    /// </summary>
    [Fact]
    public async Task ChangePlan_Success_LogsTheServiceIdOnly()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");

        await Harness.Provider.ChangePlanAsync(ChangePlan(instance, "g6-standard-2"), CancellationToken.None);

        var line = Assert.Single(Harness.Log.Entries, entry => entry.Level == LogLevel.Information);
        Assert.Equal("Linode instance of service 42 moved to another plan.", line.Text);
    }

    /// <summary>
    /// A password reset of a running instance marks it, shuts it down, sets the password on the instance, boots it
    /// again and takes the mark off.
    /// </summary>
    [Fact]
    public async Task ResetRootPassword_RunningInstance_ShutsDownSetsThePasswordAndRestoresTheState()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");

        var result = await Harness.Provider.ResetRootPasswordAsync(Reset(instance), CancellationToken.None);

        var changes = Harness.Cloud.Requests
            .Where(request => request.Method != HttpMethod.Get)
            .Select(request => request.Path)
            .ToList();
        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Null(result.Value!.GeneratedPassword);
        Assert.Equal("New-pass-4417", instance.RootPassword);
        Assert.Equal("running", instance.Status);
        Assert.False(await Harness.IsMarkedAsync(instance, LinodeMark.WasRunning));
        Assert.Equal(
            new[]
            {
                $"/v4/linode/instances/{instance.Id}",
                $"/v4/linode/instances/{instance.Id}/shutdown",
                $"/v4/linode/instances/{instance.Id}/password",
                $"/v4/linode/instances/{instance.Id}/boot",
                $"/v4/linode/instances/{instance.Id}",
            },
            changes);
    }

    /// <summary>
    /// A password reset of an instance that is off sets the password and leaves it off.
    /// </summary>
    [Fact]
    public async Task ResetRootPassword_OfflineInstance_SetsThePasswordAndLeavesItOff()
    {
        var instance = Harness.Cloud.AddInstance("web-0142", "offline");

        var result = await Harness.Provider.ResetRootPasswordAsync(Reset(instance), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal("offline", instance.Status);
        Assert.Equal("New-pass-4417", instance.RootPassword);
    }

    /// <summary>
    /// A reset that keeps throwing after the instance went off brings the instance back to the running state with the
    /// mark off, and then throws the same failure.
    /// </summary>
    [Fact]
    public async Task ResetRootPassword_KeepsThrowingAfterShutdown_RestoresTheRunningStateAndRethrows()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        Harness.Cloud.Override = request => request.Path.EndsWith("/password", StringComparison.Ordinal)
            ? FakeLinode.Error(HttpStatusCode.ServiceUnavailable)
            : null;

        var thrown = await Assert.ThrowsAsync<LinodeApiException>(
            () => Harness.Provider.ResetRootPasswordAsync(Reset(instance), CancellationToken.None));

        Assert.Equal(LinodeApiFailureKind.ServerError, thrown.Kind);
        Assert.Equal("running", instance.Status);
        Assert.False(await Harness.IsMarkedAsync(instance, LinodeMark.WasRunning));
        Assert.Equal(1, Harness.Cloud.Count(HttpMethod.Post, $"linode/instances/{instance.Id}/boot"));
        Assert.Null(instance.RootPassword);
    }

    /// <summary>
    /// A reset that throws after the instance went off, with a restore that fails too, throws the failure of the reset
    /// and leaves the mark on the instance, and the retry finishes the reset and brings the instance back.
    /// </summary>
    [Fact]
    public async Task ResetRootPassword_RestoreFailsToo_ThrowsTheResetFailureAndTheRetryRestores()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        Harness.Cloud.Override = request => request.Path switch
        {
            var path when path.EndsWith("/password", StringComparison.Ordinal) =>
                FakeLinode.Error(HttpStatusCode.ServiceUnavailable),
            var path when path.EndsWith("/boot", StringComparison.Ordinal) =>
                FakeLinode.Error(HttpStatusCode.TooManyRequests),
            _ => null,
        };
        var thrown = await Assert.ThrowsAsync<LinodeApiException>(
            () => Harness.Provider.ResetRootPasswordAsync(Reset(instance), CancellationToken.None));
        Assert.Equal(LinodeApiFailureKind.ServerError, thrown.Kind);
        Assert.Equal("offline", instance.Status);
        Assert.True(await Harness.IsMarkedAsync(instance, LinodeMark.WasRunning));
        Harness.Cloud.Override = null;

        var retry = await Harness.Provider.ResetRootPasswordAsync(Reset(instance), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, retry.Outcome);
        Assert.Equal("running", instance.Status);
        Assert.False(await Harness.IsMarkedAsync(instance, LinodeMark.WasRunning));
        Assert.Equal("New-pass-4417", instance.RootPassword);
    }

    /// <summary>
    /// A password the platform refuses cleanly leaves the instance running again, with the mark off.
    /// </summary>
    [Fact]
    public async Task ResetRootPassword_RefusedByThePlatform_RestoresTheStateAndAnswersTheRefusal()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        Harness.Cloud.Override = request => request.Path.EndsWith("/password", StringComparison.Ordinal)
            ? FakeLinode.Error(HttpStatusCode.Forbidden)
            : null;

        var result = await Harness.Provider.ResetRootPasswordAsync(Reset(instance), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
        Assert.Equal("running", instance.Status);
        Assert.False(await Harness.IsMarkedAsync(instance, LinodeMark.WasRunning));
    }

    /// <summary>
    /// A password outside the length limits the plugin applies to a reset, too short or too long, is refused before
    /// anything is changed, so a running instance is not shut down for it.
    /// </summary>
    /// <param name="length">The length of the password.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(129)]
    public async Task ResetRootPassword_PasswordOutsideTheLimits_IsRefusedWithPasswordRejected(int length)
    {
        var instance = Harness.Cloud.AddInstance("web-0142");

        var result = await Harness.Provider.ResetRootPasswordAsync(
            Reset(instance, new string('p', length)),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.PasswordRejected, result.Reason);
        Assert.Equal(0, Harness.Cloud.Requests.Count(request => request.Method != HttpMethod.Get));
    }

    /// <summary>
    /// A password of exactly the shortest or the longest length the plugin applies is not refused for its length.
    /// </summary>
    /// <param name="length">The length of the password.</param>
    [Theory]
    [InlineData(7)]
    [InlineData(128)]
    public async Task ResetRootPassword_PasswordAtTheLimits_IsSet(int length)
    {
        var instance = Harness.Cloud.AddInstance("web-0142", "offline");
        var password = new string('p', length);

        var result = await Harness.Provider.ResetRootPasswordAsync(
            Reset(instance, password),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(password, instance.RootPassword);
    }

    /// <summary>
    /// A password that passes the length check but that the platform's strength check refuses answers HTTP 400. The
    /// plugin reads that as a refused password, a final answer the host does not retry, and has by then brought the
    /// instance back to the running state with the mark off, so no retry shuts the instance down again.
    /// </summary>
    [Fact]
    public async Task ResetRootPassword_PasswordTheStrengthCheckRefuses_RestoresTheStateAndAnswersPasswordRejected()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        Harness.Cloud.WeakPasswords.Add(WeakPassword);

        var result = await Harness.Provider.ResetRootPasswordAsync(
            Reset(instance, WeakPassword),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.PasswordRejected, result.Reason);
        Assert.Equal("running", instance.Status);
        Assert.False(await Harness.IsMarkedAsync(instance, LinodeMark.WasRunning));
        Assert.Null(instance.RootPassword);
        Assert.Equal(1, Harness.Cloud.Count(HttpMethod.Post, $"linode/instances/{instance.Id}/shutdown"));
        Assert.Equal(1, Harness.Cloud.Count(HttpMethod.Post, $"linode/instances/{instance.Id}/password"));
        Assert.Equal(1, Harness.Cloud.Count(HttpMethod.Post, $"linode/instances/{instance.Id}/boot"));
        var warning = Assert.Single(Harness.Log.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Equal("Linode reset root password was refused (HTTP 400).", warning.Text);
    }

    /// <summary>
    /// A bad request that is not about the password, such as an instance that is busy, is not taken for a weak
    /// password: it is thrown so the host retries, and the instance is brought back to the running state first.
    /// </summary>
    [Fact]
    public async Task ResetRootPassword_BadRequestNotAboutThePassword_RestoresTheStateAndThrows()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        Harness.Cloud.Override = request => request.Path.EndsWith("/password", StringComparison.Ordinal)
            ? FakeLinode.Error(HttpStatusCode.BadRequest, "Linode busy.")
            : null;

        var thrown = await Assert.ThrowsAsync<LinodeApiException>(
            () => Harness.Provider.ResetRootPasswordAsync(Reset(instance), CancellationToken.None));

        Assert.Equal(LinodeApiFailureKind.Unexpected, thrown.Kind);
        Assert.Equal("running", instance.Status);
        Assert.False(await Harness.IsMarkedAsync(instance, LinodeMark.WasRunning));
    }

    /// <summary>
    /// A refused password whose restore is refused too answers the failure of the restore, because the refusal is final
    /// and the host does not retry, so the instance would stay off and marked unnoticed.
    /// </summary>
    [Fact]
    public async Task ResetRootPassword_PasswordRefusedAndRestoreRefused_AnswersTheRestoreFailure()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        Harness.Cloud.WeakPasswords.Add(WeakPassword);
        Harness.Cloud.Override = request => request.Path.EndsWith("/boot", StringComparison.Ordinal)
            ? FakeLinode.Error(HttpStatusCode.Forbidden)
            : null;

        var result = await Harness.Provider.ResetRootPasswordAsync(
            Reset(instance, WeakPassword),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
        Assert.Equal("offline", instance.Status);
        Assert.True(await Harness.IsMarkedAsync(instance, LinodeMark.WasRunning));
        Assert.Equal(1, Harness.Cloud.Count(HttpMethod.Post, $"linode/instances/{instance.Id}/boot"));
    }

    /// <summary>
    /// A refused password whose restore throws is thrown once, with the restore tried once and not a second time.
    /// </summary>
    [Fact]
    public async Task ResetRootPassword_PasswordRefusedAndRestoreThrows_ThrowsAfterOneRestore()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        Harness.Cloud.WeakPasswords.Add(WeakPassword);
        Harness.Cloud.Override = request => request.Path.EndsWith("/boot", StringComparison.Ordinal)
            ? FakeLinode.Error(HttpStatusCode.TooManyRequests)
            : null;

        var thrown = await Assert.ThrowsAsync<LinodeApiException>(
            () => Harness.Provider.ResetRootPasswordAsync(Reset(instance, WeakPassword), CancellationToken.None));

        Assert.Equal(LinodeApiFailureKind.RateLimited, thrown.Kind);
        Assert.Equal(1, Harness.Cloud.Count(HttpMethod.Post, $"linode/instances/{instance.Id}/boot"));
        Assert.True(await Harness.IsMarkedAsync(instance, LinodeMark.WasRunning));
    }

    /// <summary>
    /// A refused password on an instance that was off leaves it off and unmarked, and starts nothing.
    /// </summary>
    [Fact]
    public async Task ResetRootPassword_PasswordTheStrengthCheckRefusesOnAnOfflineInstance_StaysOffAndUnmarked()
    {
        var instance = Harness.Cloud.AddInstance("web-0142", "offline");
        Harness.Cloud.WeakPasswords.Add(WeakPassword);

        var result = await Harness.Provider.ResetRootPasswordAsync(
            Reset(instance, WeakPassword),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.PasswordRejected, result.Reason);
        Assert.Equal("offline", instance.Status);
        Assert.Equal(0, Harness.Cloud.Count(HttpMethod.Post, $"linode/instances/{instance.Id}/boot"));
    }

    /// <summary>
    /// A suspended instance keeps its password.
    /// </summary>
    [Fact]
    public async Task ResetRootPassword_SuspendedInstance_IsRefusedWithAccessDenied()
    {
        var instance = Harness.Cloud.AddInstance("web-0142", "offline");
        await Harness.MarkAsync(instance, LinodeMark.Suspended);

        var result = await Harness.Provider.ResetRootPasswordAsync(Reset(instance), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
        Assert.Null(instance.RootPassword);
    }

    /// <summary>
    /// The password travels in the body of the call only.
    /// </summary>
    [Fact]
    public async Task ResetRootPassword_SendsThePasswordInTheBodyOnly()
    {
        var instance = Harness.Cloud.AddInstance("web-0142", "offline");

        await Harness.Provider.ResetRootPasswordAsync(Reset(instance), CancellationToken.None);

        var post = Assert.Single(
            Harness.Cloud.Requests,
            request => request.Path.EndsWith("/password", StringComparison.Ordinal));
        Assert.Equal("{\"root_pass\":\"New-pass-4417\"}", post.Body);
        Assert.DoesNotContain("New-pass-4417", post.Path + post.RawQuery, StringComparison.Ordinal);
        Assert.DoesNotContain(Harness.Log.Lines, line => line.Contains("New-pass-4417", StringComparison.Ordinal));
    }
}
