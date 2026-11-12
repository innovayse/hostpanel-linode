using Innovayse.Hostpanel.Plugins.Linode.Domain;

namespace Innovayse.Hostpanel.Plugins.Linode.Tests.Domain;

/// <summary>
/// The page numbers that serve as cursors.
/// </summary>
public sealed class LinodePagingTests
{
    /// <summary>
    /// Canonical page numbers up to the most pages are cursors.
    /// </summary>
    [Fact]
    public void IsValidCursor_PageNumber_IsTrue()
    {
        Assert.True(LinodePaging.IsValidCursor("2"));
        Assert.True(LinodePaging.IsValidCursor("200"));
        Assert.Equal(200, LinodePaging.MaxPages);
    }

    /// <summary>
    /// Anything else is not a cursor this plugin handed out.
    /// </summary>
    /// <param name="cursor">The text.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("02")]
    [InlineData("-1")]
    [InlineData("201")]
    [InlineData("2&page_size=500")]
    [InlineData("../x")]
    public void IsValidCursor_NotAPageNumber_IsFalse(string? cursor)
    {
        Assert.False(LinodePaging.IsValidCursor(cursor));
    }

    /// <summary>
    /// No cursor means the first page.
    /// </summary>
    [Fact]
    public void TryReadPage_NoCursor_IsTheFirstPage()
    {
        Assert.True(LinodePaging.TryReadPage(null, out var page));
        Assert.Equal(LinodePaging.FirstPage, page);
    }

    /// <summary>
    /// The next cursor is the next page number, and the last page has none.
    /// </summary>
    [Fact]
    public void NextCursor_PageBeforeTheLast_IsTheNextPageAndTheLastHasNone()
    {
        Assert.Equal("3", LinodePaging.NextCursor(2, 5));
        Assert.Null(LinodePaging.NextCursor(5, 5));
        Assert.Null(LinodePaging.NextCursor(1, 1));
    }
}
