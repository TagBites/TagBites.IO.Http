# TagBites.IO.Http

[![Nuget](https://img.shields.io/nuget/v/TagBites.IO.Http.svg)](https://www.nuget.org/packages/TagBites.IO.Http/)
![.NET Standard 2.0](https://img.shields.io/badge/.NET%20Standard-2.0-512BD4)
[![License](https://img.shields.io/github/license/TagBites/TagBites.IO.Http)](https://github.com/TagBites/TagBites.IO.Http/blob/master/LICENSE.md)
[![Downloads](https://img.shields.io/nuget/dt/TagBites.IO.Http.svg)](https://www.nuget.org/packages/TagBites.IO.Http/)

Read-only HTTP file system support for [TagBites.IO](https://github.com/TagBites/TagBites.IO). Browse and read files published over plain HTTP through the same `FileSystem` API used for local disk and other storages.

Each directory carries an index file, `.dirls` or `.dirrls`, describing its contents. `TagBites.IO.Http` reads that index, so the web server needs no directory listing support of its own.

## Install

```
dotnet add package TagBites.IO.Http
```

Targets `netstandard2.0`. No dependencies beyond `TagBites.IO`.

## Usage

```csharp
using var fs = HttpFileSystem.Create("https://example.com/files");

var file = fs.GetFile("/reports/summary.txt");
var content = file.ReadAllText();

foreach (var link in fs.GetDirectory("/reports").GetFiles())
    Console.WriteLine(link.FullName);
```

Connection options, capabilities and limits: [documentation](https://tagbites.com/io/file-systems/http).

## Links

- [Changelog](https://tagbites.com/io/changelog#http)
