# LogServerCLI

![The EV charging test environment, the log server (Log) highlighted](docs/EVChargingTestEnvironment.svg)

[![CI](https://github.com/OpenChargingCloud/LogServerCLI/actions/workflows/ci.yml/badge.svg)](https://github.com/OpenChargingCloud/LogServerCLI/actions/workflows/ci.yml)
[![Nightly](https://github.com/OpenChargingCloud/LogServerCLI/actions/workflows/nightly.yml/badge.svg)](https://github.com/OpenChargingCloud/LogServerCLI/actions/workflows/nightly.yml)

One log server for charging stations: it takes the log files they upload - by
HTTP PUT on a port of its own, and over SFTP on its SSH server - keeps each of
them with what is known about how it came, and shows them in a web interface,
a JSON API and a prompt - at the console and over SSH - until 'quit' or Ctrl+C.

What a charging station is given as the location of OCPP's GetLog or
GetDiagnostics is an upload URL of this server, with the credentials of its
account in it; whatever arrives is listed at once - by time, filtered by
uploader and by charging station - to be read, downloaded or removed.

It is a sibling of [DNSServerCLI](https://github.com/OpenChargingCloud/DNSServerCLI),
[NTSServerCLI](https://github.com/OpenChargingCloud/NTSServerCLI),
[PKICLI](https://github.com/OpenChargingCloud/PKICLI) and the others, and is
built the same way. The HTTP and SSH servers below it are
[Hermod](https://github.com/Vanaheimr/Hermod)'s; what every program of the
family has - the sign-in, the name servers it asks itself, the groups of time
servers and the certificates they are held to, the SSH server with its command
line and its SFTP tree, and the log - is
[WWCP_Node](https://github.com/OpenChargingCloud/WWCP_Node); what is the log
server's own is in [LogServer](https://github.com/OpenChargingCloud/LogServer).


### Getting it

The libraries it is built from are submodules, so they have to come along:

```
git clone --recurse-submodules https://github.com/OpenChargingCloud/LogServerCLI.git
```

If you already cloned it without them:

```
git submodule update --init --recursive
```

**On Windows**, turn long paths on first: `git config --global core.longpaths true`.


### Building and running it

.NET 11 and Node 22 or newer. The build runs `npm ci` and `npm run build` for
the web interface itself whenever its inputs changed, and embeds it into the
assembly; `-p:SkipFrontendBuild=true` builds the rest alone.

```
dotnet build LogServerCLI.slnx
dotnet run --project LogServerCLI
```

or `./run.sh`, which takes the same switches. `--help` lists all of them.
Without a configuration file it takes uploads by HTTP PUT on port 8363, on
every address of both families, and over SFTP on its SSH server, and keeps
them in `uploads/` beside the configuration file - and serves its web
interface, its JSON API and its command line over SSH on 127.0.0.1 only:
http://127.0.0.1:2363/ and port 22363 (`--any` for every address, which SFTP
then listens on as well). At the first start it makes one account, `root`, and
shows its password once, on the console.

Every switch of the log server says for one start what the `logServer` section
says for every start:

| switch | |
|---|---|
| `--upload-port <n>` | the TCP port HTTP uploads are taken on (8363) |
| `--upload-listen <address>` | where HTTP uploads are taken (`any`, every address of both families) |
| `--upload-https` | HTTP uploads over TLS, with the certificate store's identity for the listener `upload` |
| `--upload-https-cert <file>` | the same with a certificate in a PEM file - certbot's `fullchain.pem` |
| `--upload-https-key <file>` | its key, where that is a file of its own - certbot's `privkey.pem` |
| `--upload-mtls` | require TLS client certificates on the upload port (validated against active `clientRoot` CAs in the certificate store) |
| `--upload-mtls-optional` | ask for TLS client certificates on the upload port, falling back to HTTP Basic Auth when none is presented |
| `--upload-url <url>` | the URL charging stations reach the upload port at (guessed where not given) |
| `--uploads <directory>` | where the uploads are kept (`uploads` beside the configuration file) |
| `--no-http-uploads` | no uploads by HTTP PUT |
| `--no-sftp-uploads` | no uploads over SFTP |
| `--anonymous-uploads` | HTTP uploads without credentials as well |
| `--max-file-size <bytes>` | the largest file taken (100 MiB) |
| `--max-total-size <bytes>` | the most bytes kept across all uploads |
| `--retention-days <days>` | how many days an upload is kept before expiring |
| `--evict-oldest` | evict the oldest upload(s) when a storage quota is reached |

A start that cannot have its port ends there and says which switch to give
instead.

On a Linux server it runs as a systemd service: [deploy/INSTALL.md](deploy/INSTALL.md)
says how, step by step.


### Uploaders

Files are uploaded under accounts of the node in the `uploader` role - one a
charging station, as a rule, named as the station is. They are made on the
**Uploaders** page, or at the prompt:

```
uploaders add CS001 The charger in the yard
```

which answers with the password of the new account, shown this once.
`uploaders disable CS001` temporarily pauses an uploader (refusing HTTP, mTLS
and SFTP uploads while keeping its password, SSH keys and station binding
intact), `uploaders enable CS001` lets it upload again, `uploaders password CS001`
makes it a new password, and `uploaders remove CS001` takes the role away again;
what it uploaded is kept. By default every uploader is
bound to its own charging station ID on HTTP PUT, mTLS and SFTP so one charging
station cannot upload into another's folder; a back end or site gateway that
uploads on behalf of multiple stations can be granted an explicit allowlist or
any station (`uploaders stations <name> CS001 CS002`, `uploaders stations <name> any`,
or `uploaders add backend-hub --any-station`, persisted in `uploader-stations.json`).
On the **Uploaders** page (or via `POST /api/v1/logServer/uploaders/sshKeys`),
each uploader's OpenSSH `.pub` or PuTTY RFC 4716 SSH public keys can also be
listed, authorized and revoked directly for passwordless SFTP uploads.


### Uploading by HTTP PUT

```
PUT http://<host>:8363/<charging station>/<file name>
PUT http://<host>:8363/<file name>
```

The body is the file, as it is. Signed in with HTTP Basic Auth as an uploader;
where the path names no charging station, the station is the uploader. By
default an uploader may upload only for its own charging station (`403` for any
other station in the path); a back end that uploads in the name of several
stations is granted those stations (or `anyStation`) on the **Uploaders** page,
via `POST /api/v1/logServer/uploaders/stations`, or with `uploaders stations`.

What a charging station is given as the location of GetLog or GetDiagnostics:

```
http://CS001:<password>@logs.example.org:8363/CS001/
```

and to try it by hand:

```
curl -u CS001:<password> -T diagnostics.zip http://127.0.0.1:8363/CS001/diagnostics.zip
```

It answers `201 Created` with the upload's metadata; `401` without
credentials (or with wrong ones), `403` for an account that is no uploader,
`413` for a file larger than `maxFileSize`, `408` for one that takes longer
than `httpUploadTimeout`. Nothing else is served on that port.

The body is written to the disk as it arrives - with a `Content-Length` or in
chunks - and never held in memory: an upload costs one buffer of 80 KiB,
however large the file. It lies in `.http-incoming` below the uploads until
its last byte is there, and is then moved into the store; one that is refused
or breaks off leaves nothing behind, and what one left when the log server
stopped is taken away at its next start.

The upload port is an HTTP server of its own, and has a certificate of its
own: `"logServer": { "tls": ... }` - or `--upload-https` - and not the web
interface's `web.tls`, so that either may speak TLS without the other, and
each under the name it is reached by. As `web.tls`, it is
`{ "certificate": "store" }` - the certificate store's TLS server identity for
the listener `upload`, or one told no listener; an identity told `web` only is
never shown here - or `{ "certificate": { "fullchain": "<file>", "privateKey":
"<file>" } }`, read again whenever the files change. With nothing to show, a
connection is refused rather than served in the clear.

Over plain HTTP the file and the password cross the network in the clear, and
the log server says so at every start - unless `publicURL` says `https`, which
means a proxy in front speaks TLS.

With `"clientCertificates": "require"` (or `--upload-mtls`), the upload port
enforces mutual TLS (mTLS): every charging station must present a TLS client
certificate chaining to an active `clientRoot` trust anchor in the node's
certificate store, and its Common Name (`CN`) identifies the uploader without
needing a password. `"clientCertificates": "allow"` (`--upload-mtls-optional`)
accepts mTLS client certificates while still letting stations without one sign
in via HTTP Basic Auth.

The URL the banner, the prompt and the web interface tell charging stations
is `publicURL` - `"https://logs.example.org:8363/"`, or a proxy's, a path
below it included - or `--upload-url`; where neither says it, it is guessed:
the address the port listens on, or the name of this machine where it listens
on every address, and the log says so.


### Uploading over SFTP

The node's SSH server serves an SFTP tree, and the log server adds `/upload`
to it. An uploader signs in with one of its SSH keys - given to it with
`sshKeys` or `--authorize-ssh-key CS001=<file>` - or, where the `ssh` section
says `"passwords": true`, with its password, and puts its files there:

```
sftp -P 22363 CS001@logs.example.org
sftp> put diagnostics.log /upload/
```

Every file put in `/upload` is taken into the store at once, so that the next
one of the same name never takes its place. The charging station of an SFTP
upload is the uploader it signed in as, or `<charging station>` when uploaded
into a subfolder `/upload/<charging station>/<file name>` (for a back end that
uploads on behalf of several stations).

A file put under `<name>.part` is not done yet: as the white paper "SFTP for
Logfile Uploads and Firmware Downloads" has it, a station uploads under that
name and renames it to `<name>` after the last byte - and that rename is what
is taken in. Each `.part` upload is held privately within its own SFTP session
(so concurrent `.part` uploads of the same name never overwrite each other) and
is discarded automatically if the session disconnects before renaming.


### The configuration

`configuration.json` below the repository root, or what `--config` names. The
section of the log server, with every key and its default:

```json
{
  "logServer": {
    "directory":             "uploads",
    "http":                  true,
    "httpListen":            "any",
    "httpPort":              8363,
    "tls":                   null,
    "clientCertificates":    "off",
    "publicURL":             null,
    "httpUploadTimeout":     3600,
    "anonymousHTTP":         false,
    "sftp":                  true,
    "maxFileSize":           104857600,
    "maxTotalSize":          null,
    "maxUploads":            null,
    "maxStationSize":        null,
    "maxUploadsPerStation":  null,
    "retentionDays":         null,
    "minFreeSpace":          null,
    "maxUploadsPerMinute":   null,
    "evictOldest":           false
  }
}
```

By default SSH and SFTP require an SSH public key (`"ssh": { "passwords": false }`).
To allow uploaders to sign in over SFTP with their password as well, add
`"ssh": { "passwords": true }` to `configuration.json`.

`tls` is `{ "certificate": "store" }` or `{ "certificate": { "fullchain":
"<file>", "privateKey": "<file>" } }` for HTTPS on the upload port, paths
beside the configuration file; `publicURL` the URL charging stations are told;
`httpUploadTimeout` how many seconds one HTTP upload may take from its first
byte to its last (an hour; at most a day); `maxFileSize` any number of bytes
a file can have - 10737418240 for 10 GiB, say. An upload is streamed to the
disk and hashed on the way, and downloads stream back from the disk the same
way, so Hermod's limit of a body held in memory (8 MiB) is not its limit, and
that of a body streamed is 64 bits.

Storage quotas (`maxTotalSize`, `maxUploads`, `maxStationSize`,
`maxUploadsPerStation`), free-space protection (`minFreeSpace`) and per-minute
rate limiting (`maxUploadsPerMinute`) protect the disk when a station uploads
in a fault loop. Reaching a quota refuses new uploads (`507 Insufficient
Storage` over HTTP) unless `evictOldest` is `true`, which evicts the oldest
upload(s) to make room. With `retentionDays` set, uploads older than so many
days expire automatically at startup and while the log server runs.

SFTP is served by default on a log server; `"ssh": { "sftp": false }` switches
it off for the whole node.

The web interface's port is not the upload port, and has a time of its own
for the body of one request: `"web": { "requestBodyTimeout": <seconds> }`,
five minutes where it is not said (WWCP_Node's; Hermod's 30 seconds before).


### Where the uploads are kept

Each file in a directory of its charging station below `directory`, under a
name of its own making - when it came, its number, and the name it came as -
so that nothing ever overwrites anything; and one line about it in
`uploads.jsonl` beside them: its number, time, protocol, uploader, charging
station, file name, size, SHA-256, the address it came from, and for HTTP the
Content-Type and User-Agent it said.


### The prompt

Beside every node's commands:

* `logServer` - where it takes uploads, how many it keeps, the newest;
* `uploads [<charging station> | search <text>]` - the newest uploads, of every
  station, of one, or matching a search term; `uploads remove <number>...`,
  `uploads remove station <name>` or `uploads remove olderThan <days>` removes
  one or many uploads and their files;
* `uploaders [add <name> [--any-station] [<what it is called>] | stations <name> own|any|<station...> | disable <name> | enable <name> | password <name> | remove <name>]`.

The prompt is the console's, and every account's over SSH:
`ssh -p 22363 root@127.0.0.1`.


### As a systemd service

**[deploy/INSTALL.md](deploy/INSTALL.md) is the installation, step by step:**
building it, the unit, the first sign-in, HTTPS and SFTP from outside, a disk
of its own for the uploads, socket activation, updating and removing it.

On Linux the log server runs as a systemd service, as every node of
[WWCP_Node](libs/WWCP_Node/README.md#running-under-systemd) does: no prompt at
the console, its command line over SSH alone, `Type=notify`, a log for the
journal, and what it keeps in `/var/lib/logservercli` - the uploads as well,
as `uploads` is beside the configuration.

```
dotnet publish LogServerCLI --configuration Release --runtime linux-x64 --self-contained --output /opt/logservercli
/opt/logservercli/cloud.charging.open.LogServer --systemd-unit --authorize-ssh-key root=/etc/logservercli/you.pub > /etc/systemd/system/logservercli.service
mkdir -p /etc/logservercli; cp you.pub /etc/logservercli/
systemctl daemon-reload
systemctl enable --now logservercli
journalctl -u logservercli -f
ssh -p 22363 root@127.0.0.1
```

`--systemd-unit` writes the unit instead of starting the log server, and
starts it with the rest of the command line - the upload switches as well.
Beside the ports of every node it knows the upload port: one below 1024,
`--upload-port 443`, gives the service `CAP_NET_BIND_SERVICE`. And it knows
the directory of the uploads: one of its own, `--uploads /srv/logs`, is
writable behind `ProtectSystem=strict` (`ReadWritePaths=`) - made beforehand,
and writable by the user systemd makes up for the service (`DynamicUser=yes`).
What the configuration file says instead is not known when the unit is
written: change the unit, or say it on its command line. The same for the
files of `--upload-https-cert` and `--upload-https-key`: certbot's
`privkey.pem` is root's alone, and the service is not root: give it a copy
it may read, or use `--upload-https` and the certificate store.

[`deploy/logservercli.service`](deploy/logservercli.service) is the unit as
`--systemd-unit` writes it without anything else.

`--systemd-socket` writes the `.socket` unit beside it: systemd holds the
ports itself - the web interface's and SSH's, as for every node, and the
upload port as well, on the address `--upload-listen` says - and hands them
over at the start. The upload server accepts on the socket it is handed
rather than binding one of its own: the port stays open while the service
restarts, a charging station that uploads meanwhile waits rather than being
refused, and `--upload-port 443` needs no capability.


### The web interface

http://127.0.0.1:2363/, signed in with an account of the node. Beside what
every node shows - its configuration, the name and time servers it asks
itself, the SSH server, the certificate store and the log - the log server has
three pages of its own:

* **Uploads** - every upload: when, of which charging station, the file, its
  size, HTTP or SFTP, by which uploader, from where; sorted by time, newest or
  oldest first, filtered by search text, charging station, uploader and
  `since`/`until` time window (kept in the address of the page, so that it can
  be sent as a link); a row opened shows its SHA-256, where it is kept, its
  Content-Type and User-Agent, and inspects what was uploaded: for `.zip`,
  `.tar.gz` / `.tgz` and `.tar` archives, every file inside can be browsed,
  filtered, read inline or downloaded on its own; log and `.gz` files open in a
  bounded head/tail log viewer with live line filtering. Multiple uploads can
  be selected to download together as one `.zip` archive or removed in bulk, and
  a new upload appears as it arrives.
* **Log server** - how uploads are taken, the URL a charging station is
  given and where the port listens, the TLS / mTLS status and certificate of
  the upload port, the `curl` and `sftp` lines to try it with, what is kept,
  and an editable runtime settings form persisted to `configuration.json`.
* **Uploaders** - the accounts in the uploader role, which charging stations
  each may upload for (`own station`, specific allowlist, or `any station`),
  how many uploads each made and when last; made with a form, bound to charging
  stations, temporarily paused or re-enabled, given a new password, authorized
  with OpenSSH or PuTTY SSH public keys for SFTP, or taken away.

The frontend is TypeScript and SCSS, drawn with lit-html and bundled by
webpack, in `libs/LogServer/LogServer/Frontend`; what every kind of node
shares comes from `libs/WWCP_Node/Frontend`.


### The JSON API

Below http://127.0.0.1:2363/api/, beside every node's routes, for an account
signed in at `/ext/login`:

| | |
|---|---|
| `GET  v1/logServer` | how the log server stands |
| `GET  v1/logServer/settings` | the `logServer` section as it is in effect |
| `PUT  v1/logServer/settings` | merge fields into `logServer` in `configuration.json` and apply live runtime settings |
| `GET  v1/logServer/uploads` | the uploads - `?uploader=`, `?chargingStation=`, `?search=`, `?since=`, `?until=`, `?order=newest\|oldest`, `?skip=`, `?take=` |
| `GET  v1/logServer/uploads/archive` | stream selected uploads (`?ids=1,2,3`) bundled as one `.zip` archive |
| `POST v1/logServer/uploads/remove` | bulk-remove uploads (`{ "ids" }` or `{ "chargingStation"?, "olderThanDays"? }`) |
| `GET  v1/logServer/uploads/{id}` | one upload |
| `GET  v1/logServer/uploads/{id}/file` | its file streamed from the disk; `?inline=true` as text |
| `GET  v1/logServer/uploads/{id}/inspect` | its kind (`zip`, `tar.gz`, `tar`, `gzip`, `text`, `binary`) and archive entries |
| `GET  v1/logServer/uploads/{id}/preview` | bounded UTF-8 preview (`?entry=`, `?mode=head\|tail`, `?maxBytes=`) |
| `GET  v1/logServer/uploads/{id}/entry` | one file extracted from an archive (`?path=`, `?inline=true`) |
| `POST v1/logServer/uploads/{id}/remove` | the upload and its file taken away |
| `GET  v1/logServer/uploaders` | the uploaders (including their station bindings and authorized SSH public keys) |
| `POST v1/logServer/uploaders` | `{ "id", "name"?, "sshKey"?, "anyStation"?, "allowedStations"? }` - an uploader more, answered with its password |
| `POST v1/logServer/uploaders/stations` | `{ "id", "anyStation"?, "allowedStations"? }` - configure which charging stations an uploader may upload for |
| `POST v1/logServer/uploaders/disable` | `{ "id" }` - temporarily pause an uploader without revoking its credentials or station binding |
| `POST v1/logServer/uploaders/enable` | `{ "id" }` - re-enable a paused uploader |
| `POST v1/logServer/uploaders/password` | `{ "id" }` - a new password |
| `POST v1/logServer/uploaders/sshKeys` | `{ "id", "key", "label"? }` - authorize an OpenSSH or PuTTY SSH public key |
| `POST v1/logServer/uploaders/sshKeys/remove` | `{ "id", "fingerprint" }` - revoke an uploader's SSH public key |
| `POST v1/logServer/uploaders/remove` | `{ "id" }` - no longer an uploader |

The event stream `v1/events` says `upload` and `uploadRemoved` as they happen.


### Who may do what

Three resources beside the node's: `uploads` - read, listed and downloaded;
edited, removed - `uploaders` - read, listed; edited, made, given a new
password, taken away - and `upload` - run, a file put. Two roles beside the
node's viewer and administrators: `uploader`, which may put files and nothing
else, and `operator`, who reads everything, downloads and removes uploads and
asks the name and time servers, but makes no uploaders.


### Where things are

| | |
|---|---|
| `LogServerCLI/` | the command line: the log server's own switches, and its lines of what the console says at a start |
| `LogServerCLITests/` | tests of the command line switches, systemd unit generation, and `deploy/logservercli.service` |
| `libs/LogServer/` | the log server itself - its settings, the store of the uploads, the upload port, the SFTP area, the uploaders, its JSON API, what can be typed at it - and its tests |
| `libs/LogServer/LogServer/Frontend/` | the web interface: TypeScript and SCSS, bundled by webpack |
| `libs/WWCP_Node/` | what every one of these programs shares |
| `libs/WWCP_Core/` | of WWCP Core only WWCP_CoreData, which WWCP_Node builds on |
| `libs/Hermod/` | the network below all of them: HTTP, TLS, SSH, SFTP and DNS |
| `libs/Norn/` | NTS and NTP, with which the node checks its clock |
| `libs/Styx/`, `libs/Urdr/` | the basics below that, and time stamps (RFC 3161) |
| `libs/MetrologicalCBOR.NET/`, `libs/COSE.NET/`, `libs/TOTP.NET/` | what Styx, WWCP_Core and Hermod need beside them: CBOR with units, signatures, one-time passwords |
| `deploy/` | the systemd unit, as `--systemd-unit` writes it, and [how to install it](deploy/INSTALL.md) |
| `docs/` | the picture this README begins with: the EV charging test environment, the log server in it |
| `.github/workflows/` | what runs on every push, and what runs at night |
| `.github/scripts/` | the start both of them make: the server asked for its web interface, its JSON API, SSH and an upload |


### Its tests

```
dotnet test LogServerCLITests/LogServerCLITests.csproj
dotnet test libs/LogServer/LogServerTests/LogServerTests.csproj
```

The store on its own - where a file is kept, the index read back to the
millisecond, filtered and ordered, an upload removed - what an SFTP upload
left unfinished taken away at the start; the upload port on its own: 64 MiB
put with a Content-Length and in chunks kept whole for far less memory than
they are large, an upload too large or too slow refused without a trace, a
certificate of its own shown while the web interface speaks plain HTTP, the
URL charging stations are told; and a log server
started on the loopback address: an uploader made over the JSON API uploads by
HTTP PUT, its uploads listed, filtered and downloaded; an upload without
credentials or by an account that is no uploader refused; an operator may read
but not make uploaders; a new password and a removed uploader shut the old
credentials out - and WWCP_Node's conformance suite asked of a log server, its
web interface among it. The web interface's own tests are run by node, in
`libs/LogServer/LogServer/Frontend`:

```
npm run typecheck
npm run typecheck:test
npm test
```

**CI** runs them on every push, beside the node's own tests, on Windows and on
Debian 13; on Debian it then starts the server and asks it: `/` must be the
embedded web interface, the JSON API must be shut to anybody not signed in,
SSH must answer, an upload without credentials must be refused - and an
uploader made over the JSON API must be able to put a file by HTTP, find it
listed and download it as it was sent. **Nightly** runs every test of every
library at the commits pinned here - but for those that ask real name and time
servers on the Internet - starts the server the same way, says which packages
have known vulnerabilities, and builds and tests once more with every library
at its newest commit, to say what advancing them would cost.


## Your participation

This software is Open Source under the **Affero GPL 3.0 license**.
We appreciate your participation in this ongoing project, and your help to
improve it and the e-mobility ICT in general. If you find bugs, want to
request a feature or send us a pull request, feel free to use the normal
GitHub features to do so. For this please read the [Contributor License Agreement](Contributor%20License%20Agreement.txt)
carefully and send us a signed copy or use a similar free and open license.
Security issues may be reported as described in [SECURITY.md](SECURITY.md).
