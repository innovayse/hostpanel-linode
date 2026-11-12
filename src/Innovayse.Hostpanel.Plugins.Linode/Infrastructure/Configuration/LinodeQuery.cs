namespace Innovayse.Hostpanel.Plugins.Linode.Infrastructure.Configuration;

/// <summary>
/// The names of the query arguments the plugin sends and of the header that filters a list.
/// </summary>
public static class LinodeQuery
{
    /// <summary>
    /// The number of the page wanted.
    /// </summary>
    public const string Page = "page";

    /// <summary>
    /// The number of items on a page.
    /// </summary>
    public const string PageSize = "page_size";

    /// <summary>
    /// The header that carries the JSON filter of a list.
    /// </summary>
    public const string FilterHeader = "X-Filter";
}
