using System.Reflection;
using Xunit;

namespace TagBites.IO.Http.Tests;

public class HttpFileSystemOperationsAddressTests
{
    private const string Address = "https://downloads.tagbites.com/files";


    [Theory]
    [InlineData("/setup.exe", "https://downloads.tagbites.com/files/setup.exe")]
    [InlineData("/tools/setup.exe", "https://downloads.tagbites.com/files/tools/setup.exe")]
    public void GetAddress_RootedFullName_JoinsWithSingleSeparator(string fullName, string expected) => Assert.Equal(expected, GetAddress(fullName));

    [Theory]
    [InlineData("/", "https://downloads.tagbites.com/files/.dirinfo")]
    [InlineData("/tools", "https://downloads.tagbites.com/files/tools/.dirinfo")]
    public void GetAddress_DirectoryInfoFile_JoinsWithSingleSeparator(string directoryFullName, string expected) => Assert.Equal(expected, GetAddress(directoryFullName, ".dirinfo"));

    private static string GetAddress(params object[] arguments)
    {
        var operations = new HttpFileSystemOperations(Address, new HttpFileSystemOptions());
        var types = arguments.Select(x => x.GetType()).ToArray();
        var method = typeof(HttpFileSystemOperations).GetMethod("GetAddress", BindingFlags.NonPublic | BindingFlags.Instance, null, types, null)!;

        return (string)method.Invoke(operations, arguments)!;
    }
}
