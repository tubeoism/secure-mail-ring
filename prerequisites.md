# Prerequisites

What a machine needs to build, test and run this repository. Install only what is missing, and keep
installs scoped to the project (npm packages in `node_modules`, NuGet packages in the user cache).

## Office add-in (TypeScript, `src/`, `packages/`)

| Tool | Version | Check | Notes |
|---|---|---|---|
| Node.js | 20 or newer (CI uses 22) | `node --version` | `package.json` `engines.node` is `>=20` |
| npm | comes with Node | `npm --version` | `npm ci` installs into `node_modules` only |

`npm run verify` runs lint, format check, type check, tests, path and i18n checks.

## Classic-Outlook COM add-in (`com/`)

| Tool | Version | Check | Notes |
|---|---|---|---|
| .NET SDK | 8.0 or newer | `dotnet --list-sdks` | Builds the .NET Framework 4.8.1 add-in too: reference assemblies and the Outlook interop types come from NuGet, so no Visual Studio and no targeting pack |
| Node.js | 22 or newer | `node --version` | Only to regenerate `com/tests/.../Fixtures/parity.json` (`--experimental-strip-types`); no npm install needed |

To run the add-in (on the Windows machine that uses it):

| Requirement | Check |
|---|---|
| Windows 10 or 11 | `winver` |
| Classic Outlook (Microsoft 365 Apps or Office 2016 or newer), not "new Outlook" | `com/scripts/check-environment.ps1` |
| .NET Framework 4.8.1 (release key 533320 or higher) | `com/scripts/check-environment.ps1` |

Installing the add-in needs no administrator rights: `com/scripts/install-addin.ps1` writes to
`HKCU` and `%LOCALAPPDATA%` only. See `com/README.md`.
