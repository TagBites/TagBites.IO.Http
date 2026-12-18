using System.Net;
using System.Net.Sockets;
using System.Text;
using Xunit;

namespace TagBites.IO.Http.Tests;

public sealed class HttpFileSystemReadTests : IDisposable
{
    private readonly Dictionary<string, string> _files = [];
    private readonly HttpListener _listener = new();
    private readonly string _address;

    public HttpFileSystemReadTests()
    {
        _address = $"http://localhost:{GetFreePort()}/";
        _listener.Prefixes.Add(_address);
        _listener.Start();
        _ = ListenAsync();
    }


    public void Dispose() => _listener.Close();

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

    private FileSystem CreateFileSystem() => HttpFileSystem.Create(_address + "files");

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
                context.Response.StatusCode = (int)HttpStatusCode.NotFound;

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
