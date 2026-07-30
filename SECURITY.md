# Security Policy

## Supported versions

Security fixes are provided for the latest released version.

| Version | Supported |
|---------|-----------|
| 1.3.x   | ✅        |
| < 1.3   | ❌        |

## Reporting a vulnerability

Please **do not** open a public issue for security problems.

Report vulnerabilities privately through GitHub: **Security → [Report a vulnerability](https://github.com/TagBites/TagBites.IO.Http/security/advisories/new)**.

Include a description, the affected version, and a minimal program that reproduces the issue. We aim to acknowledge reports within a few business days and to release a fix or mitigation as soon as a valid issue is confirmed.

## Security model

This package is a provider for [TagBites.IO](https://github.com/TagBites/TagBites.IO). The core security model - no sandbox, paths are the only limit, advisory permissions, content buffered through the system temporary directory - is described in the [core security policy](https://github.com/TagBites/TagBites.IO/blob/master/SECURITY.md). What follows is specific to this provider.

### Scope

This provider is read-only unless a write file system is supplied. Directory listings are reconstructed from an index file served by the remote host, so a hostile or compromised host controls the entire view of the tree.

### Transport

Whatever the address specifies. Over plain `http://` both the request and the response are unprotected.
