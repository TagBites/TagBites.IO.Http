using System.Net;
using System.Net.Http;
using System.Text;
using TagBites.IO.Operations;
using TagBites.IO.Streams;
using TagBites.Utils;

namespace TagBites.IO.Http;

internal class HttpFileSystemOperations :
    IFileSystemReadOperations,
    IFileSystemAsyncReadOperations,
    IFileSystemDirectReadWriteOperations,
    IFileSystemAsyncDirectReadWriteOperations,
    IFileSystemFeatureSupport
{
    internal const string DefaultDirectoryInfoFileName = ".dirls";
    internal const string DefaultRecursiveDirectoryInfoFileName = ".dirrls";
    internal const string DirectoryType = "D";
    internal const string FileType = "F";
    internal const string EmptyValue = "-";
    private const string AcceptEncodingHeader = "Accept-Encoding";
    private const string CookieHeader = "Cookie";

    private static readonly string[] s_allowedRestrictedHeaders = ["Accept", "Referer", "User-Agent"];

    private readonly string _address;
    private readonly string _directoryInfoFileName;
    private readonly bool _preventCache;
    private readonly int _timeout;
    private readonly Encoding _encoding;
    private readonly IDictionary<string, string> _headers;
    private readonly ICredentials? _credentials;
    private readonly AsyncLock _locker = new();
    // An open stream keeps _locker until it is closed, and a lookup must not wait for it.
    private readonly AsyncLock _lookupLocker = new();

    public string Kind => KnowFileSystemKind.Http;
    public string Name => _address;

    public FileSystemOperationsFeatures Features => FileSystemOperationsFeatures.HierarchicalDirectories | FileSystemOperationsFeatures.RootedPaths;

    public HttpFileSystemOperations(string address, HttpFileSystemOptions options)
    {
        if (string.IsNullOrEmpty(address))
            throw new ArgumentException("Value cannot be null or empty.", nameof(address));

        _address = address;
        _directoryInfoFileName = options.DirectoryInfoFileName ?? DefaultDirectoryInfoFileName;
        _preventCache = options.PreventCache;
        _timeout = options.Timeout ?? 5000;
        _encoding = options.Encoding ?? Encoding.UTF8;
        _headers = CopyHeaders(options.Headers);
        _credentials = options.Credentials;
    }


    public IFileSystemStructureLinkInfo? GetLinkInfo(string fullName)
    {
        if (fullName == PathHelper.RootDirectory)
            return new LinkInfo(fullName, true);

        DemandInnerAddress(fullName);
        var parent = PathHelper.GetDirectoryName(fullName)!;
        var isTopLevel = parent == PathHelper.RootDirectory;

        if (DownloadListing(parent, _directoryInfoFileName, isTopLevel) is { } listing)
            return ParseDirectoryInfo(parent, listing).FirstOrDefault(x => x.FullName == fullName);

        return isTopLevel
            ? GetUnlistedLinkInfo(fullName)
            : null;
    }
    public async Task<IFileSystemStructureLinkInfo?> GetLinkInfoAsync(string fullName)
    {
        if (fullName == PathHelper.RootDirectory)
            return new LinkInfo(fullName, true);

        DemandInnerAddress(fullName);
        var parent = PathHelper.GetDirectoryName(fullName)!;
        var isTopLevel = parent == PathHelper.RootDirectory;

        if (await DownloadListingAsync(parent, _directoryInfoFileName, isTopLevel).ConfigureAwait(false) is { } listing)
            return ParseDirectoryInfo(parent, listing).FirstOrDefault(x => x.FullName == fullName);

        return isTopLevel
            ? await GetUnlistedLinkInfoAsync(fullName).ConfigureAwait(false)
            : null;
    }
    // Only the file that GetLinks reads proves a directory.
    // The type stays unknown without it, because the core deletes a destination before it reads a source of a known type.
    private IFileSystemStructureLinkInfo GetUnlistedLinkInfo(string fullName)
    {
        try
        {
            return new LinkInfo(fullName, DownloadListing(fullName, DefaultDirectoryInfoFileName, true) != null ? true : null);
        }
        catch
        {
            return new LinkInfo(fullName, null);
        }
    }
    private async Task<IFileSystemStructureLinkInfo> GetUnlistedLinkInfoAsync(string fullName)
    {
        try
        {
            return new LinkInfo(fullName, await DownloadListingAsync(fullName, DefaultDirectoryInfoFileName, true).ConfigureAwait(false) != null ? true : null);
        }
        catch
        {
            return new LinkInfo(fullName, null);
        }
    }
    private string? DownloadListing(string directoryFullName, string fileName, bool allowsForbidden)
    {
        using var locker = _lookupLocker.Lock();

        try
        {
            using var client = CreateWebClient();
            var content = client.DownloadString(GetAddress(directoryFullName, fileName));
            return IsListing(content) ? content : null;
        }
        catch (WebException e) when (e.Response is HttpWebResponse response && IsListingMissing(response.StatusCode, allowsForbidden))
        {
            return null;
        }
    }
    private async Task<string?> DownloadListingAsync(string directoryFullName, string fileName, bool allowsForbidden)
    {
        using var locker = await _lookupLocker.LockAsync().ConfigureAwait(false);

        using var client = CreateHttpClient();
        using var response = await client.GetAsync(GetAddress(directoryFullName, fileName)).ConfigureAwait(false);
        if (IsListingMissing(response.StatusCode, allowsForbidden))
            return null;

        response.EnsureSuccessStatusCode();
        var content = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
        return IsListing(content) ? content : null;
    }
    private static bool IsListingMissing(HttpStatusCode statusCode, bool allowsForbidden) => statusCode == HttpStatusCode.NotFound || statusCode == HttpStatusCode.Forbidden && allowsForbidden;
    private static bool IsListing(string directoryInfoContent) => string.IsNullOrWhiteSpace(directoryInfoContent) || GetRows(directoryInfoContent).Any();

    public void ReadFile(FileLink file, Stream stream)
    {
        using (_locker.Lock())
        {
            using var client = CreateWebClient();
            using var s = client.OpenRead(GetAddress(file.FullName))!;
            s.CopyTo(stream);
        }
    }
    public async Task ReadFileAsync(FileLink file, Stream stream)
    {
        using (await _locker.LockAsync().ConfigureAwait(false))
        {
            using var client = CreateHttpClient();
            using var s = await client.GetStreamAsync(GetAddress(file.FullName))!.ConfigureAwait(false);
            await s.CopyToAsync(stream).ConfigureAwait(false);
        }
    }

    public IList<IFileSystemStructureLinkInfo> GetLinks(DirectoryLink directory, FileSystem.ListingOptions options)
    {
        var address = GetAddress(directory.FullName, DefaultDirectoryInfoFileName);

        using (_locker.Lock())
        {
            using var client = CreateWebClient();

            if (options.Recursive && directory.FullName == PathHelper.RootDirectory)
            {
                try
                {
                    if (ParseRecursiveDirectoryInfo(client.DownloadString(GetAddress(directory.FullName, DefaultRecursiveDirectoryInfoFileName))) is { } links)
                    {
                        options.RecursiveHandled = true;
                        return links;
                    }
                }
                catch (WebException) { /* ignored */ }
            }

            try
            {
                return ParseListing(directory.FullName, client.DownloadString(address));
            }
            catch (WebException e) when ((e.Response as HttpWebResponse)?.StatusCode == HttpStatusCode.NotFound && directory.FullName != PathHelper.RootDirectory)
            {
                return [];
            }
        }
    }
    public async Task<IList<IFileSystemStructureLinkInfo>> GetLinksAsync(DirectoryLink directory, FileSystem.ListingOptions options)
    {
        var address = GetAddress(directory.FullName, DefaultDirectoryInfoFileName);

        using (await _locker.LockAsync().ConfigureAwait(false))
        {
            using var client = CreateHttpClient();

            if (options.Recursive && directory.FullName == PathHelper.RootDirectory)
            {
                try
                {
                    if (ParseRecursiveDirectoryInfo(await client.GetStringAsync(GetAddress(directory.FullName, DefaultRecursiveDirectoryInfoFileName)).ConfigureAwait(false)) is { } links)
                    {
                        options.RecursiveHandled = true;
                        return links;
                    }
                }
                catch (Exception e) when (e is HttpRequestException or OperationCanceledException) { /* ignored */ }
            }

            using var response = await client.GetAsync(address).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.NotFound && directory.FullName != PathHelper.RootDirectory)
                return [];

            response.EnsureSuccessStatusCode();
            return ParseListing(directory.FullName, await response.Content.ReadAsStringAsync().ConfigureAwait(false));
        }
    }

    public FileAccess GetSupportedDirectAccess(FileLink file) => FileAccess.Read;
    public Stream OpenFileStream(FileLink file, FileAccess access, bool overwrite)
    {
        if (access != FileAccess.Read)
            throw new NotSupportedException();

        var locker = _locker.Lock();
        try
        {
            using var client = CreateWebClient();
            var stream = client.OpenRead(GetAddress(file.FullName))!;

            // ReSharper disable once AccessToDisposedClosure
            return new NotifyOnCloseStream(stream, locker.Dispose);
        }
        catch
        {
            locker.Dispose();
            throw;
        }
    }
    public async Task<Stream> OpenFileStreamAsync(FileLink file, FileAccess access, bool overwrite)
    {
        if (access != FileAccess.Read)
            throw new NotSupportedException();

        var locker = await _locker.LockAsync().ConfigureAwait(false);
        HttpClient? client = null;
        try
        {
            client = CreateHttpClient();
            var stream = await client.GetStreamAsync(GetAddress(file.FullName))!.ConfigureAwait(false);
            // Without it a read in the continuation runs inside the request on .NET Framework, so the request timeout aborts it.
            await Task.Yield();

            // ReSharper disable once AccessToDisposedClosure
            return new NotifyOnCloseStream(stream, () =>
            {
                client.Dispose();
                locker.Dispose();
            });
        }
        catch
        {
            client?.Dispose();
            locker.Dispose();
            throw;
        }
    }

    private static IList<IFileSystemStructureLinkInfo> ParseListing(string directoryFullName, string directoryInfoContent)
    {
        if (directoryFullName == PathHelper.RootDirectory && !IsListing(directoryInfoContent))
            throw new IOException($"The content of '{DefaultDirectoryInfoFileName}' in the root directory is not a listing.");

        return ParseDirectoryInfo(directoryFullName, directoryInfoContent).ToList();
    }
    private static IList<IFileSystemStructureLinkInfo>? ParseRecursiveDirectoryInfo(string directoryInfoContent)
    {
        var links = ParseDirectoryInfo(PathHelper.RootDirectory, directoryInfoContent, true).ToList();

        return links.All(x => x.FullName[0] == PathHelper.DirectorySeparator) && (links.Count > 0 || directoryInfoContent.Length == 0)
            ? links
            : null;
    }
    private static IEnumerable<IFileSystemStructureLinkInfo> ParseDirectoryInfo(string directoryFullName, string directoryInfoContent, bool recursive = false)
    {
        foreach (var parts in GetRows(directoryInfoContent))
        {
            var name = parts[6].TrimEnd(PathHelper.DirectorySeparator);

            if (name.TrimStart(PathHelper.DirectorySeparator).Split(PathHelper.DirectorySeparator).Any(x => x.Trim() is "" or PathHelper.CurrentSegment or PathHelper.ParentSegment))
                continue;

            var info = new LinkInfo(
                recursive ? name : PathHelper.Combine(directoryFullName, name),
                string.Equals(parts[0], DirectoryType, StringComparison.OrdinalIgnoreCase));

            if (parts[1] != EmptyValue && DateTime.TryParse(parts[1], out var d1))
                info.CreationTime = d1;
            if (parts[2] != EmptyValue && DateTime.TryParse(parts[2], out var d2))
                info.LastWriteTime = d2;
            if (parts[3] != EmptyValue && long.TryParse(parts[3], out var length))
                info.Length = length;
            if (parts[4] != EmptyValue && Enum.TryParse<FileHashAlgorithm>(parts[4], out var ha) && ha != FileHashAlgorithm.None)
                info.Hash = new FileHash(ha, parts[5]);

            yield return info;
        }
    }
    private static IEnumerable<string[]> GetRows(string directoryInfoContent)
    {
        return directoryInfoContent
            .Split(['\n', '\r'], StringSplitOptions.RemoveEmptyEntries)
            .Select(x => x.Split('\t'))
            .Where(x => x.Length >= 7 && x[0].ToUpperInvariant() is DirectoryType or FileType);
    }

    private string GetAddress(string directoryFullName, string fileName) => GetAddress(PathHelper.Combine(directoryFullName, fileName));
    private string GetAddress(string fullName) => DemandInnerAddress(fullName) + GetRandomSuffix();
    private string DemandInnerAddress(string fullName)
    {
        var baseAddress = _address.TrimEnd(PathHelper.DirectorySeparator, PathHelper.WindowsSeparator) + PathHelper.DirectorySeparator;
        var address = baseAddress + fullName.TrimStart(PathHelper.DirectorySeparator);

        if (Uri.UnescapeDataString(fullName).Split(PathHelper.DirectorySeparator, PathHelper.WindowsSeparator).Any(x => x.Trim() == PathHelper.ParentSegment) || !new Uri(baseAddress).IsBaseOf(new Uri(address)))
            throw new ArgumentException($"The path leads outside the base address: {fullName}", nameof(fullName));

        return address;
    }
    private string? GetRandomSuffix()
    {
        return _preventCache
            ? "?r=" + Guid.NewGuid().ToString("N")
            : null;
    }

    private WebClient CreateWebClient()
    {
        return new TimeoutWebClient(_timeout) { Encoding = _encoding, RequestHeaders = _headers, Credentials = _credentials };
    }
    private HttpClient CreateHttpClient()
    {
        var handler = new HttpClientHandler();
        if (_credentials != null)
            handler.Credentials = _credentials;
        if (_headers.ContainsKey(CookieHeader))
            handler.UseCookies = false;

        var client = new HttpClient(handler) { Timeout = TimeSpan.FromMilliseconds(_timeout) };
        foreach (var header in _headers)
            client.DefaultRequestHeaders.TryAddWithoutValidation(header.Key, header.Value);

        return client;
    }
    private static IDictionary<string, string> CopyHeaders(IDictionary<string, string> headers)
    {
        using var request = new HttpRequestMessage();

        foreach (var header in headers)
        {
            if (!request.Headers.TryAddWithoutValidation(header.Key, header.Value) || IsReservedHeader(header.Key))
                throw new ArgumentException($"The header name is not valid or not supported: {header.Key}", nameof(headers));
            if (!IsValidHeaderValue(header.Value))
                throw new ArgumentException($"The header value contains a line break or another character that is not allowed: {header.Key}", nameof(headers));
        }

        return new Dictionary<string, string>(headers, StringComparer.OrdinalIgnoreCase);
    }
    private static bool IsReservedHeader(string name)
    {
        return string.Equals(name, AcceptEncodingHeader, StringComparison.OrdinalIgnoreCase)
            || WebHeaderCollection.IsRestricted(name) && !s_allowedRestrictedHeaders.Contains(name, StringComparer.OrdinalIgnoreCase);
    }
    private static bool IsValidHeaderValue(string value) => value.All(x => x is >= ' ' and <= '~' or '\t');

    private class LinkInfo(string fullName, bool? isDirectory) : IFileLinkInfo
    {
        public string FullName { get; } = fullName;
        public bool Exists => true;
        public bool? IsDirectory { get; } = isDirectory;

        public DateTime? CreationTime { get; set; }
        public DateTime? LastWriteTime { get; set; }
        public bool IsHidden => false;
        public bool IsReadOnly => false;

        public string ContentPath => FullName;
        public long Length { get; set; }
        public FileHash Hash { get; set; }

        public bool CanRead => true;
        public bool CanWrite => false;
    }
}
