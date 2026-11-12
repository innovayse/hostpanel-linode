namespace Innovayse.Hostpanel.Plugins.Linode.Tests.Support;

/// <summary>
/// The members of an instance that change while the platform works on it, as the fake shows them.
/// </summary>
/// <param name="Status">The <c>status</c> word.</param>
/// <param name="Plan">The id of the plan.</param>
internal sealed record FakeState(string Status, string Plan);
