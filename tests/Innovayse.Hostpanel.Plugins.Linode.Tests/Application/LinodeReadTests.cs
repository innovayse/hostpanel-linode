using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.Linode.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Linode.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Linode.Tests.Application;

/// <summary>
/// The reads: usage, console, the plan and image lists, the instance listing and the connection test.
/// </summary>
public sealed class LinodeReadTests
{
    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// The usage reports the power state, the processor load, the traffic used, the memory and disk of the plan and the
    /// traffic the plan allows, in bytes, stamped with the clock, and reports nothing the platform does not give.
    /// </summary>
    [Fact]
    public async Task Usage_KnownInstance_ReportsWhatThePlatformGives()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        instance.CpuSamples = [10, 25.5];
        instance.TransferUsedBytes = 7_340_032;

        var result = await Harness.Provider.GetServerUsageAsync(ProviderHarness.On(instance), CancellationToken.None);

        var usage = result.Value!;
        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(VirtualServerPowerState.Running, usage.State);
        Assert.Equal(1024L * 1024 * 1024, usage.MemoryLimitBytes);
        Assert.Equal(25600L * 1024 * 1024, usage.DiskLimitBytes);
        Assert.Equal(1000L * 1024 * 1024 * 1024, usage.BandwidthLimitBytes);
        Assert.Equal(25.5, usage.CpuPercent);
        Assert.Equal(7_340_032L, usage.BandwidthUsedBytes);
        Assert.Null(usage.MemoryUsedBytes);
        Assert.Null(usage.DiskUsedBytes);
        Assert.Equal(ProviderHarness.Now, usage.ReadAt);
    }

    /// <summary>
    /// The processor load is a share of the virtual processors of the plan, so a sample above 100 on a plan with two
    /// of them is halved, and a sample that is above what the plan has is cut off at 100.
    /// </summary>
    [Fact]
    public async Task Usage_PlanWithTwoProcessors_DividesTheSampleByTheirNumber()
    {
        var instance = Harness.Cloud.AddInstance("web-0142", plan: "g6-standard-4");
        instance.CpuSamples = [150];

        var result = await Harness.Provider.GetServerUsageAsync(ProviderHarness.On(instance), CancellationToken.None);

        Assert.Equal(75d, result.Value!.CpuPercent);
    }

    /// <summary>
    /// An instance without a processor sample yet reports no processor load, and the rest of the figures are read.
    /// </summary>
    [Fact]
    public async Task Usage_NoProcessorSampleYet_ReportsNoProcessorLoad()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");

        var result = await Harness.Provider.GetServerUsageAsync(ProviderHarness.On(instance), CancellationToken.None);

        Assert.Null(result.Value!.CpuPercent);
        Assert.Equal(0L, result.Value.BandwidthUsedBytes);
    }

    /// <summary>
    /// The usage of a suspended instance shows it as suspended.
    /// </summary>
    [Fact]
    public async Task Usage_SuspendedInstance_ShowsSuspended()
    {
        var instance = Harness.Cloud.AddInstance("web-0142", "offline");
        await Harness.MarkAsync(instance, LinodeMark.Suspended);

        var result = await Harness.Provider.GetServerUsageAsync(ProviderHarness.On(instance), CancellationToken.None);

        Assert.Equal(VirtualServerPowerState.Suspended, result.Value!.State);
    }

    /// <summary>
    /// The statistics and the traffic are asked only for a running instance that is not suspended, so the usage of a
    /// suspended or a stopped instance sends neither call.
    /// </summary>
    /// <param name="status">The status of the instance.</param>
    /// <param name="suspended">Whether the instance carries the suspended mark.</param>
    [Theory]
    [InlineData("offline", false)]
    [InlineData("running", true)]
    public async Task Usage_StoppedOrSuspendedInstance_AsksNoStatistics(string status, bool suspended)
    {
        var instance = Harness.Cloud.AddInstance("web-0142", status);
        if (suspended)
        {
            await Harness.MarkAsync(instance, LinodeMark.Suspended);
        }

        var result = await Harness.Provider.GetServerUsageAsync(ProviderHarness.On(instance), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Null(result.Value!.CpuPercent);
        Assert.Null(result.Value.BandwidthUsedBytes);
        Assert.DoesNotContain(
            Harness.Cloud.Requests,
            request => request.Path.EndsWith("/stats", StringComparison.Ordinal)
                || request.Path.EndsWith("/transfer", StringComparison.Ordinal));
    }

    /// <summary>
    /// A refused read of the statistics or of the traffic leaves those figures out and does not fail the usage: the
    /// power state and the figures of the plan are still reported.
    /// </summary>
    /// <param name="failing">The last path segment of the call the platform refuses.</param>
    [Theory]
    [InlineData("stats")]
    [InlineData("transfer")]
    public async Task Usage_StatisticsRefused_ReportsNoFiguresInsteadOfFailing(string failing)
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        instance.CpuSamples = [10, 25.5];
        instance.TransferUsedBytes = 7_340_032;
        Harness.Cloud.Override = request => request.Path.EndsWith("/" + failing, StringComparison.Ordinal)
            ? FakeLinode.Error(HttpStatusCode.NotFound)
            : null;

        var result = await Harness.Provider.GetServerUsageAsync(ProviderHarness.On(instance), CancellationToken.None);

        var usage = result.Value!;
        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(VirtualServerPowerState.Running, usage.State);
        Assert.Equal(1024L * 1024 * 1024, usage.MemoryLimitBytes);
        Assert.Null(usage.CpuPercent);
        Assert.Null(usage.BandwidthUsedBytes);
    }

    /// <summary>
    /// The usage of an instance the platform does not hold is NotFound.
    /// </summary>
    [Fact]
    public async Task Usage_UnknownInstance_IsNotFound()
    {
        var result = await Harness.Provider.GetServerUsageAsync(ProviderHarness.OnUnknown(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
    }

    /// <summary>
    /// The platform has no console call, so a known instance answers NotSupported and an unknown one NotFound.
    /// </summary>
    [Fact]
    public async Task Console_KnownAndUnknownInstance_AreNotSupportedAndNotFound()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");

        var known = await Harness.Provider.CreateConsoleSessionAsync(
            ProviderHarness.On(instance),
            CancellationToken.None);
        var unknown = await Harness.Provider.CreateConsoleSessionAsync(
            ProviderHarness.OnUnknown(),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotSupported, known.Outcome);
        Assert.Equal(PanelOperationOutcome.NotFound, unknown.Outcome);
    }

    /// <summary>
    /// The images are the public, current, ready ones, once each; private, deprecated and unready ones are left out.
    /// </summary>
    [Fact]
    public async Task ListImages_ListsTheInstallableImagesOnceEach()
    {
        var result = await Harness.Provider.ListImagesAsync(
            new VirtualServerCatalogContext(ProviderHarness.Server()),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(
            new[]
            {
                new VirtualServerImage("linode/ubuntu24.04", "Ubuntu 24.04 LTS"),
                new VirtualServerImage("linode/debian12", "Debian 12"),
            },
            result.Value!);
    }

    /// <summary>
    /// The plans are the ones the region of the settings has in stock, once each, with their size in bytes; a plan the
    /// region lists as sold out, one it does not list and one in stock elsewhere are left out.
    /// </summary>
    [Fact]
    public async Task ListPlans_ListsThePlansInStockInTheRegionOnceEach()
    {
        var result = await Harness.Provider.ListPlansAsync(
            new VirtualServerCatalogContext(ProviderHarness.Server()),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(
            new[] { "g6-nanode-1", "g6-standard-2", "g6-standard-4" },
            result.Value!.Select(plan => plan.Name).ToArray());
        var second = result.Value!.Single(plan => plan.Name == "g6-standard-2");
        Assert.Equal(1, second.CpuCores);
        Assert.Equal(4096L * 1024 * 1024, second.MemoryBytes);
        Assert.Equal(81920L * 1024 * 1024, second.DiskBytes);
    }

    /// <summary>
    /// A plan in stock in another region is listed when the settings name that region.
    /// </summary>
    [Fact]
    public async Task ListPlans_OtherRegion_ListsThePlansOfThatRegion()
    {
        var harness = new ProviderHarness("eu-west");

        var result = await harness.Provider.ListPlansAsync(
            new VirtualServerCatalogContext(ProviderHarness.Server()),
            CancellationToken.None);

        Assert.Contains(result.Value!, plan => plan.Name == "g6-standard-1");
        Assert.Contains(result.Value!, plan => plan.Name == "g6-dedicated-2");
    }

    /// <summary>
    /// A region the platform does not know offers no plans, and the list is empty.
    /// </summary>
    [Fact]
    public async Task ListPlans_RegionThePlatformDoesNotKnow_IsEmpty()
    {
        var harness = new ProviderHarness("xx-nowhere");

        var result = await harness.Provider.ListPlansAsync(
            new VirtualServerCatalogContext(ProviderHarness.Server()),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Empty(result.Value!);
    }

    /// <summary>
    /// The locations are the regions instances can be created in now, once each, with the upper cased country code and
    /// the plans each region has in stock; a region in an outage and one without instances are left out, and a region
    /// whose stock list the platform does not know is listed with no plan.
    /// </summary>
    [Fact]
    public async Task ListLocations_ListsTheRegionsThatTakeInstancesWithThePlansInStock()
    {
        var result = await Harness.Provider.ListLocationsAsync(
            new VirtualServerCatalogContext(ProviderHarness.Server()),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(new[] { "us-east", "eu-west", "br-gru" }, result.Value!.Select(location => location.Id).ToArray());
        var east = result.Value!.Single(location => location.Id == "us-east");
        Assert.Equal("Newark, NJ", east.Name);
        Assert.Equal("US", east.CountryCode);
        Assert.Null(east.City);
        Assert.Equal(new[] { "g6-nanode-1", "g6-standard-2", "g6-standard-4" }, east.AvailablePlans!.ToArray());
        var west = result.Value!.Single(location => location.Id == "eu-west");
        Assert.Contains("g6-dedicated-2", west.AvailablePlans!);
        Assert.Empty(result.Value!.Single(location => location.Id == "br-gru").AvailablePlans!);
    }

    /// <summary>
    /// The location catalogue meets the SDK's contract: ids once each, two letter country codes, and only plans the
    /// plan list knows. The plan list of the settings' region is a subset of every plan, so the check is run with the
    /// region whose stock holds every plan a location names.
    /// </summary>
    [Fact]
    public async Task ListLocations_IsAWellFormedCatalogue()
    {
        var harness = new ProviderHarness("eu-west");

        await VirtualServerContract.AssertLocationsAreWellFormedAsync(
            harness.Provider,
            new VirtualServerCatalogContext(ProviderHarness.Server()));
    }

    /// <summary>
    /// The locations are read from <c>GET /regions</c> and the stock list of each region, with the plans read once.
    /// </summary>
    [Fact]
    public async Task ListLocations_ReadsTheRegionsAndEachStockListAndThePlansOnce()
    {
        await Harness.Provider.ListLocationsAsync(
            new VirtualServerCatalogContext(ProviderHarness.Server()),
            CancellationToken.None);

        Assert.Contains(Harness.Cloud.Requests, request => request.Path == "/v4/regions");
        Assert.Single(Harness.Cloud.Requests, request => request.Path == "/v4/linode/types");
        Assert.Contains(Harness.Cloud.Requests, request => request.Path == "/v4/regions/us-east/availability");
        Assert.Contains(Harness.Cloud.Requests, request => request.Path == "/v4/regions/eu-west/availability");
        Assert.DoesNotContain(Harness.Cloud.Requests, request => request.Path == "/v4/regions/ap-south/availability");
        Assert.All(Harness.Cloud.Requests, request => Assert.Equal(HttpMethod.Get, request.Method));
    }

    /// <summary>
    /// Lists that span several pages are read to the end by following the page numbers.
    /// </summary>
    [Fact]
    public async Task Lists_SpanningSeveralPages_AreReadToTheEnd()
    {
        Harness.Cloud.PageLimit = 2;
        var catalogue = new VirtualServerCatalogContext(ProviderHarness.Server());

        var plans = await Harness.Provider.ListPlansAsync(catalogue, CancellationToken.None);
        var images = await Harness.Provider.ListImagesAsync(catalogue, CancellationToken.None);

        Assert.Equal(3, plans.Value!.Count);
        Assert.Equal(2, images.Value!.Count);
        Assert.Contains(Harness.Cloud.Requests, request => request.Query.GetValueOrDefault("page") == "2");
    }

    /// <summary>
    /// Without a usable region setting the plans cannot be listed, and nothing is sent.
    /// </summary>
    /// <param name="region">The value of the setting, or <see langword="null"/> for none.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Not A Region")]
    public async Task ListPlans_RegionSettingUnusable_IsRefusedWithOtherAndSendsNothing(string? region)
    {
        var harness = new ProviderHarness(region);

        var result = await harness.Provider.ListPlansAsync(
            new VirtualServerCatalogContext(ProviderHarness.Server()),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Empty(harness.Cloud.Requests);
    }

    /// <summary>
    /// A page of the listing names the instances by reference, label, plan and state, and hands on the number of the
    /// next page.
    /// </summary>
    [Fact]
    public async Task ListServers_FirstPage_ListsInstancesWithTheCursorOfTheNext()
    {
        var first = Harness.Cloud.AddInstance("web-0142");
        await Harness.MarkAsync(Harness.Cloud.AddInstance("web-0143", "offline"), LinodeMark.Suspended);
        Harness.Cloud.PageLimit = 1;
        var server = ProviderHarness.Server();

        var page = await Harness.Provider.ListServersAsync(
            new PanelListAccountsContext(server, null),
            CancellationToken.None);
        var next = await Harness.Provider.ListServersAsync(
            new PanelListAccountsContext(server, page.NextCursor),
            CancellationToken.None);

        var firstAccount = Assert.Single(page.Accounts);
        var secondAccount = Assert.Single(next.Accounts);
        Assert.Equal(
            new PanelAccount(
                ProviderHarness.Reference(first),
                "web-0142",
                PanelAccountStatus.Active,
                "g6-nanode-1",
                null),
            firstAccount);
        Assert.Equal("web-0143", secondAccount.Domain);
        Assert.Equal(PanelAccountStatus.Suspended, secondAccount.Status);
        Assert.Equal("2", page.NextCursor);
        Assert.Null(next.NextCursor);
    }

    /// <summary>
    /// A cursor that cannot be one this plugin handed out is refused with Other, as an outcome, before any request is
    /// sent.
    /// </summary>
    /// <param name="cursor">The cursor.</param>
    [Theory]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("2&page_size=500")]
    [InlineData("../instances")]
    public async Task ListServers_CursorThatCannotBeOurs_IsRefusedWithOtherAndSendsNothing(string cursor)
    {
        var result = await Harness.Provider.ListServersAsync(
            new PanelListAccountsContext(ProviderHarness.Server(), cursor),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Empty(Harness.Cloud.Requests);
    }

    /// <summary>
    /// A reachable platform with a good token connects, and reports the number of instances and no version.
    /// </summary>
    [Fact]
    public async Task TestConnection_GoodToken_ConnectsWithTheNumberOfInstances()
    {
        Harness.Cloud.AddInstance("web-0142");
        Harness.Cloud.AddInstance("web-0143");

        var result = await Harness.Provider.TestServerConnectionAsync(
            new PanelTestConnectionContext(ProviderHarness.Server()),
            CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.Connected, result.Outcome);
        Assert.Equal(2, result.AccountCount);
        Assert.Null(result.Version);
    }

    /// <summary>
    /// A token the platform refuses is an authentication failure.
    /// </summary>
    [Fact]
    public async Task TestConnection_RefusedToken_IsAuthenticationFailed()
    {
        var result = await Harness.Provider.TestServerConnectionAsync(
            new PanelTestConnectionContext(ProviderHarness.Server("wrong-token")),
            CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.AuthenticationFailed, result.Outcome);
    }

    /// <summary>
    /// A platform that cannot be reached, drops the connection in the middle of the answer, answers a rate limit or a
    /// server error, answers something that is not its JSON, or sends a redirect is unreachable, and the test never
    /// throws.
    /// </summary>
    /// <param name="mode">How the platform misbehaves.</param>
    [Theory]
    [InlineData("refused")]
    [InlineData("io")]
    [InlineData("broken body")]
    [InlineData("rate limit")]
    [InlineData("error")]
    [InlineData("garbage")]
    [InlineData("redirect")]
    public async Task TestConnection_PlatformMisbehaves_IsUnreachable(string mode)
    {
        Harness.Cloud.Override = _ => mode switch
        {
            "refused" => throw new HttpRequestException("connection refused by api.linode.com:443"),
            "io" => throw new HttpIOException(HttpRequestError.ResponseEnded, "reset by api.linode.com:443"),
            "broken body" => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new GeneratedContent(GeneratedBody.Breaks),
            },
            "rate limit" => FakeLinode.Error(HttpStatusCode.TooManyRequests),
            "error" => FakeLinode.Error(HttpStatusCode.InternalServerError),
            "redirect" => new HttpResponseMessage(HttpStatusCode.Found),
            _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("<html>") },
        };

        var result = await Harness.Provider.TestServerConnectionAsync(
            new PanelTestConnectionContext(ProviderHarness.Server()),
            CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.Unreachable, result.Outcome);
    }

    /// <summary>
    /// A platform that does not answer within the deadline is unreachable, and the test never throws: the deadline runs
    /// on the clock of the plugin, so the test moves the clock instead of waiting.
    /// </summary>
    [Fact]
    public async Task TestConnection_PlatformThatNeverAnswers_IsUnreachableAtTheDeadline()
    {
        Harness.Cloud.Stalled = true;
        var call = Harness.Provider.TestServerConnectionAsync(
            new PanelTestConnectionContext(ProviderHarness.Server()),
            CancellationToken.None);

        Harness.Clock.Advance(TimeSpan.FromSeconds(30));
        var result = await call;

        Assert.Equal(PanelConnectionOutcome.Unreachable, result.Outcome);
    }

    /// <summary>
    /// A caller who cancels the test gets the cancellation, not an unreachable answer.
    /// </summary>
    [Fact]
    public async Task TestConnection_Cancelled_PropagatesTheCancellation()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Harness.Provider.TestServerConnectionAsync(
                new PanelTestConnectionContext(ProviderHarness.Server()),
                cancelled.Token));
    }

    /// <summary>
    /// A server saved without SSL, or without a usable token, is not configured, and nothing is sent.
    /// </summary>
    /// <param name="useSsl">The SSL setting of the server.</param>
    /// <param name="token">The token of the server, or <see langword="null"/> for none.</param>
    [Theory]
    [InlineData(false, FakeLinode.Token)]
    [InlineData(true, null)]
    [InlineData(true, "token with space")]
    public async Task TestConnection_ServerThatCannotBeCalled_IsNotConfigured(bool useSsl, string? token)
    {
        var result = await Harness.Provider.TestServerConnectionAsync(
            new PanelTestConnectionContext(ProviderHarness.Server(token, useSsl)),
            CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.NotConfigured, result.Outcome);
        Assert.Empty(Harness.Cloud.Requests);
        Assert.Equal(0, Harness.Transport.ClientsCreated);
    }
}
