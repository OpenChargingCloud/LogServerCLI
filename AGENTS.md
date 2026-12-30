# AGENTS.md

For coding agents working in this repository. What the log server does, its
switches, its configuration and its JSON API are in the [README](README.md);
how it is installed is in [deploy/INSTALL.md](deploy/INSTALL.md). Here is what
is needed to change it without breaking something.


## What is where

This repository is thin: a command line, its tests, the deployment files and
CI. Nearly all of the code is in submodules, each a repository of its own.

| | |
|---|---|
| `LogServerCLI/Program.cs` | the log server's own switches, and its lines of the banner |
| `LogServerCLITests/` | tests of the switches and of the systemd units |
| `libs/LogServer/` | the log server: settings, upload store, upload port, SFTP, uploaders, JSON API, prompt commands, web interface |
| `libs/WWCP_Node/` | what every node of the family shares: accounts, configuration, certificates, SSH, log, systemd, and `Frontend/` |
| `libs/Hermod/` | HTTP, TLS, SSH, SFTP, DNS |
| `libs/Norn/`, `libs/Urdr/`, `libs/Styx/` | NTS/NTP, time stamps, basics |
| `libs/MetrologicalCBOR.NET/`, `libs/COSE.NET/`, `libs/TOTP.NET/` | what Styx, WWCP_Core and Hermod need beside them: CBOR with units, signatures, one-time passwords |
| `libs/WWCP_Core/` | only `WWCP_CoreData` is used; the rest is not in the solution, and need not build here |

Make a change where it belongs: what is only about uploads goes into
LogServer, what every node should have into WWCP_Node, what is about a
protocol into Hermod. WWCP_Node and Hermod are used by other programs too, so
do not put anything about the log server into them.


## Building

.NET 11 and Node 22 or newer (CI uses 24).

```
git submodule update --init --recursive
dotnet build LogServerCLI.slnx
dotnet run --project LogServerCLI -- --help
```

* The build runs `npm ci` and webpack when the frontend's inputs changed, and
  embeds the result. `-p:SkipFrontendBuild=true` leaves that out.
* COSE.NET carries a MetrologicalCBOR.NET of its own. `MetrologicalCBORProject`
  in `Directory.Build.props` has every project build the one in `libs/`
  instead. Keep that: two copies are two types that do not match.
* The program is `cloud.charging.open.LogServer` (`.dll`, `.exe`), not
  `LogServerCLI`. That name comes from `AssemblyName` and is repeated in
  `ci.yml`, `nightly.yml`, `starts-and-answers.sh`, `run.sh`, the README and
  `deploy/`: change it everywhere or nowhere.
* `run.sh` builds only when there is no build yet. After a change, build first.
* `updateAndBuild.sh` pulls; with `--tips` it also moves every submodule. It
  is not merely a build script.


## Testing

```
dotnet test LogServerCLITests/LogServerCLITests.csproj
dotnet test libs/LogServer/LogServerTests/LogServerTests.csproj
dotnet test libs/WWCP_Node/WWCP_Node_Tests/WWCP_Node_Tests.csproj
```

The first is quick, the second takes minutes, the third about a quarter of an
hour, and Hermod's own suite longer still. While working, use `--filter`;
before finishing, run the whole suite of whatever was changed, and
`LogServerTests` after any change in a library below it.

The tests of the libraries include some that ask real servers on the Internet.
To leave them out:

```
dotnet test LogServerCLI.slnx --filter "TestCategory!=LiveDNS&TestCategory!=External&TestCategory!=LiveNetwork"
```

The web interface, in `libs/LogServer/LogServer/Frontend`:

```
npm run typecheck
npm run typecheck:test
npm test
```

Its tests also need `libs/WWCP_Node/Frontend` to be checked out.

`.github/scripts/starts-and-answers.sh` starts a Release build and uploads a
file to it. Run it from the repository root, in bash, after
`dotnet build LogServerCLI.slnx --configuration Release`, when the start, the
sign-in, the API or the upload path changed.

A bug fix comes with a test that fails without it.


## What has to change together

* **A switch**: `Program.cs` (parsing, usage and `ParsedSwitches.Apply`),
  `CommandLineTests.cs`, the table in the README, and - where it names a port
  or a path - what `--systemd-unit` and `--systemd-socket` write.
* **The systemd unit**: `deploy/logservercli.service` must stay exactly what
  `--systemd-unit` writes; a test compares them. Generate it after a build, do
  not edit it by hand - and in bash, as Windows PowerShell's `>` writes UTF-16:
  `dotnet LogServerCLI/bin/Debug/net11.0/cloud.charging.open.LogServer.dll --systemd-unit > deploy/logservercli.service`
* **A setting**: `LogServerSettings.cs`, the `logServer` section in the
  README, and - where it can be changed while running - the frontend's
  `src/api/client.ts` and `src/pages/logServer.ts`.
* **A route**: `LogServerHTTPAPI.cs`, the rights in `LogServerAccess.cs`, the
  frontend's `src/api/client.ts`, and the README's table.


## What must stay true

* An upload is streamed to the disk and never held in memory, and never
  overwrites another. One refused or broken off leaves nothing behind.
* An uploader uploads for its own charging station only, unless granted more -
  over HTTP, mTLS and SFTP alike.
* File names, station names and archive entries come from outside: never build
  a path from them unchecked.
* The web interface and SSH listen on 127.0.0.1 unless told otherwise.
* Under systemd the program's own directory is read-only
  (`ProtectSystem=strict`). Write below the state directory, never beside the
  program: Hermod's `HTTPAPI` logs there by default, so give it a
  `LoggingPath`.
* Passwords, tokens and private keys do not go into the log, into test output
  or into a commit. `configuration.json`, `accounts/`, `certificates/`,
  `ssh/`, `sftp/`, `uploads/` and `logs/` in the root belong to a running log
  server: they are ignored by git, and are neither to be committed nor
  deleted.


## Style

Follow the file you are in. In C#:

* the license header, then `#region Usings`; block-scoped namespaces;
* `String`, `Boolean`, `Int32` rather than `string`, `bool`, `int`;
* parameters in PascalCase, local variables in camelCase;
* aligned `=`, `:` and arguments, and blank lines inside the braces of longer
  bodies;
* XML comments on what is public. Other comments say why, not what.

The frontend is TypeScript and SCSS with lit-html, and no other framework.
TypeScript stays at 6: 7 breaks ts-loader.

Documentation, comments and commit messages are in English.


## Git and submodules

* Commit and push only when asked to. Look at `git status` first, in the
  submodules too: changes you did not make are somebody's work.
* A change in a library is a commit in that submodule, on its `master`, and
  then a commit here that moves the gitlink. Check the branch before you
  commit: `git submodule update` leaves a detached HEAD.
* Push the submodules first and this repository last, or CI cannot check out
  the commits it names. Where a clone has several remotes, push to all of
  them.
* The build stamps the commit into every assembly, and `-dirty` when git
  reports anything at all, untracked files among it.
* A commit message says what changed and why; where submodules moved, which
  ones and what they bring.
* Packages are updated in the repository that names them. Look upstream
  first: the same update is often already there.
