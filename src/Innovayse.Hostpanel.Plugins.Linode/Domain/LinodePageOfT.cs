namespace Innovayse.Hostpanel.Plugins.Linode.Domain;

/// <summary>
/// One page of a Linode list.
/// </summary>
/// <typeparam name="T">The kind of item on the page.</typeparam>
/// <param name="Items">The items on this page; empty for an empty list.</param>
/// <param name="NextCursor">
/// The cursor of the next page, which is the number of that page as text, or <see langword="null"/> on the last page.
/// </param>
/// <param name="Total">
/// How many items the whole list holds when the platform says, otherwise <see langword="null"/>.
/// </param>
public sealed record LinodePage<T>(IReadOnlyList<T> Items, string? NextCursor, int? Total);
