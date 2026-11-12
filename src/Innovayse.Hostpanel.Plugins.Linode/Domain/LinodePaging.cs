using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.Linode.Domain;

/// <summary>
/// The limits of the paged lists of Linode, which are walked by page number. The cursor the plugin hands the host is
/// the number of the next page as text.
/// </summary>
public static class LinodePaging
{
    /// <summary>
    /// The items asked for on one page; Linode allows 25 to 500.
    /// </summary>
    public const int PageSize = 100;

    /// <summary>
    /// The number of the first page.
    /// </summary>
    public const int FirstPage = 1;

    /// <summary>
    /// The most pages a list is followed for; a list that goes on longer is not trusted and is thrown.
    /// </summary>
    public const int MaxPages = 200;

    /// <summary>
    /// Tells whether a text can be a cursor this plugin handed out: the canonical text of a page number.
    /// </summary>
    /// <param name="cursor">The cursor the host sent.</param>
    /// <returns>
    /// <see langword="true"/> when the text is a page number from the first to the last page the plugin follows.
    /// </returns>
    public static bool IsValidCursor(string? cursor)
    {
        return cursor is not null && TryReadPage(cursor, out _);
    }

    /// <summary>
    /// Reads the page a cursor names.
    /// </summary>
    /// <param name="cursor">The cursor, or <see langword="null"/> for the first page.</param>
    /// <param name="page">The page number when the cursor is valid.</param>
    /// <returns><see langword="true"/> when the cursor is <see langword="null"/> or a valid page number.</returns>
    public static bool TryReadPage(string? cursor, out int page)
    {
        page = FirstPage;
        if (cursor is null)
        {
            return true;
        }

        return int.TryParse(cursor, NumberStyles.None, CultureInfo.InvariantCulture, out page)
            && page is >= FirstPage and <= MaxPages
            && string.Equals(cursor, Format(page), StringComparison.Ordinal);
    }

    /// <summary>
    /// Builds the cursor of the page after the one just read.
    /// </summary>
    /// <param name="page">The number of the page just read.</param>
    /// <param name="pages">How many pages the list has.</param>
    /// <returns>The cursor of the next page, or <see langword="null"/> when the page was the last.</returns>
    public static string? NextCursor(int page, int pages)
    {
        return page >= pages ? null : Format(page + 1);
    }

    /// <summary>
    /// Writes a page number as the text of a cursor.
    /// </summary>
    /// <param name="page">The page number.</param>
    /// <returns>The cursor.</returns>
    private static string Format(int page)
    {
        return page.ToString(CultureInfo.InvariantCulture);
    }
}
