using System.Globalization;
using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Http;
using Innovayse.Hostpanel.Plugins.Linode.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Linode.Domain;
using Innovayse.Hostpanel.Plugins.Linode.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Linode.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Linode.Infrastructure;
using Innovayse.Hostpanel.Plugins.Linode.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Linode.Infrastructure.Dtos;
using Innovayse.Hostpanel.Plugins.Linode.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Linode.Tests.Infrastructure;

/// <summary>
/// The API client on its own: the addresses and headers it sends, how it follows pages, what it reads of an answer and
/// for how long, what it makes of a fault, and how it waits for a state.
/// </summary>
public sealed class LinodeApiClientTests
{
    /// <summary>
    /// A fault message that names the host and the port, as the message of a real transport fault does; the marker lets
    /// a test prove that no part of it is kept.
    /// </summary>
    private const string FaultMessage = "marker-7731: connection refused by api.linode.com:443";

    /// <summary>
    /// An instance in an answer that is well formed.
    /// </summary>
    private const string GoodInstance = "{\"id\":5001,\"type\":\"g6-nanode-1\",\"status\":\"running\"}";

    /// <summary>
    /// Gets the fake platform the client talks to.
    /// </summary>
    private FakeLinode Cloud { get; } = new();

    /// <summary>
    /// Gets the clock whose pauses take no time.
    /// </summary>
    private SteppingClock Clock { get; } = new(ProviderHarness.Now);

    /// <summary>
    /// Gets the logger the client writes to.
    /// </summary>
    private RecordingLogger<LinodeApiClientTests> Log { get; } = new();

    /// <summary>
    /// Builds a list answer that claims to have more pages.
    /// </summary>
    /// <param name="page">The number of the page.</param>
    /// <param name="pages">How many pages the list has.</param>
    /// <returns>The answer.</returns>
    private static HttpResponseMessage PageOf(int page, int pages)
    {
        return FakeLinode.Json(
            HttpStatusCode.OK,
            new Dictionary<string, object?>
            {
                ["data"] = new List<object>(),
                ["page"] = page,
                ["pages"] = pages,
                ["results"] = 0,
            });
    }

    /// <summary>
    /// Builds a transport fault whose message and inner exception name the host and the port.
    /// </summary>
    /// <param name="kind">The kind of fault: <c>request</c>, <c>io</c> or <c>httpio</c>.</param>
    /// <returns>The fault.</returns>
    private static Exception TransportFault(string kind)
    {
        return kind switch
        {
            "request" => new HttpRequestException(FaultMessage, new IOException(FaultMessage)),
            "io" => new IOException(FaultMessage),
            _ => new HttpIOException(HttpRequestError.ResponseEnded, FaultMessage),
        };
    }

    /// <summary>
    /// Builds an answer with a body of text.
    /// </summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="body">The body.</param>
    /// <returns>The answer.</returns>
    private static HttpResponseMessage Text(HttpStatusCode status, string body)
    {
        return new HttpResponseMessage(status) { Content = new StringContent(body) };
    }

    /// <summary>
    /// Builds a client over the fake platform.
    /// </summary>
    /// <param name="limits">The limits of the client, or <see langword="null"/> for the defaults.</param>
    /// <returns>The client.</returns>
    private ILinodeApi Client(LinodeLimits? limits = null)
    {
        var endpoint = LinodeEndpoint.TryCreate(ProviderHarness.Server())!;
        return new LinodeApiClient(
            new HttpClient(Cloud, disposeHandler: false),
            endpoint,
            Clock,
            Log,
            limits ?? LinodeLimits.Default);
    }

    /// <summary>
    /// Lets a read take time on the clock and lets the fake answer it.
    /// </summary>
    /// <param name="taken">How long the read takes.</param>
    /// <returns><see langword="null"/>, so the fake answers.</returns>
    private HttpResponseMessage? SlowRead(TimeSpan taken)
    {
        Clock.Advance(taken);
        return null;
    }

    /// <summary>
    /// A read is a GET over HTTPS to the version segment and the instance path, signed with the token in the
    /// authorization header only, and the token is in no address and no body.
    /// </summary>
    [Fact]
    public async Task GetInstance_SendsAGetWithTheTokenInTheHeaderOnly()
    {
        var instance = Cloud.AddInstance("web-0142");

        var result = await Client().GetInstanceAsync(instance.Id, CancellationToken.None);

        var request = Assert.Single(Cloud.Requests);
        Assert.Equal(instance.Id, result.Value.Id);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("https", request.Scheme);
        Assert.Equal(ProviderHarness.Host, request.Host);
        Assert.Equal(443, request.Port);
        Assert.Equal($"/v4/linode/instances/{instance.Id}", request.Path);
        Assert.Equal("Bearer " + FakeLinode.Token, request.Authorization);
        Assert.DoesNotContain(
            FakeLinode.Token,
            request.Path + request.RawQuery + request.Body + request.Filter,
            StringComparison.Ordinal);
    }

    /// <summary>
    /// The live figures come from two reads, the statistics and the traffic, and the latest processor sample is kept.
    /// </summary>
    [Fact]
    public async Task GetMetrics_ReadsTheStatisticsAndTheTraffic_KeepsTheLatestSample()
    {
        var instance = Cloud.AddInstance("web-0142");
        instance.CpuSamples = [3.5, 12.25, 40];
        instance.TransferUsedBytes = 5_000_000;

        var result = await Client().GetMetricsAsync(instance.Id, CancellationToken.None);

        Assert.Null(result.Failure);
        Assert.Equal(40d, result.Value.CpuSample);
        Assert.Equal(5_000_000L, result.Value.TransferUsedBytes);
        Assert.Equal(1, Cloud.Count(HttpMethod.Get, $"linode/instances/{instance.Id}/stats"));
        Assert.Equal(1, Cloud.Count(HttpMethod.Get, $"linode/instances/{instance.Id}/transfer"));
    }

    /// <summary>
    /// An instance with no processor sample yet has no processor figure, and the traffic is still read.
    /// </summary>
    [Fact]
    public async Task GetMetrics_NoSampleYet_HasNoProcessorFigure()
    {
        var instance = Cloud.AddInstance("web-0142");
        instance.TransferUsedBytes = 12;

        var result = await Client().GetMetricsAsync(instance.Id, CancellationToken.None);

        Assert.Null(result.Failure);
        Assert.Null(result.Value.CpuSample);
        Assert.Equal(12L, result.Value.TransferUsedBytes);
    }

    /// <summary>
    /// An instance the account does not hold is a not found result, and the traffic is not asked for.
    /// </summary>
    [Fact]
    public async Task GetMetrics_UnknownInstance_IsNotFound()
    {
        var result = await Client().GetMetricsAsync(999999, CancellationToken.None);

        Assert.Equal(LinodeFailure.NotFound, result.Failure);
        Assert.Equal(0, Cloud.Count(HttpMethod.Get, "linode/instances/999999/transfer"));
    }

    /// <summary>
    /// A create sends the typed body with the platform's member names: the label, the tag of the service, the paid
    /// backups off, booting on, the keys only when there is one, and the password in the body.
    /// </summary>
    [Fact]
    public async Task CreateInstance_SendsTheWireMembersByTheirNames()
    {
        var instance = new LinodeNewInstance(
            "web-0142",
            "us-east",
            "g6-nanode-1",
            "linode/ubuntu24.04",
            42,
            null,
            new LinodeRootPassword("Sample-pass-9154"),
            LinodeInstanceOptions.Default);

        var result = await Client().CreateInstanceAsync(instance, CancellationToken.None);

        using var body = JsonDocument.Parse(Assert.Single(Cloud.Requests, request => request.Body.Length > 0).Body);
        var root = body.RootElement;
        Assert.Null(result.Failure);
        Assert.Equal("us-east", root.GetProperty("region").GetString());
        Assert.Equal("g6-nanode-1", root.GetProperty("type").GetString());
        Assert.Equal("web-0142", root.GetProperty("label").GetString());
        Assert.Equal("linode/ubuntu24.04", root.GetProperty("image").GetString());
        Assert.Equal("Sample-pass-9154", root.GetProperty("root_pass").GetString());
        Assert.Equal("hostpanel-service-42", root.GetProperty("tags")[0].GetString());
        Assert.False(root.GetProperty("backups_enabled").GetBoolean());
        Assert.True(root.GetProperty("booted").GetBoolean());
        Assert.False(root.TryGetProperty("authorized_keys", out _));
    }

    /// <summary>
    /// The typed bodies that hold a password print it masked.
    /// </summary>
    [Fact]
    public void WireRecords_PrintWithoutThePassword()
    {
        var create = new LinodeCreateInstanceWire("r", "t", "l", "i", "Sample-pass-9154", null, [], false, true);
        var rebuild = new LinodeRebuildWire("i", "Sample-pass-9154", null, true);
        var reset = new LinodeRootPasswordWire("Sample-pass-9154");

        Assert.DoesNotContain("Sample-pass-9154", create.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("Sample-pass-9154", rebuild.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("Sample-pass-9154", reset.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    /// Only the instances whose label equals the one asked for are answered, even when the platform ignores the filter.
    /// </summary>
    [Fact]
    public async Task FindInstancesByLabel_PlatformIgnoresTheFilter_KeepsExactLabelsOnly()
    {
        Cloud.IgnoreLabelFilter = true;
        Cloud.AddInstance("web-0142");
        Cloud.AddInstance("web-0142-old");
        Cloud.AddInstance("web-01420");
        Cloud.AddInstance("web-0142");

        var result = await Client().FindInstancesByLabelAsync("web-0142", CancellationToken.None);

        Assert.Equal(2, result.Value.Count);
        Assert.All(result.Value, instance => Assert.Equal("web-0142", instance.Label));
    }

    /// <summary>
    /// A label with characters of JSON travels in the filter header as escaped JSON and arrives whole; it is never in
    /// the address.
    /// </summary>
    [Fact]
    public async Task FindInstancesByLabel_LabelWithJsonCharacters_IsEscapedInTheFilter()
    {
        await Client().FindInstancesByLabelAsync("a \"b\" \\ c", CancellationToken.None);

        var request = Assert.Single(Cloud.Requests);
        using var filter = JsonDocument.Parse(request.Filter);
        Assert.Equal("a \"b\" \\ c", filter.RootElement.GetProperty("label").GetString());
        Assert.False(request.Query.ContainsKey("label"));
        Assert.Equal("100", request.Query["page_size"]);
        Assert.Equal("1", request.Query["page"]);
    }

    /// <summary>
    /// The first page of a listing asks for page 1, and the next page asks for the number the previous one handed out.
    /// </summary>
    [Fact]
    public async Task ListInstances_NextPage_AsksForTheNumberTheCloudImplied()
    {
        Cloud.PageLimit = 1;
        Cloud.AddInstance("web-0142");
        Cloud.AddInstance("web-0143");

        var first = await Client().ListInstancesAsync(null, CancellationToken.None);
        var second = await Client().ListInstancesAsync(first.Value.NextCursor, CancellationToken.None);

        Assert.Equal("1", Cloud.Requests[0].Query["page"]);
        Assert.Equal("2", Cloud.Requests[1].Query["page"]);
        Assert.Equal(2, first.Value.Total);
        Assert.Equal("2", first.Value.NextCursor);
        Assert.Null(second.Value.NextCursor);
    }

    /// <summary>
    /// A list answer that does not say where the page stands is not the platform's and is thrown.
    /// </summary>
    [Fact]
    public async Task ListInstances_AnswerWithoutPaging_Throws()
    {
        Cloud.Override = _ => Text(HttpStatusCode.OK, "{\"data\":[]}");

        var thrown = await Assert.ThrowsAsync<LinodeApiException>(
            () => Client().ListInstancesAsync(null, CancellationToken.None));

        Assert.Equal(LinodeApiFailureKind.Unexpected, thrown.Kind);
    }

    /// <summary>
    /// A list answer that holds an empty entry is thrown, not skipped.
    /// </summary>
    [Fact]
    public async Task ListInstances_NullEntry_Throws()
    {
        Cloud.Override = _ => Text(HttpStatusCode.OK, "{\"data\":[null],\"page\":1,\"pages\":1,\"results\":1}");

        await Assert.ThrowsAsync<LinodeApiException>(() => Client().ListInstancesAsync(null, CancellationToken.None));
    }

    /// <summary>
    /// A list that goes on with new pages for ever is given up after the most pages the client follows.
    /// </summary>
    [Fact]
    public async Task ListImages_ListThatNeverEnds_ThrowsAfterTheMostPages()
    {
        Cloud.Override = request => PageOf(
            int.Parse(request.Query["page"], CultureInfo.InvariantCulture),
            LinodePaging.MaxPages + 1);

        await Assert.ThrowsAsync<LinodeApiException>(() => Client().ListImagesAsync(CancellationToken.None));

        Assert.Equal(LinodePaging.MaxPages, Cloud.Requests.Count);
    }

    /// <summary>
    /// A plan the stock list of the region does not name is not offered, a sold out plan is not offered, and a plan in
    /// stock is.
    /// </summary>
    [Fact]
    public async Task ListPlans_PlanTheRegionDoesNotNameInStock_IsNotOffered()
    {
        var usEast = await Client().ListPlansAsync("us-east", CancellationToken.None);
        var euWest = await Client().ListPlansAsync("eu-west", CancellationToken.None);

        Assert.DoesNotContain(usEast.Value, plan => plan.Name == "g6-standard-6");
        Assert.DoesNotContain(euWest.Value, plan => plan.Name == "g6-standard-6");
        Assert.DoesNotContain(usEast.Value, plan => plan.Name == "g6-dedicated-2");
        Assert.DoesNotContain(usEast.Value, plan => plan.Name == "g6-standard-1");
        Assert.Contains(usEast.Value, plan => plan.Name == "g6-nanode-1");
        Assert.Contains(euWest.Value, plan => plan.Name == "g6-standard-1");
    }

    /// <summary>
    /// The stock of a region is asked for in the path of the region, and no plan list is read for a region without
    /// stock.
    /// </summary>
    [Fact]
    public async Task ListPlans_UnknownRegion_AsksTheStockOnlyAndAnswersNone()
    {
        var result = await Client().ListPlansAsync("xx-nowhere", CancellationToken.None);

        var request = Assert.Single(Cloud.Requests);
        Assert.Empty(result.Value);
        Assert.Equal("/v4/regions/xx-nowhere/availability", request.Path);
    }

    /// <summary>
    /// An answer that is not JSON, empty, or of another shape is thrown, and the message names the call and the status
    /// only.
    /// </summary>
    /// <param name="body">The body of the answer.</param>
    [Theory]
    [InlineData("<html>")]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[]")]
    public async Task GetInstance_AnswerThatIsNotTheExpectedJson_Throws(string body)
    {
        Cloud.Override = _ => Text(HttpStatusCode.OK, body);

        var thrown = await Assert.ThrowsAsync<LinodeApiException>(
            () => Client().GetInstanceAsync(5001, CancellationToken.None));

        Assert.Equal(LinodeApiFailureKind.Unexpected, thrown.Kind);
        Assert.Matches(
            @"^Linode get instance failed with HTTP 200: the answer is (empty|not the expected JSON)\.$",
            thrown.Message);
    }

    /// <summary>
    /// An answer that holds an instance without an id or a plan is not the platform's and is thrown, not guessed.
    /// </summary>
    /// <param name="instance">The instance.</param>
    [Theory]
    [InlineData("{\"type\":\"g6-nanode-1\"}")]
    [InlineData("{\"id\":0,\"type\":\"g6-nanode-1\"}")]
    [InlineData("{\"id\":5001}")]
    [InlineData("{}")]
    public async Task GetInstance_InstanceWithoutIdOrPlan_Throws(string instance)
    {
        Cloud.Override = _ => Text(HttpStatusCode.OK, instance);

        await Assert.ThrowsAsync<LinodeApiException>(() => Client().GetInstanceAsync(5001, CancellationToken.None));
    }

    /// <summary>
    /// A member name in another case is not the platform's member: the answer is read exactly, not leniently.
    /// </summary>
    [Fact]
    public async Task GetInstance_MemberNamesInOtherCase_AreNotRead()
    {
        Cloud.Override = _ => Text(HttpStatusCode.OK, "{\"Id\":5001,\"Type\":\"g6-nanode-1\"}");

        await Assert.ThrowsAsync<LinodeApiException>(() => Client().GetInstanceAsync(5001, CancellationToken.None));
    }

    /// <summary>
    /// A number that arrives as text is not a number: the answer is read exactly, not leniently.
    /// </summary>
    [Fact]
    public async Task GetInstance_NumberInText_IsNotRead()
    {
        Cloud.Override = _ => Text(HttpStatusCode.OK, "{\"id\":\"5001\",\"type\":\"g6-nanode-1\"}");

        var thrown = await Assert.ThrowsAsync<LinodeApiException>(
            () => Client().GetInstanceAsync(5001, CancellationToken.None));

        Assert.Contains("not the expected JSON", thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A not found answer whose body is not the platform's own error is never taken for an instance that is gone.
    /// </summary>
    /// <param name="body">The body of the not found answer.</param>
    [Theory]
    [InlineData("{\"errors\":[{\"reason\":\"gone\"}]}")]
    [InlineData("{\"Errors\":[{\"reason\":\"Not found\"}]}")]
    [InlineData("{\"errors\":[{\"Reason\":\"Not found\"}]}")]
    [InlineData("{\"errors\":\"Not found\"}")]
    public async Task DeleteInstance_NotFoundThatIsNotReadExactly_IsNeverTakenForGone(string body)
    {
        var instance = Cloud.AddInstance("web-0142");
        Cloud.Override = request => request.Method == HttpMethod.Get ? Text(HttpStatusCode.NotFound, body) : null;

        await Assert.ThrowsAsync<LinodeApiException>(
            () => Client().DeleteInstanceAsync(instance.Id, CancellationToken.None));
    }

    /// <summary>
    /// An answer that is larger than the limit, by its announced length, is thrown before it is read.
    /// </summary>
    [Fact]
    public async Task GetInstance_AnnouncedLengthAboveTheLimit_Throws()
    {
        Cloud.Override = _ => Text(HttpStatusCode.OK, new string('x', 2048));
        var client = Client(new LinodeLimits(TimeSpan.FromSeconds(5), 1024));

        var thrown = await Assert.ThrowsAsync<LinodeApiException>(
            () => client.GetInstanceAsync(5001, CancellationToken.None));

        Assert.Contains("larger", thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// An answer whose length is not announced and that never ends is cut off at the limit, whatever its status.
    /// </summary>
    /// <param name="status">The status of the answer.</param>
    [Theory]
    [InlineData(HttpStatusCode.OK)]
    [InlineData(HttpStatusCode.NotFound)]
    public async Task GetInstance_EndlessAnswer_IsCutOffAtTheLimit(HttpStatusCode status)
    {
        Cloud.Override = _ => new HttpResponseMessage(status) { Content = new GeneratedContent(GeneratedBody.Endless) };
        var client = Client(new LinodeLimits(TimeSpan.FromSeconds(30), 64 * 1024));

        var thrown = await Assert.ThrowsAsync<LinodeApiException>(
            () => client.GetInstanceAsync(5001, CancellationToken.None));

        Assert.Contains("larger", thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// An answer whose body stops coming is given up when the clock reaches the deadline, and thrown.
    /// </summary>
    [Fact]
    public async Task GetInstance_BodyThatStalls_ThrowsWhenTheClockReachesTheDeadline()
    {
        Cloud.Override = _ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new GeneratedContent(GeneratedBody.Stalls),
        };
        var call = Client().GetInstanceAsync(5001, CancellationToken.None);

        Clock.Advance(LinodeLimits.Default.Deadline);

        var thrown = await Assert.ThrowsAsync<LinodeApiException>(() => call);
        Assert.Equal(LinodeApiFailureKind.TimedOut, thrown.Kind);
        Assert.Contains("deadline", thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A platform that never answers is given up when the clock reaches the deadline, and thrown.
    /// </summary>
    [Fact]
    public async Task GetInstance_PlatformThatNeverAnswers_ThrowsWhenTheClockReachesTheDeadline()
    {
        Cloud.Stalled = true;
        var call = Client().GetInstanceAsync(5001, CancellationToken.None);

        Clock.Advance(LinodeLimits.Default.Deadline - TimeSpan.FromSeconds(1));
        Assert.False(call.IsCompleted);
        Clock.Advance(TimeSpan.FromSeconds(1));

        var thrown = await Assert.ThrowsAsync<LinodeApiException>(() => call);
        Assert.Equal(LinodeApiFailureKind.TimedOut, thrown.Kind);
        Assert.Contains("deadline", thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A caller who gives up while the platform stalls gets the cancellation, not a platform fault.
    /// </summary>
    [Fact]
    public async Task GetInstance_CallerCancelsWhileThePlatformStalls_PropagatesTheCancellation()
    {
        Cloud.Stalled = true;
        using var cancelled = new CancellationTokenSource();
        var call = Client().GetInstanceAsync(5001, cancelled.Token);

        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => call);
    }

    /// <summary>
    /// A rate limit, a server error and any other client error that is not a clear refusal are thrown with the kind
    /// that tells them apart, and the message names the status.
    /// </summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="expected">The kind of failure.</param>
    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests, LinodeApiFailureKind.RateLimited)]
    [InlineData(HttpStatusCode.InternalServerError, LinodeApiFailureKind.ServerError)]
    [InlineData(HttpStatusCode.BadGateway, LinodeApiFailureKind.ServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable, LinodeApiFailureKind.ServerError)]
    [InlineData(HttpStatusCode.BadRequest, LinodeApiFailureKind.Unexpected)]
    [InlineData(HttpStatusCode.Conflict, LinodeApiFailureKind.Unexpected)]
    public async Task GetInstance_AnswerThatIsNotARefusal_ThrowsWithItsKind(
        HttpStatusCode status,
        LinodeApiFailureKind expected)
    {
        Cloud.Override = _ => FakeLinode.Error(status);

        var thrown = await Assert.ThrowsAsync<LinodeApiException>(
            () => Client().GetInstanceAsync(5001, CancellationToken.None));

        Assert.Equal(expected, thrown.Kind);
        Assert.Equal($"Linode get instance failed with HTTP {(int)status}: unexpected answer.", thrown.Message);
    }

    /// <summary>
    /// A transport fault, whatever type it has, is thrown as the plugin's own exception of the unreachable kind, with
    /// no inner exception and nothing of the fault's text.
    /// </summary>
    /// <param name="fault">The kind of fault.</param>
    [Theory]
    [InlineData("request")]
    [InlineData("io")]
    [InlineData("httpio")]
    public async Task GetInstance_TransportFault_IsUnreachableAndRevealsNothingOfTheFault(string fault)
    {
        Cloud.Override = _ => throw TransportFault(fault);

        var thrown = await Assert.ThrowsAsync<LinodeApiException>(
            () => Client().GetInstanceAsync(5001, CancellationToken.None));

        Assert.Equal(LinodeApiFailureKind.Unreachable, thrown.Kind);
        Assert.Null(thrown.InnerException);
        Assert.DoesNotContain("marker-7731", thrown.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("api.linode.com", thrown.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    /// A connection that breaks while the body is read is the same unreachable fault.
    /// </summary>
    [Fact]
    public async Task GetInstance_ConnectionBreaksWhileTheBodyIsRead_IsUnreachable()
    {
        Cloud.Override = _ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new GeneratedContent(GeneratedBody.Breaks),
        };

        var thrown = await Assert.ThrowsAsync<LinodeApiException>(
            () => Client().GetInstanceAsync(5001, CancellationToken.None));

        Assert.Equal(LinodeApiFailureKind.Unreachable, thrown.Kind);
        Assert.Null(thrown.InnerException);
        Assert.DoesNotContain("api.linode.com", thrown.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    /// A redirect the transport did not follow leaves the outcome unknown, whatever its status.
    /// </summary>
    /// <param name="status">The redirect status.</param>
    [Theory]
    [InlineData(HttpStatusCode.MovedPermanently)]
    [InlineData(HttpStatusCode.Found)]
    [InlineData(HttpStatusCode.TemporaryRedirect)]
    [InlineData(HttpStatusCode.PermanentRedirect)]
    public async Task GetInstance_RedirectThatWasNotFollowed_Throws(HttpStatusCode status)
    {
        Cloud.Override = _ =>
        {
            var redirect = new HttpResponseMessage(status);
            redirect.Headers.Location = new Uri("https://other.example.test/v4/linode/instances");
            return redirect;
        };

        var thrown = await Assert.ThrowsAsync<LinodeApiException>(
            () => Client().GetInstanceAsync(5001, CancellationToken.None));

        Assert.Equal(LinodeApiFailureKind.Unexpected, thrown.Kind);
        Assert.Equal(
            $"Linode get instance failed with HTTP {(int)status}: the platform answered with a redirect.",
            thrown.Message);
    }

    /// <summary>
    /// An answer that finally came from another address, because the transport followed a redirect, is not the
    /// platform's and is thrown, even when it looks like a good answer.
    /// </summary>
    /// <param name="address">The address the answer finally came from.</param>
    [Theory]
    [InlineData("https://other.example.test/v4/linode/instances/5001")]
    [InlineData("http://api.linode.com/v4/linode/instances/5001")]
    [InlineData("https://api.linode.com:8443/v4/linode/instances/5001")]
    public async Task GetInstance_AnswerThatCameFromAnotherAddress_Throws(string address)
    {
        Cloud.Override = _ =>
        {
            var answer = Text(HttpStatusCode.OK, GoodInstance);
            answer.RequestMessage = new HttpRequestMessage(HttpMethod.Get, address);
            return answer;
        };

        var thrown = await Assert.ThrowsAsync<LinodeApiException>(
            () => Client().GetInstanceAsync(5001, CancellationToken.None));

        Assert.Equal(LinodeApiFailureKind.Unexpected, thrown.Kind);
        Assert.Contains("did not come from", thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// An instance that vanishes while the client waits for it is not taken for a change that happened: the call
    /// throws.
    /// </summary>
    [Fact]
    public async Task Boot_InstanceVanishesWhileWaiting_Throws()
    {
        var instance = Cloud.AddInstance("web-0142", "offline");
        var boot = $"linode/instances/{instance.Id}/boot";
        Cloud.Override = request => request.Method == HttpMethod.Get && Cloud.Count(HttpMethod.Post, boot) > 0
            ? FakeLinode.Error(HttpStatusCode.NotFound)
            : null;

        var thrown = await Assert.ThrowsAsync<LinodeApiException>(
            () => Client().BootAsync(instance.Id, CancellationToken.None));

        Assert.Contains("could not be read while waiting", thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A wait is bounded on the clock, not by the number of reads: reads that take twenty-five seconds each use the
    /// time up, so the wait gives up after four of them and three pauses instead of thirty.
    /// </summary>
    [Fact]
    public async Task Boot_ReadsThatTakeLong_AreBoundedByTheTimeOnTheClock()
    {
        var instance = Cloud.AddInstance("web-0142", "offline");
        Cloud.ActionPolls = 1000;
        Cloud.Override = request => request.Method == HttpMethod.Get ? SlowRead(TimeSpan.FromSeconds(25)) : null;

        var thrown = await Assert.ThrowsAsync<LinodeApiException>(
            () => Client().BootAsync(instance.Id, CancellationToken.None));

        Assert.Equal(LinodeApiFailureKind.Unsettled, thrown.Kind);
        Assert.Equal(3, Clock.Pauses);
    }

    /// <summary>
    /// A rebuild is not over when the platform still shows the instance as it was, up and running: the wait goes on
    /// until the instance has been seen to change, and only then accepts it as up.
    /// </summary>
    [Fact]
    public async Task Rebuild_PlatformShowsTheOldStateFirst_WaitsUntilTheChangeHasBeenSeen()
    {
        var instance = Cloud.AddInstance("web-0142");
        Cloud.StaleReads = 2;

        var result = await Client().RebuildAsync(
            instance.Id,
            "linode/debian12",
            new LinodeRootPassword("Sample-pass-9154"),
            null,
            CancellationToken.None);

        Assert.Null(result.Failure);
        Assert.True(result.Value.IsRunning);
        Assert.Equal(3, Clock.Pauses);
        Assert.Equal(LinodePolling.Interval * 3, Clock.Elapsed);
    }

    /// <summary>
    /// A rebuild whose change the platform never shows is thrown after the bounded wait.
    /// </summary>
    [Fact]
    public async Task Rebuild_ChangeNeverShows_ThrowsAfterNinetySeconds()
    {
        var instance = Cloud.AddInstance("web-0142");
        Cloud.StaleReads = 1000;

        var thrown = await Assert.ThrowsAsync<LinodeApiException>(
            () => Client().RebuildAsync(
                instance.Id,
                "linode/debian12",
                new LinodeRootPassword("Sample-pass-9154"),
                null,
                CancellationToken.None));

        Assert.Equal(LinodeApiFailureKind.Unsettled, thrown.Kind);
        Assert.Contains("did not show the change", thrown.Message, StringComparison.Ordinal);
        Assert.Equal(TimeSpan.FromSeconds(90), Clock.Elapsed);
    }

    /// <summary>
    /// A rebuild sends the key in the <c>authorized_keys</c> member, and leaves the member out when there is no key.
    /// </summary>
    /// <param name="key">The key to send, or <see langword="null"/> for none.</param>
    [Theory]
    [InlineData("ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAAISAMPLEKEYONLY owner@example.test")]
    [InlineData(null)]
    public async Task Rebuild_SendsTheKeyInTheAuthorizedKeysMemberOnlyWhenThereIsOne(string? key)
    {
        var instance = Cloud.AddInstance("web-0142");

        await Client().RebuildAsync(
            instance.Id,
            "linode/debian12",
            new LinodeRootPassword("Sample-pass-9154"),
            key,
            CancellationToken.None);

        using var body = JsonDocument.Parse(Assert.Single(Cloud.Requests, request => request.Body.Length > 0).Body);
        var root = body.RootElement;
        Assert.True(root.GetProperty("booted").GetBoolean());
        if (key is null)
        {
            Assert.False(root.TryGetProperty("authorized_keys", out _));
            return;
        }

        Assert.Equal(key, Assert.Single(root.GetProperty("authorized_keys").EnumerateArray()).GetString());
    }

    /// <summary>
    /// A create that asks for the paid backups and no boot sends both choices, and waits for the instance to be off
    /// instead of running.
    /// </summary>
    [Fact]
    public async Task CreateInstance_BackupsOnAndNotBooted_SendsBothChoicesAndWaitsForOff()
    {
        var instance = new LinodeNewInstance(
            "web-0142",
            "us-east",
            "g6-nanode-1",
            "linode/ubuntu24.04",
            42,
            null,
            new LinodeRootPassword("Sample-pass-9154"),
            new LinodeInstanceOptions(true, false));

        var result = await Client().CreateInstanceAsync(instance, CancellationToken.None);

        using var body = JsonDocument.Parse(Assert.Single(Cloud.Requests, request => request.Body.Length > 0).Body);
        Assert.Null(result.Failure);
        Assert.True(result.Value.IsPoweredOff);
        Assert.True(body.RootElement.GetProperty("backups_enabled").GetBoolean());
        Assert.False(body.RootElement.GetProperty("booted").GetBoolean());
    }

    /// <summary>
    /// A resize is over only when the platform shows the new plan on a settled instance.
    /// </summary>
    [Fact]
    public async Task Resize_WaitsUntilTheNewPlanIsShownOnASettledInstance()
    {
        var instance = Cloud.AddInstance("web-0142");

        var result = await Client().ResizeAsync(instance.Id, "g6-standard-2", false, CancellationToken.None);

        Assert.Null(result.Failure);
        Assert.Equal("g6-standard-2", result.Value.PlanId);
        Assert.True(result.Value.IsSettled);
        Assert.Equal(1, Clock.Pauses);
    }

    /// <summary>
    /// A platform that shows the new plan while the instance still runs does not end the wait early: the move counts as
    /// over only after the instance has been seen migrating, so the wait outlasts the reads that show the new plan
    /// first and the read that shows the move.
    /// </summary>
    [Fact]
    public async Task Resize_PlatformShowsTheNewPlanBeforeTheStatusLeavesRunning_WaitsUntilTheMoveHasBeenSeen()
    {
        var instance = Cloud.AddInstance("web-0142");
        Cloud.ResizeLeadReads = 2;

        var result = await Client().ResizeAsync(instance.Id, "g6-standard-2", false, CancellationToken.None);

        Assert.Null(result.Failure);
        Assert.Equal("g6-standard-2", result.Value.PlanId);
        Assert.True(result.Value.IsRunning);
        Assert.Equal(Cloud.ResizeLeadReads + Cloud.ActionPolls, Clock.Pauses);
    }

    /// <summary>
    /// A move that the platform never shows, because it keeps the old status with the new plan, is thrown as unsettled
    /// after the bounded wait instead of being taken for finished.
    /// </summary>
    [Fact]
    public async Task Resize_MoveNeverShows_ThrowsUnsettledAfterNinetySeconds()
    {
        var instance = Cloud.AddInstance("web-0142");
        Cloud.ResizeLeadReads = 1000;

        var thrown = await Assert.ThrowsAsync<LinodeApiException>(
            () => Client().ResizeAsync(instance.Id, "g6-standard-2", false, CancellationToken.None));

        Assert.Equal(LinodeApiFailureKind.Unsettled, thrown.Kind);
        Assert.Contains("did not show the change", thrown.Message, StringComparison.Ordinal);
        Assert.Equal(TimeSpan.FromSeconds(90), Clock.Elapsed);
    }

    /// <summary>
    /// An instance that ran before the move is settled only when the platform has booted it, and the client sends no
    /// boot of its own.
    /// </summary>
    [Fact]
    public async Task Resize_InstanceThatRanBefore_WaitsForThePlatformToBootIt()
    {
        var instance = Cloud.AddInstance("web-0142");

        var result = await Client().ResizeAsync(instance.Id, "g6-standard-2", true, CancellationToken.None);

        Assert.Null(result.Failure);
        Assert.True(result.Value.IsRunning);
        Assert.Equal(0, Cloud.Count(HttpMethod.Post, $"linode/instances/{instance.Id}/boot"));
    }

    /// <summary>
    /// An instance that ran before the move and that the platform leaves off is thrown as unsettled, because the client
    /// does not boot it; the retry of the operation does.
    /// </summary>
    [Fact]
    public async Task Resize_InstanceThatRanBeforeAndThePlatformLeavesOff_ThrowsUnsettled()
    {
        var instance = Cloud.AddInstance("web-0142");
        Cloud.ResizeBoots = false;

        var thrown = await Assert.ThrowsAsync<LinodeApiException>(
            () => Client().ResizeAsync(instance.Id, "g6-standard-2", true, CancellationToken.None));

        Assert.Equal(LinodeApiFailureKind.Unsettled, thrown.Kind);
        Assert.Equal(0, Cloud.Count(HttpMethod.Post, $"linode/instances/{instance.Id}/boot"));
    }

    /// <summary>
    /// A bad request to the call that resets a root password that names the password field is a refused password,
    /// whatever the reason says; it is logged as a warning with the call and the status.
    /// </summary>
    [Fact]
    public async Task ResetRootPassword_BadRequestNamingThePasswordField_IsPasswordRejectedWhateverTheReasonSays()
    {
        var instance = Cloud.AddInstance("web-0142", "offline");
        Cloud.Override = _ => FakeLinode.Error(
            HttpStatusCode.BadRequest,
            "label web-0142 is already used",
            LinodeRootPassword.FieldName);

        var result = await Client().ResetRootPasswordAsync(
            instance.Id,
            new LinodeRootPassword("Sample-pass-9154"),
            CancellationToken.None);

        Assert.Equal(LinodeFailure.PasswordRejected, result.Failure);
        var warning = Assert.Single(Log.Entries);
        Assert.Equal("Linode reset root password was refused (HTTP 400).", warning.Text);
    }

    /// <summary>
    /// A bad request to the call that resets a root password that names no field, or another one, such as one about
    /// the state of the instance, is not a refused password but is thrown, so the host retries.
    /// </summary>
    /// <param name="field">The field the error names, or <see langword="null"/> for none.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("type")]
    public async Task ResetRootPassword_BadRequestNotNamingThePasswordField_IsThrown(string? field)
    {
        var instance = Cloud.AddInstance("web-0142", "offline");
        Cloud.Override = _ => FakeLinode.Error(HttpStatusCode.BadRequest, "Linode busy.", field);

        var thrown = await Assert.ThrowsAsync<LinodeApiException>(
            () => Client().ResetRootPasswordAsync(
                instance.Id,
                new LinodeRootPassword("Sample-pass-9154"),
                CancellationToken.None));

        Assert.Equal(LinodeApiFailureKind.Unexpected, thrown.Kind);
        Assert.Equal("Linode reset root password failed with HTTP 400: unexpected answer.", thrown.Message);
    }

    /// <summary>
    /// A bad request to the call that resets a root password whose body is not the platform's error shape, such as the
    /// page of a proxy, is not a refusal but is thrown.
    /// </summary>
    [Fact]
    public async Task ResetRootPassword_BadRequestWithoutTheErrorShape_IsThrown()
    {
        var instance = Cloud.AddInstance("web-0142", "offline");
        Cloud.Override = _ => Text(HttpStatusCode.BadRequest, "<html>Bad request</html>");

        var thrown = await Assert.ThrowsAsync<LinodeApiException>(
            () => Client().ResetRootPasswordAsync(
                instance.Id,
                new LinodeRootPassword("Sample-pass-9154"),
                CancellationToken.None));

        Assert.Equal(LinodeApiFailureKind.Unexpected, thrown.Kind);
        Assert.Equal("Linode reset root password failed with HTTP 400: unexpected answer.", thrown.Message);
    }

    /// <summary>
    /// A refusal the client classifies is returned as a failure and logged as a warning with the call and the status.
    /// </summary>
    [Fact]
    public async Task GetInstance_UnknownInstance_IsAFailureAndLogsTheCallAndTheStatus()
    {
        var result = await Client().GetInstanceAsync(999999, CancellationToken.None);

        Assert.Equal(LinodeFailure.NotFound, result.Failure);
        var warning = Assert.Single(Log.Entries);
        Assert.Equal("Linode get instance was refused (HTTP 404).", warning.Text);
    }

    /// <summary>
    /// The plugin reads a 3xx answer as it is and never follows it, so it relies on a client that does not follow
    /// redirects; the SDK contract proves that the kind of client a host hands out returns the redirect untouched.
    /// </summary>
    /// <returns>A task that finishes when the check has run.</returns>
    [Fact]
    public async Task Transport_Client_DoesNotFollowARedirect()
    {
        await PluginHttpContract.AssertRedirectIsNotFollowedAsync(
            () => new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false }));
    }
}
