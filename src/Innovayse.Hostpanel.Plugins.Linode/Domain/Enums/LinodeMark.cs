namespace Innovayse.Hostpanel.Plugins.Linode.Domain.Enums;

/// <summary>
/// The facts the plugin keeps about an instance in the host's plugin store, because Linode has no field for them and
/// an instance tag is replaced as a whole, so one written by someone else can be lost. The values are fixed.
/// </summary>
public enum LinodeMark
{
    /// <summary>
    /// The host suspended the instance: it is shut down and a client may neither start nor change it.
    /// </summary>
    Suspended = 1,

    /// <summary>
    /// The instance was running when an operation powered it off, and has yet to be powered on again.
    /// </summary>
    WasRunning = 2,
}
