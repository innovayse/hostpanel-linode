namespace Innovayse.Hostpanel.Plugins.Linode.Domain;

/// <summary>
/// What the operator chose for a new instance through the product options, read and checked by
/// <see cref="LinodeProductOptions"/>.
/// </summary>
/// <param name="BackupsEnabled">Whether the paid automatic backups of the new instance are switched on.</param>
/// <param name="Booted">Whether the instance is booted once it is created.</param>
public sealed record LinodeInstanceOptions(bool BackupsEnabled, bool Booted)
{
    /// <summary>
    /// Gets the choice when the product sets no option: no paid backups, and the instance is booted.
    /// </summary>
    public static LinodeInstanceOptions Default { get; } = new(false, true);
}
