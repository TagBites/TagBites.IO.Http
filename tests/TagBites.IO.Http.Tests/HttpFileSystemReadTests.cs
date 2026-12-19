using System.Net;
using System.Net.Sockets;
using System.Text;
using Xunit;

namespace TagBites.IO.Http.Tests;

public sealed class HttpFileSystemReadTests : IDisposable
{
    private const string Page = "<html>\n<body>Downloads</body>\n</html>\n";

    private readonly Dictionary<string, string> _files = [];
    private readonly Dictionary<string, HttpStatusCode?> _failures = [];
    private readonly HttpListener _listener = new();
    private readonly string _address;

    private HttpStatusCode MissingFileStatusCode { get; set; } = HttpStatusCode.NotFound;
    private string? MissingFileContent { get; set; }

    public HttpFileSystemReadTests()
    {
        _address = $"http://localhost:{GetFreePort()}/";
        _listener.Prefixes.Add(_address);
        _listener.Start();
        _ = ListenAsync();
    }


    public void Dispose() => _listener.Close();

    [Theory]
    [InlineData("setup.exe", false, HttpStatusCode.NotFound)]
    [InlineData("setup.exe", true, HttpStatusCode.NotFound)]
    [InlineData("/setup.exe", false, HttpStatusCode.NotFound)]
    [InlineData("/setup.exe", true, HttpStatusCode.NotFound)]
    [InlineData("setup.exe", false, HttpStatusCode.Forbidden)]
    [InlineData("setup.exe", true, HttpStatusCode.Forbidden)]
    public async Task ReadAllText_RootWithoutListingFile_ReadsTopLevelFileAsync(string name, bool async, HttpStatusCode missingFileStatusCode)
    {
        MissingFileStatusCode = missingFileStatusCode;
        _files["/files/setup.exe"] = "setup";
        var fileSystem = CreateFileSystem();

        var content = async
            ? await (await fileSystem.GetFileAsync(name)).ReadAllTextAsync()
            : fileSystem.GetFile(name).ReadAllText();

        Assert.Equal("setup", content);
    }

    [Theory]
    [InlineData("setup.exe", HttpStatusCode.InternalServerError, false)]
    [InlineData("setup.exe", HttpStatusCode.InternalServerError, true)]
    [InlineData("/setup.exe", HttpStatusCode.Gone, false)]
    [InlineData("/setup.exe", HttpStatusCode.Gone, true)]
    [InlineData("setup.exe", null, false)]
    [InlineData("setup.exe", null, true)]
    public async Task ReadAllText_ListingUnderTheFileNameFails_ReadsTopLevelFileAsync(string name, HttpStatusCode? listingStatusCode, bool async)
    {
        _files["/files/setup.exe"] = "setup";
        _failures["/files/setup.exe/.dirls"] = listingStatusCode;
        var fileSystem = CreateFileSystem(timeout: 1000);

        var content = async
            ? await (await fileSystem.GetFileAsync(name)).ReadAllTextAsync()
            : fileSystem.GetFile(name).ReadAllText();

        Assert.Equal("setup", content);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ReadAllText_PageInsteadOfTheListingFile_ReadsTopLevelFileAsync(bool async)
    {
        MissingFileStatusCode = HttpStatusCode.OK;
        MissingFileContent = Page;
        _files["/files/setup.exe"] = "setup";
        var fileSystem = CreateFileSystem();

        Assert.Equal("setup", async ? await (await fileSystem.GetFileAsync("setup.exe")).ReadAllTextAsync() : fileSystem.GetFile("setup.exe").ReadAllText());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SyncWith_ListedDirectoryWithoutListingFile_CreatesItEmptyAsync(bool async)
    {
        var site = MemoryFileSystem.CreateMemory();
        var builder = HttpFileSystem.CreateBuilder(site);
        builder.GetFile("/files/setup.exe").WriteAllText("setup");
        builder.GetDirectory("/files/tools").Create();
        foreach (var file in site.GetDirectory("/files").GetFiles("*", true))
            _files[file.FullName] = file.ReadAllText();
        var source = CreateFileSystem().GetDirectory("/");
        var destination = CreateDestination();

        await SyncAsync(source, destination, async);

        Assert.Equal(["/downloads/setup.exe", "/downloads/tools"], destination.GetLinks("*", true).Select(x => x.FullName).Order(StringComparer.Ordinal));
        Assert.Empty(async ? await source.GetDirectory("tools").GetLinksAsync() : source.GetDirectory("tools").GetLinks());
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, false)]
    [InlineData(HttpStatusCode.NotFound, true)]
    [InlineData(HttpStatusCode.OK, false)]
    [InlineData(HttpStatusCode.OK, true)]
    public async Task SyncWith_RootWithoutListing_KeepsTheDestinationAsync(HttpStatusCode missingFileStatusCode, bool async)
    {
        MissingFileStatusCode = missingFileStatusCode;
        MissingFileContent = Page;
        var source = CreateFileSystem().GetDirectory("/");
        var destination = CreateDestination();

        await Assert.ThrowsAnyAsync<Exception>(async () => _ = async ? await source.GetLinksAsync() : source.GetLinks());
        await Assert.ThrowsAnyAsync<Exception>(async () => _ = async ? await source.GetLinksAsync("*", true) : source.GetLinks("*", true));
        await Assert.ThrowsAnyAsync<Exception>(() => SyncAsync(source, destination, async));

        Assert.Equal("notes", destination.GetFile("tools/notes.txt").ReadAllText());
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, null, false)]
    [InlineData(HttpStatusCode.NotFound, null, true)]
    [InlineData(HttpStatusCode.OK, null, false)]
    [InlineData(HttpStatusCode.OK, null, true)]
    [InlineData(HttpStatusCode.Forbidden, null, false)]
    [InlineData(HttpStatusCode.Forbidden, null, true)]
    [InlineData(HttpStatusCode.NotFound, HttpStatusCode.Forbidden, false)]
    [InlineData(HttpStatusCode.NotFound, HttpStatusCode.Forbidden, true)]
    [InlineData(HttpStatusCode.NotFound, HttpStatusCode.Unauthorized, false)]
    [InlineData(HttpStatusCode.NotFound, HttpStatusCode.Unauthorized, true)]
    [InlineData(HttpStatusCode.NotFound, HttpStatusCode.InternalServerError, false)]
    [InlineData(HttpStatusCode.NotFound, HttpStatusCode.InternalServerError, true)]
    public async Task Copy_UnlistedDirectoryWithoutListing_KeepsTheDestinationAsync(HttpStatusCode missingFileStatusCode, HttpStatusCode? directoryStatusCode, bool async)
    {
        MissingFileStatusCode = missingFileStatusCode;
        MissingFileContent = Page;
        if (directoryStatusCode is { } statusCode)
            _failures["/files/tools/.dirls"] = statusCode;
        var source = CreateFileSystem().GetDirectory("/tools");
        var destination = CreateDestination();

        await Assert.ThrowsAnyAsync<Exception>(() => CopyAsync(source, destination, async));
        await Assert.ThrowsAnyAsync<Exception>(() => SyncAsync(source, destination, async));

        Assert.Equal("notes", destination.GetFile("tools/notes.txt").ReadAllText());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Copy_ListingOnlyUnderTheConfiguredName_KeepsTheDestinationAsync(bool async)
    {
        _files["/files/tools/index.txt"] = "F\t-\t-\t5\t-\t-\tnotes.txt\n";
        var source = HttpFileSystem.Create(_address + "files", "index.txt").GetDirectory("/tools");
        var destination = CreateDestination();

        await Assert.ThrowsAsync<DirectoryNotFoundException>(() => CopyAsync(source, destination, async));

        Assert.Equal("notes", destination.GetFile("tools/notes.txt").ReadAllText());
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, false)]
    [InlineData(HttpStatusCode.NotFound, true)]
    [InlineData(HttpStatusCode.OK, false)]
    [InlineData(HttpStatusCode.OK, true)]
    [InlineData(HttpStatusCode.Forbidden, false)]
    [InlineData(HttpStatusCode.Forbidden, true)]
    public async Task Copy_UnlistedDirectoryWithListing_CopiesItAsync(HttpStatusCode missingFileStatusCode, bool async)
    {
        MissingFileStatusCode = missingFileStatusCode;
        MissingFileContent = Page;
        _files["/files/tools/.dirls"] = "F\t-\t-\t5\t-\t-\tnotes.txt\n";
        _files["/files/tools/notes.txt"] = "draft";
        var fileSystem = CreateFileSystem();
        var destination = CreateDestination();

        await CopyAsync(fileSystem.GetDirectory("tools"), destination.GetDirectory("tools"), async);

        Assert.Equal("draft", destination.GetFile("tools/notes.txt").ReadAllText());
        Assert.IsType<DirectoryLink>(async ? await fileSystem.GetExistingAsync("tools") : fileSystem.GetExisting("tools"));
        Assert.Null(async ? await fileSystem.GetExistingAsync("setup.exe") : fileSystem.GetExisting("setup.exe"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SyncWith_MissingFileOverDirectory_KeepsTheDirectoryAsync(bool async)
    {
        var source = CreateFileSystem().GetFile("/tools");
        var destination = CreateDestination();
        var file = destination.GetFile("tools");

        await Assert.ThrowsAsync<FileNotFoundException>(() => async
            ? source.SyncWithAsync(file, FileSystemSynchronizeMode.OneWayWithRemoveNotExisting)
            : Task.Run(() => source.SyncWith(file, FileSystemSynchronizeMode.OneWayWithRemoveNotExisting)));

        Assert.Equal("notes", destination.GetFile("tools/notes.txt").ReadAllText());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Exists_StreamOfAnotherFileIsOpen_DoesNotWaitForItAsync(bool async)
    {
        _files["/files/.dirls"] = "F\t-\t-\t10\t-\t-\tnames.txt\nF\t-\t-\t5\t-\t-\tsetup.exe\n";
        _files["/files/names.txt"] = "setup.exe\n";
        var fileSystem = CreateFileSystem();
        var names = fileSystem.GetFile("names.txt");

        using var reader = new StreamReader(async ? await names.OpenReadAsync() : names.OpenRead());
        var name = (await reader.ReadLineAsync())!;
        var exists = Task.Run(async () => async ? (await fileSystem.GetFileAsync(name)).Exists : fileSystem.GetFile(name).Exists);

        Assert.True(await exists.WaitAsync(TimeSpan.FromSeconds(10)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Exists_FileMissingInListing_IsFalseAsync(bool async)
    {
        _files["/files/.dirls"] = "F\t-\t-\t5\t-\t-\tsetup.exe\n";
        var fileSystem = CreateFileSystem();

        Assert.True(await ExistsAsync("setup.exe"));
        Assert.False(await ExistsAsync("notes.txt"));
        Assert.False(await ExistsAsync("tools/notes.txt"));

        async Task<bool> ExistsAsync(string name) => async ? (await fileSystem.GetFileAsync(name)).Exists : fileSystem.GetFile(name).Exists;
    }

    [Theory]
    [InlineData("")]
    [InlineData("\n")]
    [InlineData("\r\n")]
    [InlineData(" ")]
    [InlineData("D\t-\t-\t-\t-\t-\t.\n")]
    public async Task Exists_EmptyListing_IsFalseAsync(string listing)
    {
        _files["/files/.dirls"] = listing;
        var fileSystem = CreateFileSystem();

        Assert.False(fileSystem.GetFile("setup.exe").Exists);
        Assert.False((await fileSystem.GetFileAsync("setup.exe")).Exists);
        Assert.Null(fileSystem.GetExisting("tools"));
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, false)]
    [InlineData(HttpStatusCode.InternalServerError, true)]
    [InlineData(HttpStatusCode.Unauthorized, false)]
    [InlineData(HttpStatusCode.Unauthorized, true)]
    public async Task Exists_ListingFailsOnTheServer_ThrowsAsync(HttpStatusCode statusCode, bool async)
    {
        MissingFileStatusCode = statusCode;
        var fileSystem = CreateFileSystem();

        await Assert.ThrowsAnyAsync<Exception>(async () => _ = async ? (await fileSystem.GetFileAsync("setup.exe")).Exists : fileSystem.GetFile("setup.exe").Exists);
    }

    [Theory]
    [InlineData("/", HttpStatusCode.InternalServerError, false)]
    [InlineData("/", HttpStatusCode.InternalServerError, true)]
    [InlineData("/", HttpStatusCode.Forbidden, false)]
    [InlineData("/", HttpStatusCode.Forbidden, true)]
    [InlineData("/tools", HttpStatusCode.ServiceUnavailable, false)]
    [InlineData("/tools", HttpStatusCode.ServiceUnavailable, true)]
    public async Task SyncWith_ListingFailsOnTheServer_KeepsTheDestinationAsync(string directoryName, HttpStatusCode statusCode, bool async)
    {
        if (directoryName != PathHelper.RootDirectory)
            _files["/files/.dirls"] = "D\t-\t-\t-\t-\t-\ttools\n";
        MissingFileStatusCode = statusCode;
        var destination = MemoryFileSystem.CreateMemory().GetDirectory("/downloads");
        destination.GetFile("tools/notes.txt").WriteAllText("notes");
        var source = CreateFileSystem().GetDirectory("/");

        await Assert.ThrowsAnyAsync<Exception>(() => async ? source.GetDirectory(directoryName).GetLinksAsync() : Task.Run(() => source.GetDirectory(directoryName).GetLinks()));
        await Assert.ThrowsAnyAsync<Exception>(() => async
            ? source.SyncWithAsync(destination, FileSystemSynchronizeMode.OneWayWithRemoveNotExisting)
            : Task.Run(() => source.SyncWith(destination, FileSystemSynchronizeMode.OneWayWithRemoveNotExisting)));

        Assert.Equal("notes", destination.GetFile("tools/notes.txt").ReadAllText());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SyncWith_DirectoryListedWithTrailingSeparator_CopiesItAsync(bool async)
    {
        _files["/files/.dirls"] = "F\t-\t-\t5\t-\t-\tsetup.exe\nD\t-\t-\t-\t-\t-\ttools/\n";
        _files["/files/tools/.dirls"] = "F\t-\t-\t5\t-\t-\tnotes.txt\n";
        _files["/files/setup.exe"] = "setup";
        _files["/files/tools/notes.txt"] = "notes";
        var source = CreateFileSystem().GetDirectory("/");
        var destination = MemoryFileSystem.CreateMemory().GetDirectory("/downloads");
        destination.GetFile("tools/notes.txt").WriteAllText("draft");

        if (async)
            await source.SyncWithAsync(destination, FileSystemSynchronizeMode.OneWayWithRemoveNotExisting);
        else
            source.SyncWith(destination, FileSystemSynchronizeMode.OneWayWithRemoveNotExisting);

        Assert.Equal("notes", destination.GetFile("tools/notes.txt").ReadAllText());
        Assert.True(source.GetDirectory("tools").Exists);
    }

    [Theory]
    [InlineData("F", ".")]
    [InlineData("F", ". ")]
    [InlineData("F", ".. ")]
    [InlineData("F", "..")]
    [InlineData("D", ".")]
    [InlineData("D", "")]
    [InlineData("D", "/")]
    public async Task GetLinks_NameOfTheDirectoryItself_IsSkippedAsync(string type, string name)
    {
        _files["/files/.dirls"] = $"F\t-\t-\t5\t-\t-\tsetup.exe\n{type}\t-\t-\t-\t-\t-\t{name}\n";
        var root = CreateFileSystem().GetDirectory("/");

        Assert.Equal(["/setup.exe"], root.GetLinks("*", true).Select(x => x.FullName));
        Assert.Equal(["/setup.exe"], (await root.GetLinksAsync("*", true)).Select(x => x.FullName));
    }

    [Theory]
    [InlineData("pub/setup.exe", false)]
    [InlineData("pub/setup.exe", true)]
    [InlineData("C:\\site\\setup.exe", false)]
    [InlineData("C:\\site\\setup.exe", true)]
    public async Task GetLinks_RecursiveListingWithNamesOfTheWriter_ReadsEveryDirectoryAsync(string name, bool async)
    {
        _files["/files/.dirrls"] = $"F\t-\t-\t5\t-\t-\t{name}\n";
        _files["/files/.dirls"] = "F\t-\t-\t5\t-\t-\tsetup.exe\nD\t-\t-\t-\t-\t-\ttools\n";
        _files["/files/tools/.dirls"] = "F\t-\t-\t5\t-\t-\tnotes.txt\n";
        var root = CreateFileSystem().GetDirectory("/");

        var links = async ? await root.GetLinksAsync("*", true) : root.GetLinks("*", true);

        Assert.Equal(["/setup.exe", "/tools", "/tools/notes.txt"], links.Select(x => x.FullName).Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GetLinks_RecursiveListingOfNestedDirectory_UsesNamesUnderTheAddress(bool localSource)
    {
        var parent = localSource
            ? FileSystem.Local.GetDirectory(AppContext.BaseDirectory).GetDirectory($"site-{Guid.NewGuid():N}")
            : MemoryFileSystem.CreateMemory().GetDirectory("/sites/downloads");
        try
        {
            parent.GetFile("setup.exe").WriteAllText("setup");
            parent.GetFile("tools/2026/notes.txt").WriteAllText("notes");
            HttpFileSystem.CreateRecursiveDirectoryInfo(parent);
            HttpFileSystem.CreateDirectoryInfo(parent);

            foreach (var file in parent.GetFiles("*", true))
                _files["/files/" + file.GetRelativeNameTo(parent)!.Replace(PathHelper.WindowsSeparator, PathHelper.DirectorySeparator)] = file.ReadAllText();

            var links = CreateFileSystem().GetDirectory("/").GetLinks("*", true);

            Assert.Equal(["/setup.exe", "/tools", "/tools/2026", "/tools/2026/notes.txt"], links.Select(x => x.FullName).Where(x => !x.Contains("/.dir")).Order(StringComparer.Ordinal));
            Assert.Equal("notes", links.OfType<FileLink>().Single(x => x.Name == "notes.txt").ReadAllText());
        }
        finally
        {
            parent.Delete(true);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GetLinks_EscapedParentSegment_ThrowsArgumentExceptionAsync(bool async)
    {
        _files["/.dirls"] = "F\t-\t-\t5\t-\t-\tsecret.txt\n";
        var directory = CreateFileSystem().GetDirectory("%2e%2e");

        await Assert.ThrowsAsync<ArgumentException>(() => async ? directory.GetLinksAsync() : Task.Run(() => directory.GetLinks()));
        await Assert.ThrowsAsync<ArgumentException>(async () => _ = async ? (await directory.FileSystem.GetDirectoryAsync("%2e%2e")).Exists : directory.Exists);
    }

    [Theory]
    [InlineData("files\\", false)]
    [InlineData("files\\", true)]
    [InlineData("files/", false)]
    [InlineData("files/", true)]
    public async Task ReadAllText_AddressWithTrailingSeparator_ReadsFileAsync(string name, bool async)
    {
        _files["/files/.dirls"] = "F\t-\t-\t5\t-\t-\tsetup.exe\n";
        _files["/files/setup.exe"] = "setup";
        var root = HttpFileSystem.Create(_address + name).GetDirectory("/");

        var file = Assert.IsType<FileLink>(Assert.Single(async ? await root.GetLinksAsync() : root.GetLinks()));

        Assert.Equal("setup", async ? await file.ReadAllTextAsync() : file.ReadAllText());
    }

    [Theory]
    [InlineData("%2e%2e/secret.txt")]
    [InlineData("tools/%2E%2E/%2e./secret.txt")]
    [InlineData("%2e%2e%2fsecret.txt")]
    [InlineData("%2e%2e%5csecret.txt")]
    [InlineData(".. ")]
    [InlineData("..\t")]
    [InlineData("..\n")]
    [InlineData("..?secret.txt")]
    public void ReadAllText_EscapedParentSegment_StaysUnderTheAddress(string name)
    {
        _files["/secret.txt"] = "secret";
        _files["/"] = "secret";
        var file = CreateFileSystem().GetFile(name);

        Assert.Throws<ArgumentException>(() => file.ReadAllText());
    }

    private FileSystem CreateFileSystem(int? timeout = null) => HttpFileSystem.Create(_address + "files", timeout: timeout);
    private static DirectoryLink CreateDestination()
    {
        var destination = MemoryFileSystem.CreateMemory().GetDirectory("/downloads");
        destination.GetFile("tools/notes.txt").WriteAllText("notes");
        return destination;
    }
    private static Task CopyAsync(DirectoryLink source, DirectoryLink destination, bool async) => async ? source.CopyAsync(destination, true) : Task.Run(() => source.Copy(destination, true));
    private static Task SyncAsync(DirectoryLink source, DirectoryLink destination, bool async)
    {
        return async
            ? source.SyncWithAsync(destination, FileSystemSynchronizeMode.OneWayWithRemoveNotExisting)
            : Task.Run(() => source.SyncWith(destination, FileSystemSynchronizeMode.OneWayWithRemoveNotExisting));
    }

    private async Task ListenAsync()
    {
        while (_listener.IsListening)
        {
            HttpListenerContext context;
            try
            {
                context = await _listener.GetContextAsync();
            }
            catch (Exception e) when (e is HttpListenerException or ObjectDisposedException)
            {
                return;
            }

            if (_files.TryGetValue(context.Request.Url!.AbsolutePath, out var content))
                context.Response.OutputStream.Write(Encoding.UTF8.GetBytes(content));
            else
            {
                var statusCode = _failures.TryGetValue(context.Request.Url.AbsolutePath, out var failure) ? failure : MissingFileStatusCode;
                // The client waits until its timeout
                if (statusCode == null)
                    continue;

                context.Response.StatusCode = (int)statusCode;
                if (MissingFileContent != null)
                    context.Response.OutputStream.Write(Encoding.UTF8.GetBytes(MissingFileContent));
            }

            context.Response.Close();
        }
    }
    private static int GetFreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();

        return port;
    }
}
