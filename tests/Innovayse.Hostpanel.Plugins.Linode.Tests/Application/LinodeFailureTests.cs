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
/// What happens when the outcome is unknown: the operations throw so the host retries, a cancellation passes through,
/// an invalid token is a refusal, a server that cannot be called is not called, and no secret is in what is thrown,
/// returned or logged.
/// </summary>
public sealed class LinodeFailureTests
{
    /// <summary>
    /// A reason that echoes caller text; a plugin that read it could be made to refuse or to accept by choosing a
    /// label.
    /// </summary>
    private const string EchoedReason = "label web-0142 is already used, plan not found, account limit reached";

    /// <summary>
    /// A fault message that names the host and the port, as the message of a real transport fault does; the marker lets
    /// a test prove that no part of it is kept.
    /// </summary>
    private const string FaultMessage = "marker-7731: connection refused by api.linode.com:443";

    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// Builds every operation that acts on an existing instance, each as a call the test can run.
    /// </summary>
    /// <param name="instance">The instance.</param>
    /// <param name="ct">The token every call is given.</param>
    /// <returns>The operations by name.</returns>
    private (string Name, Func<Task> Call)[] Operations(FakeInstance instance, CancellationToken ct)
    {
        var context = ProviderHarness.On(instance);
        var catalogue = new VirtualServerCatalogContext(context.Server);
        return
        [
            ("create", () => Harness.Provider.CreateServerAsync(ProviderHarness.Create("web-0999"), ct)),
            ("start", () => Harness.Provider.StartServerAsync(context, ct)),
            ("stop", () => Harness.Provider.StopServerAsync(context, ct)),
            ("reboot", () => Harness.Provider.RebootServerAsync(context, ct)),
            (
                "suspend",
                () => Harness.Provider.SuspendServerAsync(
                    new PanelSuspendContext(context.Server, context.Service, "x"),
                    ct)),
            ("unsuspend", () => Harness.Provider.UnsuspendServerAsync(context, ct)),
            (
                "terminate",
                () => Harness.Provider.TerminateServerAsync(
                    new PanelTerminateContext(context.Server, context.Service, "x"),
                    ct)),
            (
                "rebuild",
                () => Harness.Provider.RebuildServerAsync(
                    new VirtualServerRebuildContext(
                        context.Server,
                        context.Service,
                        "linode/debian12",
                        ProviderHarness.SamplePassword),
                    ct)),
            (
                "change plan",
                () => Harness.Provider.ChangePlanAsync(
                    new PanelChangePackageContext(context.Server, context.Service, new PanelPackage("g6-standard-2")),
                    ct)),
            (
                "reset password",
                () => Harness.Provider.ResetRootPasswordAsync(
                    new PanelChangePasswordContext(context.Server, context.Service, ProviderHarness.SamplePassword),
                    ct)),
            ("console", () => Harness.Provider.CreateConsoleSessionAsync(context, ct)),
            ("usage", () => Harness.Provider.GetServerUsageAsync(context, ct)),
            ("plans", () => Harness.Provider.ListPlansAsync(catalogue, ct)),
            ("images", () => Harness.Provider.ListImagesAsync(catalogue, ct)),
            (
                "list servers",
                () => Harness.Provider.ListServersAsync(new PanelListAccountsContext(context.Server, null), ct)),
        ];
    }

    /// <summary>
    /// Transient and unknown answers leave the outcome unknown for every operation: each throws instead of answering,
    /// with the kind that tells a rate limit from a server error from any other answer, and what it throws names
    /// neither the label nor the token.
    /// </summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="kind">The kind of failure the status stands for.</param>
    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests, LinodeApiFailureKind.RateLimited)]
    [InlineData(HttpStatusCode.InternalServerError, LinodeApiFailureKind.ServerError)]
    [InlineData(HttpStatusCode.BadGateway, LinodeApiFailureKind.ServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable, LinodeApiFailureKind.ServerError)]
    [InlineData(HttpStatusCode.BadRequest, LinodeApiFailureKind.Unexpected)]
    [InlineData(HttpStatusCode.Conflict, LinodeApiFailureKind.Unexpected)]
    [InlineData(HttpStatusCode.UnprocessableEntity, LinodeApiFailureKind.Unexpected)]
    public async Task EveryOperation_TransientOrUnknownAnswer_ThrowsWithItsKind(
        HttpStatusCode status,
        LinodeApiFailureKind kind)
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        Harness.Cloud.Override = _ => FakeLinode.Error(status, EchoedReason);

        foreach (var (name, call) in Operations(instance, CancellationToken.None))
        {
            var thrown = await Assert.ThrowsAsync<LinodeApiException>(call);

            Assert.True(kind == thrown.Kind, $"{name} threw {thrown.Kind} instead of {kind}");
            Assert.Contains($"HTTP {(int)status}", thrown.Message, StringComparison.Ordinal);
            Assert.DoesNotContain("web-0142", thrown.Message, StringComparison.Ordinal);
            Assert.DoesNotContain(FakeLinode.Token, thrown.Message, StringComparison.Ordinal);
            Assert.DoesNotContain("account limit", thrown.Message, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// A reason that echoes what the caller sent is never read: a limit or an unknown plan named in the text of an
    /// unrelated error changes nothing.
    /// </summary>
    [Fact]
    public async Task EchoedCallerText_IsNeverReadAsARefusal()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        Harness.Cloud.Override = request => request.Method == HttpMethod.Post
            ? FakeLinode.Error(HttpStatusCode.BadRequest, EchoedReason)
            : null;

        await Assert.ThrowsAsync<LinodeApiException>(
            () => Harness.Provider.CreateServerAsync(ProviderHarness.Create("web-0999"), CancellationToken.None));
        await Assert.ThrowsAsync<LinodeApiException>(
            () => Harness.Provider.RebootServerAsync(ProviderHarness.On(instance), CancellationToken.None));
    }

    /// <summary>
    /// A token the platform rejects is a refusal with AccessDenied, whatever the operation, and nothing is changed.
    /// </summary>
    [Fact]
    public async Task Operations_RejectedToken_AreRefusedWithAccessDenied()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        Harness.Cloud.AcceptedToken = "another-token";
        var context = ProviderHarness.On(instance);
        var catalogue = new VirtualServerCatalogContext(context.Server);

        var answers = new[]
        {
            (await Harness.Provider.CreateServerAsync(
                ProviderHarness.Create("web-0999"),
                CancellationToken.None)).Reason,
            (await Harness.Provider.StopServerAsync(context, CancellationToken.None)).Reason,
            (await Harness.Provider.RebootServerAsync(context, CancellationToken.None)).Reason,
            (await Harness.Provider.TerminateServerAsync(
                new PanelTerminateContext(context.Server, context.Service, "x"),
                CancellationToken.None)).Reason,
            (await Harness.Provider.ListPlansAsync(catalogue, CancellationToken.None)).Reason,
            (await Harness.Provider.ListImagesAsync(catalogue, CancellationToken.None)).Reason,
            (await Harness.Provider.GetServerUsageAsync(context, CancellationToken.None)).Reason,
            (await Harness.Provider.ListServersAsync(
                new PanelListAccountsContext(context.Server, null),
                CancellationToken.None)).Reason,
        };

        Assert.All(answers, reason => Assert.Equal(PanelRefusalReason.AccessDenied, reason));
        Assert.Single(Harness.Cloud.Instances);
        Assert.Equal("running", instance.Status);
        Assert.DoesNotContain(
            Harness.Cloud.Requests,
            request => request.Method == HttpMethod.Post || request.Method == HttpMethod.Put);
    }

    /// <summary>
    /// A refusal is logged once as a warning, with the label of the call and the HTTP status, and with nothing the
    /// platform or the caller said.
    /// </summary>
    [Fact]
    public async Task RefusedToken_LogsOneWarningWithTheCallAndTheStatus()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        Harness.Cloud.Override = _ => FakeLinode.Error(HttpStatusCode.Unauthorized, EchoedReason);

        await Harness.Provider.StopServerAsync(ProviderHarness.On(instance), CancellationToken.None);

        var warning = Assert.Single(Harness.Log.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Equal("Linode get instance was refused (HTTP 401).", warning.Text);
    }

    /// <summary>
    /// The not found answer of the platform for a delete is logged as a warning with the call and the status.
    /// </summary>
    [Fact]
    public async Task Terminate_InstanceTheCloudDoesNotHold_LogsOneWarningWithTheCallAndTheStatus()
    {
        await Harness.Provider.TerminateServerAsync(
            new PanelTerminateContext(ProviderHarness.Server(), ProviderHarness.Service("999999"), "x"),
            CancellationToken.None);

        var warning = Assert.Single(Harness.Log.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Equal("Linode delete instance was refused (HTTP 404).", warning.Text);
    }

    /// <summary>
    /// A transient answer is thrown and not logged as a refusal.
    /// </summary>
    [Fact]
    public async Task TransientAnswer_IsNotLoggedAsARefusal()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        Harness.Cloud.Override = _ => FakeLinode.Error(HttpStatusCode.TooManyRequests);

        await Assert.ThrowsAsync<LinodeApiException>(
            () => Harness.Provider.StopServerAsync(ProviderHarness.On(instance), CancellationToken.None));

        Assert.DoesNotContain(Harness.Log.Entries, entry => entry.Level == LogLevel.Warning);
    }

    /// <summary>
    /// A server saved without SSL, or without a token, is refused with AccessDenied without a request, so the token
    /// never travels in clear text.
    /// </summary>
    [Fact]
    public async Task Operations_ServerThatCannotBeCalled_AreRefusedWithAccessDeniedWithoutARequest()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        var service = ProviderHarness.Service(ProviderHarness.Reference(instance));
        var noSsl = new PanelAccountContext(ProviderHarness.Server(useSsl: false), service);
        var noToken = new PanelAccountContext(ProviderHarness.Server(null), noSsl.Service);

        var start = await Harness.Provider.StartServerAsync(noSsl, CancellationToken.None);
        var stop = await Harness.Provider.StopServerAsync(noToken, CancellationToken.None);
        var list = await Harness.Provider.ListServersAsync(
            new PanelListAccountsContext(noSsl.Server, null),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AccessDenied, start.Reason);
        Assert.Equal(PanelRefusalReason.AccessDenied, stop.Reason);
        Assert.Equal(PanelRefusalReason.AccessDenied, list.Reason);
        Assert.Empty(Harness.Cloud.Requests);
    }

    /// <summary>
    /// A cancelled call passes the cancellation on for every operation, instead of turning it into an answer.
    /// </summary>
    [Fact]
    public async Task EveryOperation_Cancelled_PropagatesTheCancellation()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        foreach (var (_, call) in Operations(instance, cancelled.Token))
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(call);
        }
    }

    /// <summary>
    /// A platform that cannot be reached throws for every kind of operation, so the host retries. What is thrown is the
    /// plugin's own exception of the unreachable kind, with no inner exception, and nothing of the fault: the host and
    /// the port it names are in no message and no printed form.
    /// </summary>
    [Fact]
    public async Task Operations_UnreachablePlatform_ThrowAnUnreachableFailureThatRevealsNothingOfTheFault()
    {
        Harness.Cloud.Override = _ => throw new HttpRequestException(FaultMessage, new IOException(FaultMessage));
        var service = ProviderHarness.Service("1001");
        var context = new PanelAccountContext(ProviderHarness.Server(), service);

        var thrown = new[]
        {
            await Assert.ThrowsAsync<LinodeApiException>(
                () => Harness.Provider.StartServerAsync(context, CancellationToken.None)),
            await Assert.ThrowsAsync<LinodeApiException>(
                () => Harness.Provider.TerminateServerAsync(
                    new PanelTerminateContext(context.Server, context.Service, "x"),
                    CancellationToken.None)),
            await Assert.ThrowsAsync<LinodeApiException>(
                () => Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None)),
        };

        Assert.All(thrown, exception => Assert.Equal(LinodeApiFailureKind.Unreachable, exception.Kind));
        Assert.All(thrown, exception => Assert.Null(exception.InnerException));
        Assert.All(thrown, exception => Assert.DoesNotContain("marker-7731", exception.ToString()));
        Assert.All(thrown, exception => Assert.DoesNotContain("api.linode.com", exception.ToString()));
    }

    /// <summary>
    /// After operations that succeed, are refused and fail, the log holds none of the secrets and none of the labels.
    /// </summary>
    [Fact]
    public async Task Operations_NeverLogASecretOrALabel()
    {
        string[] secrets = [FakeLinode.Token, ProviderHarness.SamplePassword, "Another-pass-5521"];
        var instance = Harness.Cloud.AddInstance("web-0142");
        var context = ProviderHarness.On(instance);
        await Harness.Provider.CreateServerAsync(ProviderHarness.Create("web-0999"), CancellationToken.None);
        await Harness.Provider.ResetRootPasswordAsync(
            new PanelChangePasswordContext(context.Server, context.Service, "Another-pass-5521"),
            CancellationToken.None);
        await Harness.Provider.StopServerAsync(
            new PanelAccountContext(ProviderHarness.Server("wrong-token"), context.Service),
            CancellationToken.None);
        Harness.Cloud.Override = _ => FakeLinode.Error(HttpStatusCode.InternalServerError, EchoedReason);
        await Assert.ThrowsAnyAsync<Exception>(
            () => Harness.Provider.StartServerAsync(context, CancellationToken.None));

        Assert.NotEmpty(Harness.Log.Entries);
        foreach (var line in Harness.Log.Lines)
        {
            Assert.All(secrets, secret => Assert.DoesNotContain(secret, line, StringComparison.Ordinal));
            Assert.DoesNotContain("web-0142", line, StringComparison.Ordinal);
            Assert.DoesNotContain("web-0999", line, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// The results the host receives, and the contexts it sends, print without the root password or the token.
    /// </summary>
    [Fact]
    public async Task Results_PrintWithoutSecrets()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        var context = ProviderHarness.On(instance);
        var created = await Harness.Provider.CreateServerAsync(
            ProviderHarness.Create("web-0999"),
            CancellationToken.None);
        var rebuilt = await Harness.Provider.RebuildServerAsync(
            new VirtualServerRebuildContext(
                context.Server,
                context.Service,
                "linode/debian12",
                ProviderHarness.SamplePassword),
            CancellationToken.None);

        VirtualServerContract.AssertHidesSecrets(created, ProviderHarness.SamplePassword, FakeLinode.Token);
        VirtualServerContract.AssertHidesSecrets(rebuilt, ProviderHarness.SamplePassword, FakeLinode.Token);
        VirtualServerContract.AssertHidesSecrets(
            ProviderHarness.Create(),
            ProviderHarness.SamplePassword,
            FakeLinode.Token);
        VirtualServerContract.AssertHidesSecrets(context, FakeLinode.Token);
    }
}
