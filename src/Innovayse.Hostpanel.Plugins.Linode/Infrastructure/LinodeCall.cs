using System.Text.Json;
using Innovayse.Hostpanel.Plugins.Linode.Domain;

namespace Innovayse.Hostpanel.Plugins.Linode.Infrastructure;

/// <summary>
/// One call to the API, described before it is sent.
/// </summary>
/// <param name="Method">The HTTP method.</param>
/// <param name="Operation">
/// The label of the call, one of <c>LinodeOperations</c>, used in log lines and exception messages.
/// </param>
/// <param name="Path">The path below the version segment.</param>
/// <param name="Query">The query arguments in clear text.</param>
/// <param name="Body">The JSON text sent as the body, or <see langword="null"/> for none.</param>
/// <param name="Filter">The JSON text sent in the filter header, or <see langword="null"/> for none.</param>
/// <param name="BadRequest">
/// What an HTTP 400 answer to this call means, or <see langword="null"/> when a 400 leaves the outcome unknown. It is
/// set only for a call whose body is the only data the platform could find invalid, and applies only when an error of
/// the answer names the field of the meaning.
/// </param>
internal sealed record LinodeCall(
    HttpMethod Method,
    string Operation,
    string Path,
    IReadOnlyList<KeyValuePair<string, string>> Query,
    string? Body,
    string? Filter,
    LinodeBadRequestMeaning? BadRequest = null)
{
    /// <summary>
    /// Describes a read.
    /// </summary>
    /// <param name="operation">The label of the call.</param>
    /// <param name="path">The path below the version segment.</param>
    /// <param name="query">The query arguments.</param>
    /// <returns>The call.</returns>
    public static LinodeCall Get(string operation, string path, IReadOnlyList<KeyValuePair<string, string>> query)
    {
        return new LinodeCall(HttpMethod.Get, operation, path, query, null, null);
    }

    /// <summary>
    /// Describes a read of a list that the platform narrows with a filter.
    /// </summary>
    /// <typeparam name="TFilter">The Wire record that describes the filter.</typeparam>
    /// <param name="operation">The label of the call.</param>
    /// <param name="path">The path below the version segment.</param>
    /// <param name="query">The query arguments.</param>
    /// <param name="filter">The filter.</param>
    /// <returns>The call.</returns>
    public static LinodeCall Get<TFilter>(
        string operation,
        string path,
        IReadOnlyList<KeyValuePair<string, string>> query,
        TFilter filter)
        where TFilter : class
    {
        return new LinodeCall(HttpMethod.Get, operation, path, query, null, Serialize(filter));
    }

    /// <summary>
    /// Describes a call that starts something and sends no body.
    /// </summary>
    /// <param name="operation">The label of the call.</param>
    /// <param name="path">The path below the version segment.</param>
    /// <returns>The call.</returns>
    public static LinodeCall Post(string operation, string path)
    {
        return new LinodeCall(HttpMethod.Post, operation, path, [], null, null);
    }

    /// <summary>
    /// Describes a call that starts something and sends a body.
    /// </summary>
    /// <typeparam name="TBody">The Wire record that describes the body.</typeparam>
    /// <param name="operation">The label of the call.</param>
    /// <param name="path">The path below the version segment.</param>
    /// <param name="body">The body.</param>
    /// <returns>The call.</returns>
    public static LinodeCall Post<TBody>(string operation, string path, TBody body)
        where TBody : class
    {
        return new LinodeCall(HttpMethod.Post, operation, path, [], Serialize(body), null);
    }

    /// <summary>
    /// Describes a call that starts something and sends a body that is the only data the platform could find invalid,
    /// so an HTTP 400 answer that names the field of the meaning has a meaning of its own.
    /// </summary>
    /// <typeparam name="TBody">The Wire record that describes the body.</typeparam>
    /// <param name="operation">The label of the call.</param>
    /// <param name="path">The path below the version segment.</param>
    /// <param name="body">The body.</param>
    /// <param name="badRequest">What an HTTP 400 answer to the call means.</param>
    /// <returns>The call.</returns>
    public static LinodeCall Post<TBody>(string operation, string path, TBody body, LinodeBadRequestMeaning badRequest)
        where TBody : class
    {
        return new LinodeCall(HttpMethod.Post, operation, path, [], Serialize(body), null, badRequest);
    }

    /// <summary>
    /// Describes a call that changes members of something.
    /// </summary>
    /// <typeparam name="TBody">The Wire record that describes the body.</typeparam>
    /// <param name="operation">The label of the call.</param>
    /// <param name="path">The path below the version segment.</param>
    /// <param name="body">The body.</param>
    /// <returns>The call.</returns>
    public static LinodeCall Put<TBody>(string operation, string path, TBody body)
        where TBody : class
    {
        return new LinodeCall(HttpMethod.Put, operation, path, [], Serialize(body), null);
    }

    /// <summary>
    /// Describes a call that deletes something.
    /// </summary>
    /// <param name="operation">The label of the call.</param>
    /// <param name="path">The path below the version segment.</param>
    /// <returns>The call.</returns>
    public static LinodeCall Delete(string operation, string path)
    {
        return new LinodeCall(HttpMethod.Delete, operation, path, [], null, null);
    }

    /// <summary>
    /// Writes a body or a filter as the JSON text the platform reads, by the type the caller names.
    /// </summary>
    /// <typeparam name="TWire">The Wire record that describes the text.</typeparam>
    /// <param name="wire">The record.</param>
    /// <returns>The JSON text.</returns>
    private static string Serialize<TWire>(TWire wire)
        where TWire : class
    {
        return JsonSerializer.Serialize(wire, LinodeJson.Options);
    }
}
