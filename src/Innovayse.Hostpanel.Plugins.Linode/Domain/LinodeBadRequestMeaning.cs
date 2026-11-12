using Innovayse.Hostpanel.Plugins.Linode.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Linode.Domain;

/// <summary>
/// What an HTTP 400 answer to a call means: the failure, and the request field that the answer has to name for the
/// failure to apply. A 400 covers any invalid data, so one that names another field, or none, does not carry this
/// meaning.
/// </summary>
/// <param name="Failure">The failure the 400 stands for.</param>
/// <param name="Field">The request field an error of the answer has to name.</param>
public sealed record LinodeBadRequestMeaning(LinodeFailure Failure, string Field);
