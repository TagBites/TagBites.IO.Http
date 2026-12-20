# Changelog

All notable changes to this project are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [2.1.0] - 2026-12-22

### Changed
- Requires `TagBites.IO` 2.1.0.
- The `FullName` of every link starts with `/` and the parent of a top-level link is the root directory, previously `GetDirectory("x").FullName` was `x` with no parent.

### Fixed
- A link taken from `GetDirectory("/")` requests an address with a single `/` after the base address, previously the address held `//`.
- A top-level name is looked up in the root listing, so reading a file that the listing does not name throws `FileNotFoundException`, previously a name without a leading `/` was always reported as an existing directory and could be read. A failed request for the root listing, e.g. with status 500, throws an exception, while 403 and 404 mean a site without a root listing.
- On a site without a root listing, a top-level file with a leading `/` can be read, previously it was reported as missing or an exception was thrown. `Exists` is `true` there for every top-level name, so `Copy` with `overwrite` and `SyncWith` replace a local file with the page that the server returns with status 200 for a missing file.
- On a site without a root listing, `GetExisting` returns a top-level name only when it is a directory with its own `.dirls` file, previously a name without a leading `/` was always returned as a directory.
- A listing that fails with a status other than 404, e.g. 403 or 500, throws an exception, and so does a missing listing of the root directory. Previously a listing that is not recursive reported the directory as empty, so `SyncWith` could delete the local copy.
- `Exists`, `GetExisting` and any other lookup of a name do not wait for an open stream of the same file system, previously a lookup of a name with a leading `/` or in a subdirectory waited until the stream was closed.
- A listing skips an entry that names the directory itself or its parent, e.g. `.`, previously a recursive listing of such a directory did not end.
- `CreateRecursiveDirectoryInfo` stores names relative to the indexed directory, previously the index of a subdirectory held the full paths of the writer and a recursive listing threw an exception.
- `CreateRecursiveDirectoryInfo` skips a link whose `FullName` differs from an ignored path only in its separators or a trailing separator, e.g. `wwwroot\files\temp` for the ignored path `wwwroot/files/temp/`, previously the ignored path had to equal the `FullName`.
- The asynchronous methods report a name in a subdirectory whose listing is missing with status 404 as not existing, previously they threw an exception.
- A name with an escaped parent segment, e.g. `%2e%2e`, throws `ArgumentException`, previously the request left the base address.
- On Windows, a file or directory with a colon in its name, e.g. `notes:v2.txt`, exists and can be read, previously `GetFile` and the listing of its directory threw an exception, and `GetDirectory` reported it as missing.

## [2.0.0] - 2026-08-23

### Changed
- Requires `TagBites.IO` 2.0.0.
- The license is Apache-2.0, previously MIT.

### Fixed
- `LastWriteTime` was read from the wrong column of the directory info file.
- A recursive listing failed when the recursive index was missing instead of falling back to a plain listing.

## [1.3.3] - 2024-03-21

### Added
- File system name and kind.

### Performance
- Faster recursive listing.

## [1.3.2] - 2024-02-02

### Fixed
- `GetLinks` returned `null` in some cases.

### Removed
- The `CorrectPath` method, now provided by the core library.

## [1.3.1] - 2023-09-25

### Changed
- Asynchronous methods use `HttpClient`.

## [1.3.0] - 2023-06-27

### Added
- Write support on top of the read-only HTTP file system.
- Asynchronous read operations.
- `HttpFileSystemOptions`, including a request timeout and a random address suffix that defeats caching.

### Fixed
- Incorrect suffix appended to the address.

## [1.2.0] - 2023-02-17

### Changed
- Updated to the current core library version.

## [1.1.1] - 2022-09-02

### Fixed
- A missing `try`/`catch` let a transport error escape as an unexpected exception type.

## [1.1.0] - 2021-10-22

### Added
- First release. Read-only HTTP support for `TagBites.IO`.

[2.1.0]: https://github.com/TagBites/TagBites.IO.Http/compare/2.0.0...2.1.0
[2.0.0]: https://github.com/TagBites/TagBites.IO.Http/compare/1.3.3...2.0.0
[1.3.3]: https://github.com/TagBites/TagBites.IO.Http/compare/1.3.2...1.3.3
[1.3.2]: https://github.com/TagBites/TagBites.IO.Http/compare/1.3.1...1.3.2
[1.3.1]: https://github.com/TagBites/TagBites.IO.Http/compare/1.3.0...1.3.1
[1.3.0]: https://github.com/TagBites/TagBites.IO.Http/compare/1.2.0...1.3.0
[1.2.0]: https://github.com/TagBites/TagBites.IO.Http/compare/1.1.1...1.2.0
[1.1.1]: https://github.com/TagBites/TagBites.IO.Http/compare/1.1.0...1.1.1
[1.1.0]: https://github.com/TagBites/TagBites.IO.Http/releases/tag/1.1.0
