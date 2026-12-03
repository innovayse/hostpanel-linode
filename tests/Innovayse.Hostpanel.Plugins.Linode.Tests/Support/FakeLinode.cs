using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;

namespace Innovayse.Hostpanel.Plugins.Linode.Tests.Support;

/// <summary>
/// A small Linode API written from its documentation: instances, plans, images and the stock of a region, kept
/// in memory, with the token check and the error shape the plugin depends on. It records every request. A test can
/// force any answer or fault through <see cref="Override"/>, or make the platform never answer with
/// <see cref="Stalled"/>. A change takes effect at once and is shown to the first <see cref="ActionPolls"/> reads of
/// the instance as a state in between, which is how the plugin is made to wait. A rebuild is shown, for the first
/// <see cref="StaleReads"/> reads, as the instance was before the call at all.
/// </summary>
internal sealed class FakeLinode : HttpMessageHandler
{
    /// <summary>
    /// The API token the fake accepts; synthetic.
    /// </summary>
    public const string Token = "token-SAMPLE-0123456789ABCDEFGHIJ";

    /// <summary>
    /// The path prefix of the API.
    /// </summary>
    private const string Prefix = "/v4/";

    /// <summary>
    /// The regions the fake knows.
    /// </summary>
    private static readonly string[] KnownRegions = ["us-east", "eu-west"];

    /// <summary>
    /// The regions <c>GET /regions</c> lists: the two known ones, one listed twice, one in an outage, one without
    /// instances, and one whose stock list the platform does not know.
    /// </summary>
    private static readonly (string Id, string Label, string Country, string[] Capabilities, string Status)[] RegionList =
    [
        ("us-east", "Newark, NJ", "us", ["Linodes", "Block Storage"], "ok"),
        ("eu-west", "London, UK", "gb", ["Linodes"], "ok"),
        ("us-east", "Newark, NJ", "us", ["Linodes", "Block Storage"], "ok"),
        ("ap-south", "Singapore, SG", "sg", ["Linodes"], "outage"),
        ("us-iad", "Washington, DC", "us", ["Object Storage"], "ok"),
        ("br-gru", "Sao Paulo, BR", "br", ["Linodes"], "ok"),
    ];

    /// <summary>
    /// The plans the fake offers: one is listed twice, one is in stock in one region only, one is sold out in one
    /// region and one is in stock nowhere.
    /// </summary>
    private static readonly FakePlan[] Plans =
    [
        new("g6-nanode-1", 1, 1024, 25600, ["us-east", "eu-west"], []),
        new("g6-standard-2", 1, 4096, 81920, ["us-east", "eu-west"], []),
        new("g6-standard-4", 2, 8192, 163840, ["us-east", "eu-west"], []),
        new("g6-nanode-1", 1, 1024, 25600, ["us-east", "eu-west"], []),
        new("g6-standard-1", 1, 2048, 51200, ["eu-west"], []),
        new("g6-dedicated-2", 2, 4096, 81920, ["eu-west"], ["us-east"]),
        new("g6-standard-6", 4, 16384, 327680, [], []),
    ];

    /// <summary>
    /// The images the fake lists: one twice, one deprecated, one private and one that is not ready.
    /// </summary>
    private static readonly FakeImage[] Images =
    [
        new("linode/ubuntu24.04", "Ubuntu 24.04 LTS", true, false, "available"),
        new("linode/ubuntu24.04", "Ubuntu 24.04 LTS", true, false, "available"),
        new("linode/debian12", "Debian 12", true, false, "available"),
        new("linode/centos7", "CentOS 7", true, true, "available"),
        new("private/12345", "Own image", false, false, "available"),
        new("linode/arch", "Arch Linux", true, false, "creating"),
    ];

    /// <summary>
    /// The number the next instance gets.
    /// </summary>
    private int _nextNumber = 1;

    /// <summary>
    /// Gets the instances by id.
    /// </summary>
    public Dictionary<long, FakeInstance> Instances { get; } = [];

    /// <summary>
    /// Gets every request, in order.
    /// </summary>
    public List<RecordedRequest> Requests { get; } = [];

    /// <summary>
    /// Gets or sets how many reads show a state in between after a change; zero shows the end state at once.
    /// </summary>
    public int ActionPolls { get; set; } = 1;

    /// <summary>
    /// Gets or sets how many reads right after a rebuild still show the instance as it was before the call.
    /// </summary>
    public int StaleReads { get; set; } = 1;

    /// <summary>
    /// Gets or sets how many reads right after a resize already show the new plan while the status is still the one
    /// from before the call; zero shows the old plan until the move is over.
    /// </summary>
    public int ResizeLeadReads { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether a resize boots an instance that was running; when false it stays off.
    /// </summary>
    public bool ResizeBoots { get; set; } = true;

    /// <summary>
    /// Gets the root passwords the platform's strength check refuses: a reset with one of them is answered with HTTP
    /// 400.
    /// </summary>
    public HashSet<string> WeakPasswords { get; } = [];

    /// <summary>
    /// Gets or sets a value indicating whether the fake accepts every request and never answers it, until the caller
    /// gives up.
    /// </summary>
    public bool Stalled { get; set; }

    /// <summary>
    /// Gets or sets the most items the fake puts on a page, whatever the request asks for.
    /// </summary>
    public int PageLimit { get; set; } = 100;

    /// <summary>
    /// Gets or sets a value indicating whether the fake ignores the label filter of a list and answers every instance.
    /// </summary>
    public bool IgnoreLabelFilter { get; set; }

    /// <summary>
    /// Gets or sets a function that may answer a request in place of the fake, or return <see langword="null"/> to let
    /// it through.
    /// </summary>
    public Func<RecordedRequest, HttpResponseMessage?>? Override { get; set; }

    /// <summary>
    /// Gets or sets the token the fake accepts.
    /// </summary>
    public string AcceptedToken { get; set; } = Token;

    /// <summary>
    /// Builds an error answer in the shape of the platform: a list of errors with a reason.
    /// </summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="reason">
    /// The reason; <see langword="null"/> for the platform's own reason of the status. A test puts caller text in it
    /// to prove the plugin never reads it.
    /// </param>
    /// <param name="field">
    /// The request field the error is about, or <see langword="null"/> for an error without one.
    /// </param>
    /// <returns>The answer.</returns>
    public static HttpResponseMessage Error(HttpStatusCode status, string? reason = null, string? field = null)
    {
        var text = reason ?? status switch
        {
            HttpStatusCode.Unauthorized => "Invalid Token",
            HttpStatusCode.Forbidden => "Unauthorized",
            HttpStatusCode.NotFound => "Not found",
            _ => "synthetic reason",
        };
        return Json(
            status,
            new Dictionary<string, object?>
            {
                ["errors"] = new[] { Entry(text, field) },
            });
    }

    /// <summary>
    /// Builds one entry of the error list.
    /// </summary>
    /// <param name="reason">The reason.</param>
    /// <param name="field">
    /// The field, or <see langword="null"/> to leave it out as the platform does for a general error.
    /// </param>
    /// <returns>The entry.</returns>
    private static Dictionary<string, object?> Entry(string reason, string? field)
    {
        var entry = new Dictionary<string, object?> { ["reason"] = reason };
        if (field is not null)
        {
            entry["field"] = field;
        }

        return entry;
    }

    /// <summary>
    /// Builds a JSON answer.
    /// </summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="value">The body.</param>
    /// <returns>The answer.</returns>
    public static HttpResponseMessage Json(HttpStatusCode status, object value)
    {
        return new HttpResponseMessage(status)
        {
            Content = new StringContent(JsonSerializer.Serialize(value), Encoding.UTF8, "application/json"),
        };
    }

    /// <summary>
    /// Adds an instance.
    /// </summary>
    /// <param name="label">The label.</param>
    /// <param name="status">The <c>status</c> word.</param>
    /// <param name="serviceId">The service the instance is tagged for, or <see langword="null"/> for no tag.</param>
    /// <param name="plan">The id of the plan.</param>
    /// <returns>The instance.</returns>
    public FakeInstance AddInstance(
        string label,
        string status = "running",
        int? serviceId = 42,
        string plan = "g6-nanode-1")
    {
        var number = _nextNumber++;
        var instance = new FakeInstance
        {
            Id = 1000 + number,
            Label = label,
            Status = status,
            Plan = plan,
            DiskMegabytes = Plans.First(candidate => candidate.Id == plan).DiskMegabytes,
            PublicIp = "192.0.2." + (number % 250 + 1).ToString(CultureInfo.InvariantCulture),
            Ipv6 = "2001:db8::" + (number % 250 + 1).ToString("x", CultureInfo.InvariantCulture) + "/128",
        };
        if (serviceId is { } id)
        {
            instance.Tags.Add("hostpanel-service-" + id.ToString(CultureInfo.InvariantCulture));
        }

        Instances[instance.Id] = instance;
        return instance;
    }

    /// <summary>
    /// Finds an instance by label.
    /// </summary>
    /// <param name="label">The label.</param>
    /// <returns>The first instance with the label, or <see langword="null"/>.</returns>
    public FakeInstance? Find(string label)
    {
        return Instances.Values.FirstOrDefault(instance => instance.Label == label);
    }

    /// <summary>
    /// Counts the requests with a method and a path.
    /// </summary>
    /// <param name="method">The method.</param>
    /// <param name="path">The path below the version segment.</param>
    /// <returns>How many were sent.</returns>
    public int Count(HttpMethod method, string path)
    {
        return Requests.Count(request => request.Method == method && request.Path == Prefix + path);
    }

    /// <summary>
    /// Answers a request.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The answer.</returns>
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var answer = await RespondAsync(request, cancellationToken);

        // The real handler sets it to the request the answer finally came from, after any redirect; a test that
        // simulates a redirect sets its own.
        answer.RequestMessage ??= request;
        return answer;
    }

    /// <summary>
    /// Answers a request.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The answer.</returns>
    private async Task<HttpResponseMessage> RespondAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var uri = request.RequestUri ?? throw new InvalidOperationException("The request has no address.");
        var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
        var filter = request.Headers.TryGetValues("X-Filter", out var values) ? string.Join(",", values) : string.Empty;
        var recorded = new RecordedRequest(
            request.Method,
            uri.Scheme,
            uri.Host,
            uri.Port,
            uri.AbsolutePath,
            uri.Query,
            ParseQuery(uri.Query),
            body,
            filter,
            request.Headers.Authorization?.ToString() ?? string.Empty);
        Requests.Add(recorded);
        if (Override?.Invoke(recorded) is { } forced)
        {
            return forced;
        }

        if (Stalled)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
        }

        if (recorded.Authorization != "Bearer " + AcceptedToken)
        {
            return Error(HttpStatusCode.Unauthorized);
        }

        return Route(recorded);
    }

    /// <summary>
    /// Reads a query string.
    /// </summary>
    /// <param name="query">The query, with its leading question mark.</param>
    /// <returns>The arguments, decoded.</returns>
    private static Dictionary<string, string> ParseQuery(string query)
    {
        return query.TrimStart('?')
            .Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(pair => pair.Split('=', 2))
            .ToDictionary(
                parts => Uri.UnescapeDataString(parts[0]),
                parts => parts.Length > 1 ? Uri.UnescapeDataString(parts[1]) : string.Empty);
    }

    /// <summary>
    /// Describes an instance in the state a read shows.
    /// </summary>
    /// <param name="instance">The instance.</param>
    /// <param name="state">The state to show.</param>
    /// <returns>The description as the API gives it.</returns>
    private static Dictionary<string, object?> InstanceJson(FakeInstance instance, FakeState state)
    {
        var plan = Plans.First(candidate => candidate.Id == state.Plan);
        var addresses = new List<string>();
        if (instance.PrivateIp is { } privateIp)
        {
            addresses.Add(privateIp);
        }

        addresses.Add(instance.PublicIp);
        return new Dictionary<string, object?>
        {
            ["id"] = instance.Id,
            ["label"] = instance.Label,
            ["status"] = state.Status,
            ["type"] = state.Plan,
            ["region"] = instance.Region,
            ["image"] = instance.Image,
            ["tags"] = instance.Tags,
            ["ipv4"] = addresses,
            ["ipv6"] = instance.Ipv6,
            ["specs"] = new Dictionary<string, object?>
            {
                ["disk"] = instance.DiskMegabytes,
                ["memory"] = plan.RamMegabytes,
                ["vcpus"] = plan.Cpu,
                ["transfer"] = 1000,
            },
        };
    }

    /// <summary>
    /// Describes a plan.
    /// </summary>
    /// <param name="plan">The plan.</param>
    /// <returns>The description as the API gives it.</returns>
    private static Dictionary<string, object?> PlanJson(FakePlan plan)
    {
        return new Dictionary<string, object?>
        {
            ["id"] = plan.Id,
            ["label"] = plan.Id,
            ["vcpus"] = plan.Cpu,
            ["memory"] = plan.RamMegabytes,
            ["disk"] = plan.DiskMegabytes,
        };
    }

    /// <summary>
    /// Describes an image.
    /// </summary>
    /// <param name="image">The image.</param>
    /// <returns>The description as the API gives it.</returns>
    private static Dictionary<string, object?> ImageJson(FakeImage image)
    {
        return new Dictionary<string, object?>
        {
            ["id"] = image.Id,
            ["label"] = image.Label,
            ["is_public"] = image.IsPublic,
            ["deprecated"] = image.Deprecated,
            ["status"] = image.Status,
        };
    }

    /// <summary>
    /// Describes a region as <c>GET /regions</c> lists it.
    /// </summary>
    /// <param name="region">The region.</param>
    /// <returns>The region's members.</returns>
    private static Dictionary<string, object?> RegionJson(
        (string Id, string Label, string Country, string[] Capabilities, string Status) region)
    {
        return new Dictionary<string, object?>
        {
            ["id"] = region.Id,
            ["label"] = region.Label,
            ["country"] = region.Country,
            ["capabilities"] = region.Capabilities,
            ["status"] = region.Status,
            ["site_type"] = "core",
        };
    }

    /// <summary>
    /// Describes the stock of a region.
    /// </summary>
    /// <param name="region">The id of the region.</param>
    /// <returns>One entry for each plan the region lists.</returns>
    private static List<Dictionary<string, object?>> AvailabilityJson(string region)
    {
        return Plans
            .Where(plan => plan.Regions.Contains(region) || plan.SoldOut.Contains(region))
            .Select(plan => new Dictionary<string, object?>
            {
                ["region"] = region,
                ["plan"] = plan.Id,
                ["available"] = plan.Regions.Contains(region),
            })
            .ToList();
    }

    /// <summary>
    /// Builds a list answer.
    /// </summary>
    /// <param name="all">Every item.</param>
    /// <param name="query">The request's arguments.</param>
    /// <returns>The answer, holding the requested page.</returns>
    private HttpResponseMessage Page(List<Dictionary<string, object?>> all, IReadOnlyDictionary<string, string> query)
    {
        var page = query.TryGetValue("page", out var pageText) ? int.Parse(pageText, CultureInfo.InvariantCulture) : 1;
        var asked = query.TryGetValue("page_size", out var sizeText)
            ? int.Parse(sizeText, CultureInfo.InvariantCulture)
            : 25;
        var size = Math.Min(asked, PageLimit);
        var pages = Math.Max(1, (all.Count + size - 1) / size);
        return Json(
            HttpStatusCode.OK,
            new Dictionary<string, object?>
            {
                ["data"] = all.Skip((page - 1) * size).Take(size).ToList(),
                ["page"] = page,
                ["pages"] = pages,
                ["results"] = all.Count,
            });
    }

    /// <summary>
    /// Answers a request by its method and path.
    /// </summary>
    /// <param name="request">The request, already recorded and authorized.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage Route(RecordedRequest request)
    {
        var path = request.Path[Prefix.Length..].Split('/');
        return (request.Method.Method, path) switch
        {
            ("GET", ["linode", "instances"]) => ListInstances(request),
            ("POST", ["linode", "instances"]) => CreateInstance(request),
            ("GET", ["linode", "instances", var id]) => WithInstance(id, ReadInstance),
            ("GET", ["linode", "instances", var id, "stats"]) => WithInstance(id, Stats),
            ("GET", ["linode", "instances", var id, "transfer"]) => WithInstance(id, Transfer),
            ("DELETE", ["linode", "instances", var id]) => WithInstance(id, Delete),
            ("POST", ["linode", "instances", var id, var action]) =>
                WithInstance(id, instance => RunAction(instance, action, request)),
            ("GET", ["linode", "types"]) => Page(Plans.Select(PlanJson).ToList(), request.Query),
            ("GET", ["images"]) => Page(Images.Select(ImageJson).ToList(), request.Query),
            ("GET", ["regions"]) => Page(RegionList.Select(RegionJson).ToList(), request.Query),
            ("GET", ["regions", var region, "availability"]) => KnownRegions.Contains(region)
                ? Json(HttpStatusCode.OK, AvailabilityJson(region))
                : Error(HttpStatusCode.NotFound),
            _ => Error(HttpStatusCode.NotFound),
        };
    }

    /// <summary>
    /// Runs a function on the instance an id names, or answers not found.
    /// </summary>
    /// <param name="id">The id as text.</param>
    /// <param name="run">The function.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage WithInstance(string id, Func<FakeInstance, HttpResponseMessage> run)
    {
        return long.TryParse(id, out var number) && Instances.TryGetValue(number, out var instance)
            ? run(instance)
            : Error(HttpStatusCode.NotFound);
    }

    /// <summary>
    /// Lists instances, filtered by label when the filter header asks.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage ListInstances(RecordedRequest request)
    {
        string? label = null;
        if (request.Filter.Length > 0)
        {
            using var filter = JsonDocument.Parse(request.Filter);
            label = filter.RootElement.GetProperty("label").GetString();
        }

        var all = Instances.Values
            .OrderBy(instance => instance.Id)
            .Where(instance => IgnoreLabelFilter || label is null || instance.Label == label)
            .Select(instance => InstanceJson(instance, instance.Snapshot()))
            .ToList();
        return Page(all, request.Query);
    }

    /// <summary>
    /// Reads an instance, moving it one read towards its end state, or answers that a deleted one is gone.
    /// </summary>
    /// <param name="instance">The instance.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage ReadInstance(FakeInstance instance)
    {
        if (instance.DeleteReads is { } reads)
        {
            if (reads <= 0)
            {
                Instances.Remove(instance.Id);
                return Error(HttpStatusCode.NotFound);
            }

            instance.DeleteReads = reads - 1;
        }

        var state = instance.Peek();
        instance.Consume();
        return Json(HttpStatusCode.OK, InstanceJson(instance, state));
    }

    /// <summary>
    /// Creates an instance from the body of a create call.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage CreateInstance(RecordedRequest request)
    {
        using var body = JsonDocument.Parse(request.Body);
        var root = body.RootElement;
        var planId = root.GetProperty("type").GetString() ?? string.Empty;
        var region = root.GetProperty("region").GetString() ?? string.Empty;
        var image = root.GetProperty("image").GetString() ?? string.Empty;
        var plan = Plans.FirstOrDefault(candidate => candidate.Id == planId);
        if (plan is null || !plan.Regions.Contains(region) || Images.All(candidate => candidate.Id != image))
        {
            return Error(HttpStatusCode.BadRequest);
        }

        var booted = root.GetProperty("booted").GetBoolean();
        var instance = AddInstance(
            root.GetProperty("label").GetString() ?? string.Empty,
            booted ? "running" : "offline",
            null,
            planId);
        instance.Region = region;
        instance.Image = image;
        instance.RootPassword = root.GetProperty("root_pass").GetString();
        instance.BackupsEnabled = root.GetProperty("backups_enabled").GetBoolean();
        instance.AuthorizedKeys = root.TryGetProperty("authorized_keys", out var keys)
            ? keys.EnumerateArray().Select(key => key.GetString() ?? string.Empty).ToList()
            : null;
        instance.Tags = root.GetProperty("tags")
            .EnumerateArray()
            .Select(tag => tag.GetString() ?? string.Empty)
            .ToList();
        instance.Shown = new FakeState("provisioning", planId);
        instance.Pending = ActionPolls;
        return Json(HttpStatusCode.OK, InstanceJson(instance, instance.Peek()));
    }

    /// <summary>
    /// Answers the statistics of an instance: its processor samples, one pair of a time and a percent each, oldest
    /// first.
    /// </summary>
    /// <param name="instance">The instance.</param>
    /// <returns>The answer.</returns>
    private static HttpResponseMessage Stats(FakeInstance instance)
    {
        var cpu = instance.CpuSamples
            .Select((sample, index) => new[] { 1_700_000_000_000d + (index * 300_000d), sample })
            .ToList();
        return Json(
            HttpStatusCode.OK,
            new Dictionary<string, object?>
            {
                ["title"] = "sample",
                ["data"] = new Dictionary<string, object?> { ["cpu"] = cpu },
            });
    }

    /// <summary>
    /// Answers the traffic of an instance this month.
    /// </summary>
    /// <param name="instance">The instance.</param>
    /// <returns>The answer.</returns>
    private static HttpResponseMessage Transfer(FakeInstance instance)
    {
        return Json(
            HttpStatusCode.OK,
            new Dictionary<string, object?>
            {
                ["used"] = instance.TransferUsedBytes,
                ["quota"] = 1000,
                ["billable"] = 0,
            });
    }

    /// <summary>
    /// Deletes an instance; it is still found for as many reads as <see cref="ActionPolls"/> says.
    /// </summary>
    /// <param name="instance">The instance.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage Delete(FakeInstance instance)
    {
        instance.DeleteReads = ActionPolls;
        return Json(HttpStatusCode.OK, new Dictionary<string, object?>());
    }

    /// <summary>
    /// Sets the root password of an instance, which the platform allows only while the instance is off, and refuses
    /// with HTTP 400 when the password is one of <see cref="WeakPasswords"/>.
    /// </summary>
    /// <param name="instance">The instance.</param>
    /// <param name="request">The request.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage ResetPassword(FakeInstance instance, RecordedRequest request)
    {
        if (instance.Status is not ("offline" or "stopped"))
        {
            return Error(HttpStatusCode.BadRequest);
        }

        using var body = JsonDocument.Parse(request.Body);
        var password = body.RootElement.GetProperty("root_pass").GetString();
        if (password is not null && WeakPasswords.Contains(password))
        {
            return Error(HttpStatusCode.BadRequest, "Password does not meet strength requirement", "root_pass");
        }

        instance.RootPassword = password;
        return Json(HttpStatusCode.OK, new Dictionary<string, object?>());
    }

    /// <summary>
    /// Runs one action on an instance.
    /// </summary>
    /// <param name="instance">The instance.</param>
    /// <param name="action">The action name.</param>
    /// <param name="request">The request.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage RunAction(FakeInstance instance, string action, RecordedRequest request)
    {
        var empty = Json(HttpStatusCode.OK, new Dictionary<string, object?>());
        switch (action)
        {
            case "boot":
                instance.Change(ActionPolls, "booting", () => instance.Status = "running");
                return empty;
            case "shutdown":
                instance.Change(ActionPolls, "shutting_down", () => instance.Status = "offline");
                return empty;
            case "reboot":
                return empty;
            case "password":
                return ResetPassword(instance, request);
            case "resize":
                return Resize(instance, request, empty);
            case "rebuild":
                return Rebuild(instance, request);
            default:
                return Error(HttpStatusCode.NotFound);
        }
    }

    /// <summary>
    /// Moves an instance to another plan, powering it off and, when <see cref="ResizeBoots"/> says so, on again. The
    /// move is shown as the status <c>migrating</c>: the API documents a resize as a migration to a new host, and its
    /// status list has no word for a resize. The first <see cref="ResizeLeadReads"/> reads show the new plan before the
    /// status has left the one from before the call, and the move itself then keeps showing the new plan.
    /// </summary>
    /// <param name="instance">The instance.</param>
    /// <param name="request">The request.</param>
    /// <param name="empty">The answer of a call that returns nothing.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage Resize(FakeInstance instance, RecordedRequest request, HttpResponseMessage empty)
    {
        using var body = JsonDocument.Parse(request.Body);
        var plan = Plans.FirstOrDefault(candidate => candidate.Id == body.RootElement.GetProperty("type").GetString());
        if (plan is null)
        {
            return Error(HttpStatusCode.BadRequest);
        }

        var wasRunning = instance.Status == "running";
        var before = instance.Snapshot();
        instance.Change(
            ActionPolls,
            "migrating",
            () =>
            {
                instance.Plan = plan.Id;
                instance.DiskMegabytes = Math.Max(instance.DiskMegabytes, plan.DiskMegabytes);
                instance.Status = wasRunning && ResizeBoots ? "running" : instance.Status;
            });
        if (wasRunning && !ResizeBoots)
        {
            instance.Status = "offline";
        }

        if (ResizeLeadReads > 0)
        {
            instance.Before = before with { Plan = plan.Id };
            instance.StaleReads = ResizeLeadReads;
            instance.Shown = new FakeState("migrating", plan.Id);
        }

        return empty;
    }

    /// <summary>
    /// Rebuilds an instance from an image; it is shown as it was before the call for the first stale reads.
    /// </summary>
    /// <param name="instance">The instance.</param>
    /// <param name="request">The request.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage Rebuild(FakeInstance instance, RecordedRequest request)
    {
        using var body = JsonDocument.Parse(request.Body);
        var before = instance.Snapshot();
        instance.Change(
            ActionPolls,
            "rebuilding",
            () =>
            {
                instance.Image = body.RootElement.GetProperty("image").GetString() ?? string.Empty;
                instance.RootPassword = body.RootElement.GetProperty("root_pass").GetString();
                instance.AuthorizedKeys = body.RootElement.TryGetProperty("authorized_keys", out var keys)
                    ? keys.EnumerateArray().Select(key => key.GetString() ?? string.Empty).ToList()
                    : null;
                instance.Status = "running";
            });
        instance.Before = before;
        instance.StaleReads = StaleReads;
        return Json(HttpStatusCode.OK, InstanceJson(instance, instance.Peek()));
    }
}
