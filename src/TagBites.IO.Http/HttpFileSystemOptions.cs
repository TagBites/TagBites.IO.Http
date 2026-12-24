using System.Net;
using System.Text;

namespace TagBites.IO.Http;

/// <summary>
/// Provides a set of options for the http file system.
/// </summary>
public class HttpFileSystemOptions
{
    /// <summary>
    /// The name of the file containing directory names.
    /// </summary>
    public string? DirectoryInfoFileName { get; set; }

    /// <summary>
    /// The encoding applied to the contents of files.
    /// </summary>
    public Encoding? Encoding { get; set; }

    /// <summary>
    /// The length of time, in milliseconds, before the request times out.
    /// </summary>
    public int? Timeout { get; set; }

    /// <summary>
    /// Determines whether the http file system prevents caching of requests by appending
    /// a cache-busting query string to each request. <see langword="true" /> to prevent
    /// caching; otherwise, <see langword="false" />.
    /// </summary>
    public bool PreventCache { get; set; } = false;

    /// <summary>
    /// The headers sent with each request, e.g. <c>Authorization</c> with a bearer token. The names are case-insensitive.
    /// </summary>
    /// <remarks>
    /// After a redirect, also to another host, the new address receives the same headers except for <c>Authorization</c>,
    /// and on .NET Framework also without <c>Referer</c> when the first address uses https.
    /// The creation of a file system throws <see cref="ArgumentException"/> for an invalid name or value,
    /// for a content header, e.g. <c>Content-Type</c>,
    /// and for a header that the client controls, e.g. <c>Accept-Encoding</c>, <c>Connection</c>, <c>Host</c> or <c>Range</c>.
    /// </remarks>
    public IDictionary<string, string> Headers { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The credentials for Basic, Digest, NTLM or Negotiate authentication, sent when the server asks for them.
    /// </summary>
    /// <remarks>
    /// An <c>Authorization</c> header from <see cref="Headers"/> is sent first,
    /// and the credentials answer a response with status 401.
    /// After a redirect only a <see cref="CredentialCache"/> is used, when it has an entry for the new address,
    /// and on .NET Framework also the default credentials of the current user, when this property holds them.
    /// </remarks>
    public ICredentials? Credentials { get; set; }
}
