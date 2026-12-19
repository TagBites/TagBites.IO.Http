using Xunit;

namespace TagBites.IO.Http.Tests;

public class HttpFileSystemDirectoryInfoTests
{
    [Theory]
    [InlineData("downloads/private")]
    [InlineData("/downloads/private")]
    [InlineData("downloads/private/")]
    [InlineData("downloads\\private")]
    public void CreateRecursiveDirectoryInfo_IgnoredDirectory_IsNotListed(string ignoredPath) => Assert.Equal(["/notes.txt", "/setup.exe"], GetListedPaths(ignoredPath));

    [Theory]
    [InlineData("downloads/notes.txt")]
    [InlineData("/downloads/notes.txt")]
    public void CreateRecursiveDirectoryInfo_IgnoredFile_IsNotListed(string ignoredPath) => Assert.Equal(["/private", "/private/keys.txt", "/setup.exe"], GetListedPaths(ignoredPath));

    [Fact]
    public void CreateRecursiveDirectoryInfo_EmptyIgnoredPath_IsSkipped() => Assert.Equal(4, GetListedPaths(string.Empty).Length);

    [Fact]
    public void CreateRecursiveDirectoryInfo_IgnoredPathWithInvalidCharacterOnLocalDisk_IsSkipped()
    {
        var directory = FileSystem.Local.GetDirectory(AppContext.BaseDirectory).GetDirectory($"downloads-{Guid.NewGuid():N}");
        try
        {
            Assert.Equal(4, GetListedPaths(directory, "*.tmp|*.bak").Length);
        }
        finally
        {
            directory.Delete(true);
        }
    }

    private static string[] GetListedPaths(params string[] ignoredPaths) => GetListedPaths(MemoryFileSystem.CreateMemory().GetDirectory("downloads"), ignoredPaths);
    private static string[] GetListedPaths(DirectoryLink directory, params string[] ignoredPaths)
    {
        directory.GetFile("setup.exe").WriteAllText("setup");
        directory.GetFile("notes.txt").WriteAllText("notes");
        directory.GetFile("private/keys.txt").WriteAllText("keys");

        HttpFileSystem.CreateRecursiveDirectoryInfo(directory, ignoredPaths, ".dirinfo");

        return directory.GetFile(".dirinfo").ReadAllText()
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(x => x.Split('\t')[^1])
            .Order(StringComparer.Ordinal)
            .ToArray();
    }
}
