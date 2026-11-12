using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.Linode.Domain;

/// <summary>
/// The tags the plugin keeps on a Linode instance. The first records which Hostpanel service created the instance,
/// which is how a retried create tells its own earlier attempt from an instance a stranger gave the same label. The
/// second records that the host suspended the instance, because Linode has no suspension the host can set. The third
/// marks an instance that was running when an operation powered it off, so a retry that finds it off can start it
/// again. Each tag is 3 to 50 characters of lower case letters, digits and hyphens, which Linode accepts as they are.
/// </summary>
public static class LinodeTags
{
    /// <summary>
    /// The start of the tag that holds the id of the service the instance was created for.
    /// </summary>
    public const string ServicePrefix = "hostpanel-service-";

    /// <summary>
    /// The tag that marks a suspended instance.
    /// </summary>
    public const string Suspended = "hostpanel-suspended";

    /// <summary>
    /// The tag that marks an instance a plan change or a password reset powers off and has yet to power on again.
    /// </summary>
    public const string WasRunning = "hostpanel-was-running";

    /// <summary>
    /// Builds the tag that records the service an instance belongs to.
    /// </summary>
    /// <param name="serviceId">The host's id of the service.</param>
    /// <returns>The tag.</returns>
    public static string ForService(int serviceId)
    {
        return ServicePrefix + serviceId.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Tells whether the tags mark the instance as suspended.
    /// </summary>
    /// <param name="tags">The tags of an instance.</param>
    /// <returns><see langword="true"/> when the instance is suspended.</returns>
    public static bool IsSuspended(IReadOnlyList<string> tags)
    {
        return tags.Contains(Suspended, StringComparer.Ordinal);
    }

    /// <summary>
    /// Tells whether the tags mark the instance as one that was running before an operation powered it off.
    /// </summary>
    /// <param name="tags">The tags of an instance.</param>
    /// <returns><see langword="true"/> when the instance is to be powered on again.</returns>
    public static bool WasRunningBeforeChange(IReadOnlyList<string> tags)
    {
        return tags.Contains(WasRunning, StringComparer.Ordinal);
    }

    /// <summary>
    /// Tells whether the tags record the service as the one the instance was created for.
    /// </summary>
    /// <param name="tags">The tags of an instance.</param>
    /// <param name="serviceId">The host's id of the service.</param>
    /// <returns><see langword="true"/> when the instance belongs to the service.</returns>
    public static bool IsOwnedBy(IReadOnlyList<string> tags, int serviceId)
    {
        return tags.Contains(ForService(serviceId), StringComparer.Ordinal);
    }

    /// <summary>
    /// Builds the full tag set after a tag is added or removed. Linode replaces all tags of an instance at once, so
    /// every other tag the instance carries is kept.
    /// </summary>
    /// <param name="tags">The tags the instance carries now.</param>
    /// <param name="tag">The tag to add or remove.</param>
    /// <param name="present">
    /// <see langword="true"/> to make sure the tag is on the instance, <see langword="false"/> to take it off.
    /// </param>
    /// <returns>The tags to write.</returns>
    public static IReadOnlyList<string> With(IReadOnlyList<string> tags, string tag, bool present)
    {
        var next = tags.Where(existing => existing != tag).ToList();
        if (present)
        {
            next.Add(tag);
        }

        return next;
    }
}
