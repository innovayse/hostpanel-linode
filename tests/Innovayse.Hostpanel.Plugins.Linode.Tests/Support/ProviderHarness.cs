using System.Globalization;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Store;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.Linode.Application;
using Innovayse.Hostpanel.Plugins.Linode.Domain;
using Innovayse.Hostpanel.Plugins.Linode.Domain.Enums;
using Microsoft.Extensions.Configuration;

namespace Innovayse.Hostpanel.Plugins.Linode.Tests.Support;

/// <summary>
/// The provider wired the way the host wires it, with the real classes and only the outside faked: a fake Linode behind
/// a fake transport, a recording logger and a clock whose pauses take no time. It is the one place a provider is built
/// in the tests, and it also builds the contexts the tests send. The host name is the real one of the API, as the
/// plugin sends nothing anywhere else; the fake platform answers in its place.
/// </summary>
internal sealed class ProviderHarness
{
    /// <summary>
    /// The root password every sample create asks for; synthetic. The platform applies it.
    /// </summary>
    public const string SamplePassword = "Sample-pass-9154";

    /// <summary>
    /// The host name of the saved server: the API's own, which the fake platform answers.
    /// </summary>
    public const string Host = "api.linode.com";

    /// <summary>
    /// The region the plugin settings name.
    /// </summary>
    public const string Region = "us-east";

    /// <summary>
    /// The moment the clock starts at.
    /// </summary>
    public static readonly DateTimeOffset Now = new(2026, 11, 11, 9, 30, 0, TimeSpan.Zero);

    /// <summary>
    /// Initializes the harness with an empty account and the region set.
    /// </summary>
    public ProviderHarness()
        : this(Region)
    {
    }

    /// <summary>
    /// Initializes the harness with an empty account.
    /// </summary>
    /// <param name="region">
    /// The value of the region setting, or <see langword="null"/> to leave the setting out.
    /// </param>
    public ProviderHarness(string? region)
    {
        Cloud = new FakeLinode();
        Transport = new FakePanelTransport(Cloud);
        Log = new RecordingLogger<LinodeProvisioningProvider>();
        Clock = new SteppingClock(Now);
        Store = new InMemoryPluginStore();
        var settings = new Dictionary<string, string?>();
        if (region is not null)
        {
            settings["integration:linode:region"] = region;
        }

        Provider = new LinodeProvisioningProvider(
            new ConfigurationBuilder().AddInMemoryCollection(settings).Build(),
            Log,
            Transport,
            Store,
            Clock);
    }

    /// <summary>
    /// Gets the fake Linode.
    /// </summary>
    public FakeLinode Cloud { get; }

    /// <summary>
    /// Gets the fake transport.
    /// </summary>
    public FakePanelTransport Transport { get; }

    /// <summary>
    /// Gets the logger the provider writes to.
    /// </summary>
    public RecordingLogger<LinodeProvisioningProvider> Log { get; }

    /// <summary>
    /// Gets the plugin store the provider keeps its marks in.
    /// </summary>
    public InMemoryPluginStore Store { get; }

    /// <summary>
    /// Gets the clock, which counts the pauses and shows how long the plugin waited.
    /// </summary>
    public SteppingClock Clock { get; }

    /// <summary>
    /// Gets the provider under test.
    /// </summary>
    public LinodeProvisioningProvider Provider { get; }

    /// <summary>
    /// Builds the saved server of the fake, reached over HTTPS on the default port.
    /// </summary>
    /// <param name="key">The token to use; the fake accepts <see cref="FakeLinode.Token"/>.</param>
    /// <param name="useSsl">The server's SSL setting.</param>
    /// <returns>The server.</returns>
    public static PanelServerConnection Server(string? key = FakeLinode.Token, bool useSsl = true)
    {
        return new PanelServerConnection(7, "cloud-one", Host, null, null, useSsl, null, null, key);
    }

    /// <summary>
    /// Builds the service of a reference.
    /// </summary>
    /// <param name="reference">The instance's reference, or <see langword="null"/> for a create.</param>
    /// <returns>The service.</returns>
    public static PanelService Service(string? reference)
    {
        return new PanelService(42, reference);
    }

    /// <summary>
    /// Builds the context of an operation on one instance.
    /// </summary>
    /// <param name="instance">The instance the context is for.</param>
    /// <returns>The context.</returns>
    public static PanelAccountContext On(FakeInstance instance)
    {
        return new PanelAccountContext(Server(), Service(Reference(instance)));
    }

    /// <summary>
    /// Builds the context of an operation on a reference the platform does not hold.
    /// </summary>
    /// <returns>The context.</returns>
    public static PanelAccountContext OnUnknown()
    {
        return new PanelAccountContext(Server(), Service("999999"));
    }

    /// <summary>
    /// Tells whether the provider has a mark set on an instance, by reading the store the way the provider does.
    /// </summary>
    /// <param name="instance">The instance.</param>
    /// <param name="mark">The mark.</param>
    /// <returns><see langword="true"/> when the mark is set.</returns>
    public async Task<bool> IsMarkedAsync(FakeInstance instance, LinodeMark mark)
    {
        return await Store.GetAsync(LinodeMarkKeys.For(instance.Id, mark), CancellationToken.None) is not null;
    }

    /// <summary>
    /// Sets a mark on an instance, as if the provider had set it earlier.
    /// </summary>
    /// <param name="instance">The instance.</param>
    /// <param name="mark">The mark.</param>
    /// <returns>A task that completes when the mark is in the store.</returns>
    public Task MarkAsync(FakeInstance instance, LinodeMark mark)
    {
        return Store.SetAsync(LinodeMarkKeys.For(instance.Id, mark), LinodeMarkKeys.SetValue, CancellationToken.None);
    }

    /// <summary>
    /// Writes the reference of an instance as the host keeps it.
    /// </summary>
    /// <param name="instance">The instance.</param>
    /// <returns>The reference.</returns>
    public static string Reference(FakeInstance instance)
    {
        return instance.Id.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Builds a create for the sample client.
    /// </summary>
    /// <param name="name">The instance name the host chose.</param>
    /// <param name="plan">The plan id.</param>
    /// <param name="image">The image id.</param>
    /// <param name="sshKey">An SSH public key, or <see langword="null"/> for none.</param>
    /// <param name="productOptions">The product options the operator set, or <see langword="null"/> for none.</param>
    /// <returns>The context.</returns>
    public static VirtualServerCreateContext Create(
        string name = "web-0142",
        string plan = "g6-nanode-1",
        string image = "linode/ubuntu24.04",
        string? sshKey = null,
        IReadOnlyDictionary<string, string>? productOptions = null)
    {
        return new VirtualServerCreateContext(
            Server(),
            Service(null),
            new PanelClientRef("client-1", "owner@example.test", "Sample Client"),
            new PanelPackage(plan),
            image,
            name,
            SamplePassword,
            sshKey)
        {
            ProductOptions = productOptions,
        };
    }
}
