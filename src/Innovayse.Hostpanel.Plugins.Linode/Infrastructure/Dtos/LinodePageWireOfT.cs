using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Linode.Infrastructure.Dtos;

/// <summary>
/// One page of a list: the items and where the page stands in the list.
/// </summary>
/// <typeparam name="TItem">The shape of one item.</typeparam>
/// <param name="Data">The items on the page, or <see langword="null"/> when the answer has none.</param>
/// <param name="Page">The number of this page, starting at 1.</param>
/// <param name="Pages">How many pages the whole list has.</param>
/// <param name="Results">How many items the whole list holds.</param>
internal sealed record LinodePageWire<TItem>(
    [property: JsonPropertyName("data")] List<TItem>? Data,
    [property: JsonPropertyName("page")] int? Page,
    [property: JsonPropertyName("pages")] int? Pages,
    [property: JsonPropertyName("results")] int? Results);
