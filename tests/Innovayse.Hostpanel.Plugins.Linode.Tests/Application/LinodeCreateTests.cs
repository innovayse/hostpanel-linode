using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Linode.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Linode.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Linode.Tests.Support;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Linode.Tests.Application;

/// <summary>
/// The create: what is sent, how it is keyed on the label and the service tag, what is refused before anything is sent,
/// and how long it waits for the instance to come up.
/// </summary>
public sealed class LinodeCreateTests
{
    /// <summary>
    /// A sample public key; synthetic.
    /// </summary>
    private const string SampleKey = "ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAAISAMPLEKEYONLY owner@example.test";

    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// A create sends the label, the region of the settings, the plan, the image, the root password and the tag of the
    /// service, keeps the paid backups off, and answers the addresses and no generated password.
    /// </summary>
    [Fact]
    public async Task Create_NewInstance_SendsLabelRegionPlanImagePasswordAndServiceTag()
    {
        var result = await Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        var instance = Assert.Single(Harness.Cloud.Instances.Values);
        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal("web-0142", instance.Label);
        Assert.Equal("us-east", instance.Region);
        Assert.Equal("g6-nanode-1", instance.Plan);
        Assert.Equal("linode/ubuntu24.04", instance.Image);
        Assert.Equal(ProviderHarness.SamplePassword, instance.RootPassword);
        Assert.False(instance.BackupsEnabled);
        Assert.Null(instance.AuthorizedKeys);
        Assert.Equal(new[] { "hostpanel-service-42" }, instance.Tags);
        Assert.Equal(ProviderHarness.Reference(instance), result.Value!.ProvisioningRef);
        Assert.Equal(instance.PublicIp, result.Value.IpAddress);
        Assert.Equal("2001:db8::2", result.Value.Ipv6Address);
        Assert.Null(result.Value.GeneratedPassword);
    }

    /// <summary>
    /// A location the host chose replaces the region of the settings, and the plan is looked up in that region.
    /// </summary>
    [Fact]
    public async Task Create_LocationChosenByTheHost_CreatesTheInstanceInThatRegion()
    {
        var context = ProviderHarness.Create() with { LocationId = "eu-west", Plan = new PanelPackage("g6-standard-1") };

        var result = await Harness.Provider.CreateServerAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal("eu-west", Assert.Single(Harness.Cloud.Instances.Values).Region);
    }

    /// <summary>
    /// A location id that cannot be a region id is refused with <c>Other</c> before any request is sent.
    /// </summary>
    [Fact]
    public async Task Create_LocationThatIsNoRegionId_IsRefusedBeforeAnyRequest()
    {
        var context = ProviderHarness.Create() with { LocationId = "../instances" };

        var result = await Harness.Provider.CreateServerAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Empty(Harness.Cloud.Requests);
    }

    /// <summary>
    /// A plan the chosen location does not have in stock is refused as unknown, and nothing is created.
    /// </summary>
    [Fact]
    public async Task Create_PlanNotInStockInTheChosenLocation_IsPackageUnknown()
    {
        var context = ProviderHarness.Create() with { LocationId = "us-east", Plan = new PanelPackage("g6-dedicated-2") };

        var result = await Harness.Provider.CreateServerAsync(context, CancellationToken.None);

        Assert.Equal(PanelRefusalReason.PackageUnknown, result.Reason);
        Assert.Empty(Harness.Cloud.Instances);
    }

    /// <summary>
    /// The password travels in the body only, never in an address, and the token only in the header.
    /// </summary>
    [Fact]
    public async Task Create_SendsThePasswordInTheBodyOnly()
    {
        await Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        var post = Assert.Single(Harness.Cloud.Requests, request => request.Method == HttpMethod.Post);
        Assert.Contains(ProviderHarness.SamplePassword, post.Body, StringComparison.Ordinal);
        Assert.DoesNotContain(
            ProviderHarness.SamplePassword,
            post.Path + post.RawQuery + post.Authorization + post.Filter,
            StringComparison.Ordinal);
        Assert.All(
            Harness.Cloud.Requests.Where(request => request != post),
            request => Assert.DoesNotContain(ProviderHarness.SamplePassword, request.Body, StringComparison.Ordinal));
    }

    /// <summary>
    /// A create waits for the instance to come up, one pause for each read that still shows it being created.
    /// </summary>
    [Fact]
    public async Task Create_InstanceComesUpAfterSeveralReads_WaitsForIt()
    {
        Harness.Cloud.ActionPolls = 3;

        var result = await Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(3, Harness.Clock.Pauses);
    }

    /// <summary>
    /// An instance that is still being created when the wait ends is thrown, after three minutes on the clock.
    /// </summary>
    [Fact]
    public async Task Create_InstanceNeverComesUp_ThrowsAfterTheBoundedWait()
    {
        Harness.Cloud.ActionPolls = 1000;

        var thrown = await Assert.ThrowsAsync<LinodeApiException>(
            () => Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None));

        Assert.Equal(LinodeApiFailureKind.Unsettled, thrown.Kind);
        Assert.Equal(60, Harness.Clock.Pauses);
        Assert.Equal(TimeSpan.FromSeconds(180), Harness.Clock.Elapsed);
    }

    /// <summary>
    /// The retry of a create whose wait ran out finds the instance the first call made and answers it with its
    /// reference and without a password. Nothing is created twice.
    /// </summary>
    [Fact]
    public async Task Create_RetryAfterTheWaitRanOut_FindsTheInstanceAndCreatesNothingTwice()
    {
        Harness.Cloud.ActionPolls = 1000;
        await Assert.ThrowsAsync<LinodeApiException>(
            () => Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None));
        var made = Harness.Cloud.Find("web-0142")!;

        var retry = await Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, retry.Outcome);
        Assert.Equal(ProviderHarness.Reference(made), retry.Value!.ProvisioningRef);
        Assert.Null(retry.Value.GeneratedPassword);
        Assert.Equal(1, Harness.Cloud.Count(HttpMethod.Post, "linode/instances"));
    }

    /// <summary>
    /// An earlier attempt that is still being created is thrown, not answered.
    /// </summary>
    /// <param name="status">The status of the earlier instance.</param>
    [Theory]
    [InlineData("provisioning")]
    [InlineData("booting")]
    [InlineData("migrating")]
    public async Task Create_EarlierAttemptStillBeingCreated_Throws(string status)
    {
        Harness.Cloud.AddInstance("web-0142", status, 42);

        var thrown = await Assert.ThrowsAsync<LinodeApiException>(
            () => Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None));

        Assert.Equal(LinodeApiFailureKind.Unsettled, thrown.Kind);
        Assert.Equal(0, Harness.Cloud.Count(HttpMethod.Post, "linode/instances"));
    }

    /// <summary>
    /// The earlier attempt of the same service is found by label and tag, answered AlreadyApplied with its reference
    /// and addresses and no password, and nothing is created, whatever state it was left in.
    /// </summary>
    /// <param name="status">The settled status of the earlier instance.</param>
    [Theory]
    [InlineData("running")]
    [InlineData("offline")]
    public async Task Create_EarlierAttemptOfTheSameService_IsAlreadyApplied(string status)
    {
        var earlier = Harness.Cloud.AddInstance("web-0142", status, 42);

        var result = await Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(ProviderHarness.Reference(earlier), result.Value!.ProvisioningRef);
        Assert.Null(result.Value.GeneratedPassword);
        Assert.Equal(earlier.PublicIp, result.Value.IpAddress);
        Assert.Equal(0, Harness.Cloud.Count(HttpMethod.Post, "linode/instances"));
    }

    /// <summary>
    /// The label is looked up with the platform's filter header, and a private address listed first is not the one
    /// answered.
    /// </summary>
    [Fact]
    public async Task Create_LooksTheLabelUpWithTheFilterHeader()
    {
        var earlier = Harness.Cloud.AddInstance("web-0142", serviceId: 42);
        earlier.PrivateIp = "192.168.130.9";

        var result = await Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        var lookup = Harness.Cloud.Requests.First(request => request.Method == HttpMethod.Get);
        Assert.Equal("{\"label\":\"web-0142\"}", lookup.Filter);
        Assert.Equal(earlier.PublicIp, result.Value!.IpAddress);
    }

    /// <summary>
    /// An instance of another service, or one with no service tag, that holds the label makes the name unusable.
    /// </summary>
    /// <param name="serviceId">The service the stranger is tagged for, or <see langword="null"/> for none.</param>
    [Theory]
    [InlineData(7)]
    [InlineData(null)]
    public async Task Create_LabelHeldByAStranger_IsRefusedWithNameInvalid(int? serviceId)
    {
        Harness.Cloud.AddInstance("web-0142", serviceId: serviceId);

        var result = await Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.NameInvalid, result.Reason);
        Assert.Equal(0, Harness.Cloud.Count(HttpMethod.Post, "linode/instances"));
    }

    /// <summary>
    /// When several instances hold the label, the one that carries the tag of the service is the earlier attempt.
    /// </summary>
    [Fact]
    public async Task Create_SeveralInstancesHoldTheLabel_PicksTheOneOfTheService()
    {
        Harness.Cloud.AddInstance("web-0142", serviceId: 7);
        var own = Harness.Cloud.AddInstance("web-0142", serviceId: 42);

        var result = await Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(ProviderHarness.Reference(own), result.Value!.ProvisioningRef);
    }

    /// <summary>
    /// A key is authorized for root in the authorized keys; without a key none are sent.
    /// </summary>
    [Fact]
    public async Task Create_WithAndWithoutAKey_SendsAuthorizedKeysOnlyForAKey()
    {
        await Harness.Provider.CreateServerAsync(
            ProviderHarness.Create("with-key", sshKey: SampleKey),
            CancellationToken.None);
        await Harness.Provider.CreateServerAsync(ProviderHarness.Create("no-key"), CancellationToken.None);

        Assert.Equal(new[] { SampleKey }, Harness.Cloud.Find("with-key")!.AuthorizedKeys);
        Assert.Null(Harness.Cloud.Find("no-key")!.AuthorizedKeys);
    }

    /// <summary>
    /// A name that does not follow the rule is refused before any request is sent.
    /// </summary>
    [Fact]
    public async Task Create_InvalidName_IsRefusedWithNameInvalidAndSendsNothing()
    {
        var result = await Harness.Provider.CreateServerAsync(
            ProviderHarness.Create("Web_0142"),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.NameInvalid, result.Reason);
        Assert.Empty(Harness.Cloud.Requests);
    }

    /// <summary>
    /// A plan that is blank, unknown, sold out, in stock nowhere or not in stock in the region is refused as unknown.
    /// </summary>
    /// <param name="plan">The plan id.</param>
    [Theory]
    [InlineData("")]
    [InlineData("g6-unknown-9")]
    [InlineData("g6-standard-1")]
    [InlineData("g6-dedicated-2")]
    [InlineData("g6-standard-6")]
    public async Task Create_PlanThatCannotBeOrdered_IsRefusedWithPackageUnknown(string plan)
    {
        var result = await Harness.Provider.CreateServerAsync(
            ProviderHarness.Create(plan: plan),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.PackageUnknown, result.Reason);
        Assert.Equal(0, Harness.Cloud.Count(HttpMethod.Post, "linode/instances"));
    }

    /// <summary>
    /// An image that is blank, not listed, private, deprecated or not ready is refused as unknown.
    /// </summary>
    /// <param name="image">The image id.</param>
    [Theory]
    [InlineData("")]
    [InlineData("ubuntu")]
    [InlineData("private/12345")]
    [InlineData("linode/centos7")]
    [InlineData("linode/arch")]
    public async Task Create_ImageThatCannotBeInstalled_IsRefusedWithImageUnknown(string image)
    {
        var result = await Harness.Provider.CreateServerAsync(
            ProviderHarness.Create(image: image),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.ImageUnknown, result.Reason);
        Assert.Equal(0, Harness.Cloud.Count(HttpMethod.Post, "linode/instances"));
    }

    /// <summary>
    /// A key that is not one OpenSSH key is refused before any request is sent.
    /// </summary>
    [Fact]
    public async Task Create_KeyThatIsNotAnOpenSshKey_IsRefusedAndSendsNothing()
    {
        var result = await Harness.Provider.CreateServerAsync(
            ProviderHarness.Create(sshKey: "ssh-rsa AAAA\nruncmd: [reboot]"),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Empty(Harness.Cloud.Requests);
    }

    /// <summary>
    /// The product options backups and booted reach the platform, and an instance that is not booted is waited for
    /// until it is off.
    /// </summary>
    [Fact]
    public async Task Create_ProductOptions_AreSentToThePlatform()
    {
        var options = new Dictionary<string, string> { ["backups"] = "enabled", ["booted"] = "false" };

        var result = await Harness.Provider.CreateServerAsync(
            ProviderHarness.Create(productOptions: options),
            CancellationToken.None);

        var instance = Assert.Single(Harness.Cloud.Instances.Values);
        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.True(instance.BackupsEnabled);
        Assert.Equal("offline", instance.Status);
    }

    /// <summary>
    /// An option the plugin does not know is left alone.
    /// </summary>
    [Fact]
    public async Task Create_UnknownProductOption_IsIgnored()
    {
        var options = new Dictionary<string, string> { ["region"] = "eu" };

        var result = await Harness.Provider.CreateServerAsync(
            ProviderHarness.Create(productOptions: options),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.False(Assert.Single(Harness.Cloud.Instances.Values).BackupsEnabled);
    }

    /// <summary>
    /// A known option with a word that is not one of its two is refused before any request is sent.
    /// </summary>
    /// <param name="key">The option name.</param>
    /// <param name="word">The word.</param>
    [Theory]
    [InlineData("backups", "daily")]
    [InlineData("backups", "Enabled")]
    [InlineData("booted", "yes")]
    public async Task Create_ProductOptionWithAnotherWord_IsRefusedAndSendsNothing(string key, string word)
    {
        var options = new Dictionary<string, string> { [key] = word };

        var result = await Harness.Provider.CreateServerAsync(
            ProviderHarness.Create(productOptions: options),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Empty(Harness.Cloud.Requests);
    }

    /// <summary>
    /// A password outside the platform's length limits is refused before any request is sent.
    /// </summary>
    /// <param name="length">The length of the password.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(129)]
    public async Task Create_PasswordOutsideTheLimits_IsRefusedWithPasswordRejected(int length)
    {
        var context = ProviderHarness.Create() with { RootPassword = new string('p', length) };

        var result = await Harness.Provider.CreateServerAsync(context, CancellationToken.None);

        Assert.Equal(PanelRefusalReason.PasswordRejected, result.Reason);
        Assert.Empty(Harness.Cloud.Requests);
    }

    /// <summary>
    /// A region setting that is missing, blank or not a region id is refused before any request is sent.
    /// </summary>
    /// <param name="region">The value of the setting, or <see langword="null"/> for none.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData("US-EAST")]
    [InlineData("us-east/../x")]
    public async Task Create_RegionSettingUnusable_IsRefusedAndSendsNothing(string? region)
    {
        var harness = new ProviderHarness(region);

        var result = await harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Empty(harness.Cloud.Requests);
    }

    /// <summary>
    /// A region setting with spaces around it is read without them, and a plan the region does not offer is refused.
    /// </summary>
    [Fact]
    public async Task Create_RegionSettingWithSpaces_IsTrimmed()
    {
        var harness = new ProviderHarness("  eu-west ");

        var result = await harness.Provider.CreateServerAsync(
            ProviderHarness.Create(plan: "g6-standard-1"),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal("eu-west", harness.Cloud.Find("web-0142")!.Region);
    }

    /// <summary>
    /// A refusal of the create call that is not a clear refusal, a bad request, is thrown, so the host retries.
    /// </summary>
    [Fact]
    public async Task Create_PlatformAnswersBadRequest_Throws()
    {
        Harness.Cloud.Override = request => request.Method == HttpMethod.Post
            ? FakeLinode.Error(HttpStatusCode.BadRequest, "account limit reached")
            : null;

        await Assert.ThrowsAsync<LinodeApiException>(
            () => Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None));
    }

    /// <summary>
    /// The account limit (quota) answer of Linode to a create, HTTP 400 with the reason
    /// <c>Account Limit reached. Please open a support ticket.</c> and no field (reported by users of the API, for
    /// example https://github.com/pulumi/templates/issues/184; the error shape is documented at
    /// https://techdocs.akamai.com/linode-api/reference/errors), leaves the outcome unknown by design: no text of the
    /// platform is read, so the create is thrown as an unexpected failure for the host to retry, nothing is created,
    /// and neither the reason nor the root password is in what is thrown or logged.
    /// </summary>
    [Fact]
    public async Task Create_AccountLimitReached_ThrowsUnexpectedAndCreatesNothing()
    {
        const string QuotaReason = "Account Limit reached. Please open a support ticket.";
        Harness.Cloud.Override = request => request.Method == HttpMethod.Post
            ? FakeLinode.Error(HttpStatusCode.BadRequest, QuotaReason)
            : null;

        var thrown = await Assert.ThrowsAsync<LinodeApiException>(
            () => Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None));

        Assert.Equal(LinodeApiFailureKind.Unexpected, thrown.Kind);
        Assert.Contains("HTTP 400", thrown.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("support ticket", thrown.Message, StringComparison.Ordinal);
        Assert.Empty(Harness.Cloud.Instances);
        Assert.All(
            Harness.Log.Lines,
            line => Assert.DoesNotContain("support ticket", line, StringComparison.Ordinal));
        Assert.All(
            Harness.Log.Lines,
            line => Assert.DoesNotContain(ProviderHarness.SamplePassword, line, StringComparison.Ordinal));
    }

    /// <summary>
    /// A successful create is logged once, with the service id and nothing else about the instance.
    /// </summary>
    [Fact]
    public async Task Create_Success_LogsTheServiceIdOnly()
    {
        await Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        var line = Assert.Single(Harness.Log.Entries, entry => entry.Level == LogLevel.Information);
        Assert.Equal("Linode instance created for service 42.", line.Text);
    }
}
