namespace Innovayse.Hostpanel.Plugins.Linode.Domain;

/// <summary>
/// What the plugin asks Linode to create. The root password is a secret, held in a type that prints it masked.
/// </summary>
/// <param name="Label">The instance name the host chose; sent as the label.</param>
/// <param name="Region">The id of the region to create the instance in.</param>
/// <param name="PlanId">The id of the plan (the Linode type) to size the instance by.</param>
/// <param name="ImageId">The id of the image to install, for example <c>linode/ubuntu24.04</c>.</param>
/// <param name="ServiceId">
/// The host's id of the service, recorded in a tag so a retry can recognise the instance.
/// </param>
/// <param name="SshPublicKey">
/// An OpenSSH public key to authorize for the root user, or <see langword="null"/> for none.
/// </param>
/// <param name="RootPassword">The root password the platform sets.</param>
/// <param name="Options">What the operator chose through the product options.</param>
public sealed record LinodeNewInstance(
    string Label,
    string Region,
    string PlanId,
    string ImageId,
    int ServiceId,
    string? SshPublicKey,
    LinodeRootPassword RootPassword,
    LinodeInstanceOptions Options);
