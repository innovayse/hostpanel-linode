using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.Linode.Domain;

namespace Innovayse.Hostpanel.Plugins.Linode.Application.Interfaces;

/// <summary>
/// The calls the plugin makes to one Linode account. Every method returns the value, or a clear, final refusal as a
/// <see cref="LinodeResult"/>; an answer that leaves the outcome unknown (a rate limit, a server error, any other
/// client error, an answer that is too large or too slow, a state change that does not happen in time) is thrown as a
/// <see cref="Domain.Exceptions.LinodeApiException"/>, as is an unreachable platform. A method that starts a change
/// returns only after the change has happened.
/// </summary>
public interface ILinodeApi
{
    /// <summary>
    /// Reads an instance.
    /// </summary>
    /// <param name="id">The platform's id of the instance.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The instance, or <c>NotFound</c> when the account holds none under the id.</returns>
    Task<LinodeResult<LinodeInstance>> GetInstanceAsync(long id, CancellationToken ct);

    /// <summary>
    /// Reads the live figures of an instance: the latest processor sample and the traffic used this month.
    /// </summary>
    /// <param name="id">The platform's id of the instance.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The figures, or <c>NotFound</c> when the account holds no instance under the id.</returns>
    Task<LinodeResult<LinodeMetrics>> GetMetricsAsync(long id, CancellationToken ct);

    /// <summary>
    /// Finds the instances that carry a label. The plugin does not rely on the platform keeping labels unique, so there
    /// can be several.
    /// </summary>
    /// <param name="label">The label.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Every instance whose label equals the text exactly; empty when there is none.</returns>
    Task<LinodeResult<IReadOnlyList<LinodeInstance>>> FindInstancesByLabelAsync(string label, CancellationToken ct);

    /// <summary>
    /// Reads one page of the instances of the account.
    /// </summary>
    /// <param name="cursor">The cursor of the page, or <see langword="null"/> for the first page.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The page.</returns>
    Task<LinodeResult<LinodePage<LinodeInstance>>> ListInstancesAsync(string? cursor, CancellationToken ct);

    /// <summary>
    /// Lists the plans a region has in stock, every plan once.
    /// </summary>
    /// <param name="region">The id of the region, which passed <see cref="LinodeRegions.IsValid"/>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The plans; empty when the region offers none or is unknown.</returns>
    Task<LinodeResult<IReadOnlyList<VirtualServerPlan>>> ListPlansAsync(string region, CancellationToken ct);

    /// <summary>
    /// Lists the regions instances can be created in now, every region once, each with the plans it has in stock.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The locations; the id of a location is the region id, and its plans are the ones <see cref="ListPlansAsync"/>
    /// lists for that region.
    /// </returns>
    Task<LinodeResult<IReadOnlyList<VirtualServerLocation>>> ListLocationsAsync(CancellationToken ct);

    /// <summary>
    /// Finds a plan by its id.
    /// </summary>
    /// <param name="region">The id of the region the plan must be in stock in.</param>
    /// <param name="planId">The id of the plan.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The plan, or <c>NotFound</c> when there is no such plan to order in the region.</returns>
    Task<LinodeResult<VirtualServerPlan>> FindPlanAsync(string region, string planId, CancellationToken ct);

    /// <summary>
    /// Lists the images an instance can be created or rebuilt from, every image once.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The images; the id of an image is the one Linode gives it, such as <c>linode/ubuntu24.04</c>.</returns>
    Task<LinodeResult<IReadOnlyList<VirtualServerImage>>> ListImagesAsync(CancellationToken ct);

    /// <summary>
    /// Finds an image by its id.
    /// </summary>
    /// <param name="imageId">The id Linode gives the image.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The image, or <c>NotFound</c> when there is no such image to install.</returns>
    Task<LinodeResult<VirtualServerImage>> FindImageAsync(string imageId, CancellationToken ct);

    /// <summary>
    /// Creates an instance and waits until it is powered on.
    /// </summary>
    /// <param name="instance">What to create.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The instance as it was when it came up, or the refusal.</returns>
    Task<LinodeResult<LinodeInstance>> CreateInstanceAsync(LinodeNewInstance instance, CancellationToken ct);

    /// <summary>
    /// Powers an instance on and waits for it.
    /// </summary>
    /// <param name="id">The platform's id of the instance.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or the refusal.</returns>
    Task<LinodeResult> BootAsync(long id, CancellationToken ct);

    /// <summary>
    /// Powers an instance off and waits for it.
    /// </summary>
    /// <param name="id">The platform's id of the instance.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or the refusal.</returns>
    Task<LinodeResult> ShutdownAsync(long id, CancellationToken ct);

    /// <summary>
    /// Restarts an instance. The platform reports no state that is certain to be seen, so there is nothing to wait for.
    /// </summary>
    /// <param name="id">The platform's id of the instance.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or the refusal.</returns>
    Task<LinodeResult> RebootAsync(long id, CancellationToken ct);

    /// <summary>
    /// Deletes an instance and waits until the platform no longer holds it. Linode bills an instance until this
    /// succeeds.
    /// </summary>
    /// <param name="id">The platform's id of the instance.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or the refusal; <c>NotFound</c> when the account holds no such instance.</returns>
    Task<LinodeResult> DeleteInstanceAsync(long id, CancellationToken ct);

    /// <summary>
    /// Moves an instance to another plan and waits until it has settled on it. The platform powers an instance that
    /// ran before back on once it is moved, and the wait takes that as part of the move: an instance that ran before is
    /// not settled until it runs. The platform can show the new plan while the instance still runs, so the move counts
    /// as over only after the instance has been seen in a state in between.
    /// </summary>
    /// <param name="id">The platform's id of the instance.</param>
    /// <param name="planId">The id of the plan.</param>
    /// <param name="ranBefore">Whether the instance ran before the move, so it has to run again to count as settled.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The instance as it was when it settled on the plan, or the refusal.</returns>
    Task<LinodeResult<LinodeInstance>> ResizeAsync(long id, string planId, bool ranBefore, CancellationToken ct);

    /// <summary>
    /// Rebuilds an instance from an image, erasing its disks, and waits until it is up.
    /// </summary>
    /// <param name="id">The platform's id of the instance.</param>
    /// <param name="imageId">The id Linode gives the image.</param>
    /// <param name="password">The root password the platform sets.</param>
    /// <param name="sshPublicKey">An SSH public key to authorize for root, or <see langword="null"/> for none.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The instance as it was when it came up, or the refusal.</returns>
    Task<LinodeResult<LinodeInstance>> RebuildAsync(
        long id,
        string imageId,
        LinodeRootPassword password,
        string? sshPublicKey,
        CancellationToken ct);

    /// <summary>
    /// Sets the root password of an instance. The platform wants the instance powered off.
    /// </summary>
    /// <param name="id">The platform's id of the instance.</param>
    /// <param name="password">The password to set.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Success, or the refusal; <c>PasswordRejected</c> when the platform answers HTTP 400 about the password field.
    /// A 400 that names no field, or another one, such as a busy instance, is thrown.
    /// </returns>
    Task<LinodeResult> ResetRootPasswordAsync(long id, LinodeRootPassword password, CancellationToken ct);
}
