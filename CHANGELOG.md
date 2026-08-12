# Changelog

All notable changes to this project are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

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

[2.0.0]: https://github.com/TagBites/TagBites.IO.Http/compare/1.3.3...2.0.0
[1.3.3]: https://github.com/TagBites/TagBites.IO.Http/compare/1.3.2...1.3.3
[1.3.2]: https://github.com/TagBites/TagBites.IO.Http/compare/1.3.1...1.3.2
[1.3.1]: https://github.com/TagBites/TagBites.IO.Http/compare/1.3.0...1.3.1
[1.3.0]: https://github.com/TagBites/TagBites.IO.Http/compare/1.2.0...1.3.0
[1.2.0]: https://github.com/TagBites/TagBites.IO.Http/compare/1.1.1...1.2.0
[1.1.1]: https://github.com/TagBites/TagBites.IO.Http/compare/1.1.0...1.1.1
[1.1.0]: https://github.com/TagBites/TagBites.IO.Http/releases/tag/1.1.0
