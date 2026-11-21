namespace Innovayse.Hostpanel.Plugins.Linode.Tests.Support;

/// <summary>
/// One instance the fake Linode holds. A change shows its end state at once in the members of this class, and shows the
/// state before it for as many reads as the fake is told, which is how a test makes the plugin wait.
/// </summary>
internal sealed class FakeInstance
{
    /// <summary>
    /// Gets or sets the id.
    /// </summary>
    public long Id { get; set; }

    /// <summary>
    /// Gets or sets the label.
    /// </summary>
    public string Label { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the <c>status</c> word.
    /// </summary>
    public string Status { get; set; } = "running";

    /// <summary>
    /// Gets or sets the id of the plan.
    /// </summary>
    public string Plan { get; set; } = "g6-nanode-1";

    /// <summary>
    /// Gets or sets the id of the region.
    /// </summary>
    public string Region { get; set; } = "us-east";

    /// <summary>
    /// Gets or sets the tags.
    /// </summary>
    public List<string> Tags { get; set; } = [];

    /// <summary>
    /// Gets or sets the public IPv4 address.
    /// </summary>
    public string PublicIp { get; set; } = "192.0.2.10";

    /// <summary>
    /// Gets or sets the private IPv4 address that is listed before the public one, or <see langword="null"/> for none.
    /// </summary>
    public string? PrivateIp { get; set; }

    /// <summary>
    /// Gets or sets the IPv6 address with its prefix length.
    /// </summary>
    public string Ipv6 { get; set; } = "2001:db8::10/128";

    /// <summary>
    /// Gets or sets the disk of the plan in megabytes.
    /// </summary>
    public int DiskMegabytes { get; set; } = 25600;

    /// <summary>
    /// Gets or sets the image the instance was created or rebuilt from.
    /// </summary>
    public string Image { get; set; } = "linode/ubuntu24.04";

    /// <summary>
    /// Gets or sets the root password the instance was created, rebuilt or reset with, or <see langword="null"/>.
    /// </summary>
    public string? RootPassword { get; set; }

    /// <summary>
    /// Gets or sets the public keys the instance was created or rebuilt with, or <see langword="null"/>.
    /// </summary>
    public List<string>? AuthorizedKeys { get; set; }

    /// <summary>
    /// Gets or sets whether the instance was created with the paid backups on.
    /// </summary>
    public bool? BackupsEnabled { get; set; }

    /// <summary>
    /// Gets or sets the processor samples the statistics call answers, in percent of one virtual processor, oldest
    /// first.
    /// </summary>
    public List<double> CpuSamples { get; set; } = [];

    /// <summary>
    /// Gets or sets the traffic the traffic call reports as used this month, in bytes.
    /// </summary>
    public long TransferUsedBytes { get; set; }

    /// <summary>
    /// Gets or sets how many reads still show <see cref="Shown"/> instead of the end state.
    /// </summary>
    public int Pending { get; set; }

    /// <summary>
    /// Gets or sets the state reads show while <see cref="Pending"/> is above zero.
    /// </summary>
    public FakeState? Shown { get; set; }

    /// <summary>
    /// Gets or sets how many reads still show <see cref="Before"/>, ahead of <see cref="Shown"/>.
    /// </summary>
    public int StaleReads { get; set; }

    /// <summary>
    /// Gets or sets the state that reads show ahead of the change under way while <see cref="StaleReads"/> is above
    /// zero: the state from before the call, or the state a platform shows when it updates one member before the status
    /// moves.
    /// </summary>
    public FakeState? Before { get; set; }

    /// <summary>
    /// Gets or sets how many reads still find the instance after it was deleted, or <see langword="null"/> when it was
    /// not.
    /// </summary>
    public int? DeleteReads { get; set; }

    /// <summary>
    /// Captures the end state.
    /// </summary>
    /// <returns>The state.</returns>
    public FakeState Snapshot()
    {
        return new FakeState(Status, Plan);
    }

    /// <summary>
    /// Applies a change and makes the next reads show a state in between.
    /// </summary>
    /// <param name="polls">How many reads show the state in between.</param>
    /// <param name="during">The status word shown while the change is under way.</param>
    /// <param name="apply">The change.</param>
    public void Change(int polls, string during, Action apply)
    {
        var before = Snapshot();
        apply();
        Shown = before with { Status = during };
        Pending = polls;
    }

    /// <summary>
    /// Gets the state a read would show, without consuming the read.
    /// </summary>
    /// <returns>The state.</returns>
    public FakeState Peek()
    {
        if (StaleReads > 0 && Before is { } before)
        {
            return before;
        }

        return Pending > 0 && Shown is { } shown ? shown : Snapshot();
    }

    /// <summary>
    /// Consumes one read: the stale reads go first, then the reads that show the change under way.
    /// </summary>
    public void Consume()
    {
        if (StaleReads > 0)
        {
            StaleReads--;
        }
        else
        {
            Pending = Math.Max(0, Pending - 1);
        }
    }
}
