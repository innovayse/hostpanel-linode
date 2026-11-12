namespace Innovayse.Hostpanel.Plugins.Linode.Tests.Support;

/// <summary>
/// One image the fake Linode lists.
/// </summary>
/// <param name="Id">The id of the image.</param>
/// <param name="Label">The display name.</param>
/// <param name="IsPublic">Whether the image is offered to every account.</param>
/// <param name="Deprecated">Whether the image is no longer recommended.</param>
/// <param name="Status">The status word.</param>
internal sealed record FakeImage(string Id, string Label, bool IsPublic, bool Deprecated, string Status);
