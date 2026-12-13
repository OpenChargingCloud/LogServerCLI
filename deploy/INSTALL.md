# Installing LogServerCLI as a systemd service

This is the way from a clone of this repository to a log server that starts
with the machine, takes uploads from charging stations, and is administered
over SSH. What the service does differently from a start in a terminal is in
the [README](../README.md#as-a-systemd-service) and, for every node, in
[WWCP_Node's](../libs/WWCP_Node/README.md#running-under-systemd).

The commands on the server are run as a user who may use `sudo`. `server` is
your server's name, `you` your account on it.


## 1. What it needs

**On the machine it is built on** - Windows, Linux or macOS: git, the .NET 11
SDK and Node 22 or newer, as in the README under
[Building and running it](../README.md#building-and-running-it).

**On the server**: Linux with systemd 245 or newer - Debian 11, Ubuntu 20.04,
RHEL 9 and everything after them - on x64 or arm64. An older systemd starts
the service as well, but leaves out the lines of the hardening it does not
know yet, and says so in the journal. No .NET: the program is published
self-contained and brings its runtime along - but not ICU, which .NET takes
from the system, and which a minimal installation may lack:

```
sudo apt install libicu76
```

on Debian 13 - the number is the system's own, `apt-cache search '^libicu[0-9]+$'`
says it: `libicu72` on Debian 12, `libicu74` on Ubuntu 24.04 - or
`sudo dnf install libicu` on RHEL. Without it the program ends at once with
"Couldn't find a valid ICU package installed on the system".


## 2. Building it

```
git clone --recurse-submodules https://github.com/OpenChargingCloud/LogServerCLI.git
cd LogServerCLI
dotnet publish LogServerCLI --configuration Release --runtime linux-x64 --self-contained --output publish/linux-x64
```

For an arm64 server - a Raspberry Pi 4 or 5 with a 64-bit system, an Ampere
or Graviton machine - `linux-arm64` instead, both times. The build runs
`npm ci` and `npm run build` for the web interface and embeds it into the
program; `publish/linux-x64` is about 110 MB.


## 3. Copying it to the server

```
scp -r publish/linux-x64 you@server:/tmp/logservercli
```

and on the server:

```
sudo mkdir -p /opt/logservercli
sudo cp -r /tmp/logservercli/. /opt/logservercli/
sudo chmod +x /opt/logservercli/cloud.charging.open.LogServer
rm -r /tmp/logservercli
```

`chmod +x` is for a copy from Windows, which does not keep that the program
may be run. `/opt/logservercli` stays root's, and read-only to the service.


## 4. Your SSH key

The service has no prompt at its console: its command line is served over SSH
alone. Bring the public key you will sign in with, so that none is made up for
you:

```
sudo mkdir -p /etc/logservercli
sudo cp ~/.ssh/id_ed25519.pub /etc/logservercli/you.pub
```

Where your key is on your own computer rather than on the server, copy it
over first: `scp ~/.ssh/id_ed25519.pub you@server:` - on Windows
`scp $env:USERPROFILE\.ssh\id_ed25519.pub you@server:`.


## 5. The unit

```
sudo /opt/logservercli/cloud.charging.open.LogServer --systemd-unit --authorize-ssh-key root=/etc/logservercli/you.pub | sudo tee /etc/systemd/system/logservercli.service
```

`--systemd-unit` writes the unit and starts nothing. Every other switch on
this line is put on its `ExecStart=` - the [variants](#8-variants) below add
theirs here. [`logservercli.service`](logservercli.service) beside this file
is what it writes without any.

`sudo tee` rather than `>`: a `>` after `sudo` is opened by your own shell,
which may not write to `/etc/systemd/system`.


## 6. Starting it

```
sudo systemctl daemon-reload
sudo systemctl enable --now logservercli
systemctl status logservercli
```

`active (running)` and a status line that says where it listens, once it
does. Its log:

```
journalctl -u logservercli -f
journalctl -u logservercli -p warning
```

A start that fails because of the command line, the configuration or a port
somebody else holds ends with exit code 1 or 2 and is not restarted: the
reason is in the journal. A crash is restarted after five seconds.


## 7. The first sign-in

At the first start the log server makes the account `root` with a password,
which is not written to the journal. Read it once and delete the file:

```
sudo cat /var/lib/logservercli/first-start.txt
sudo rm /var/lib/logservercli/first-start.txt
```

**The command line**, on the server itself:

```
ssh -p 22363 root@127.0.0.1
```

or from your own computer, through the server's own SSH:

```
ssh -J you@server -p 22363 root@127.0.0.1
```

**The web interface** listens on 127.0.0.1 only. From your own computer,
through an SSH tunnel:

```
ssh -L 2363:127.0.0.1:2363 you@server
```

and then http://127.0.0.1:2363/ in your browser, with `root` and the
password.

**An uploader per charging station**, at the prompt or on the
**Uploaders** page:

```
uploaders add CS001 The charger in the yard
```

answers with its password, shown this once. The URL a charging station
uploads to is shown by the web interface and said by `logServer` at the
prompt; the README tells what a station sends there under
[Uploading by HTTP PUT](../README.md#uploading-by-http-put).

**The firewall** - where the server has one - lets the charging stations in to
the upload port, and nothing else:

```
sudo ufw allow 8363/tcp
```

or `sudo firewall-cmd --permanent --add-port=8363/tcp` and
`sudo firewall-cmd --reload` with firewalld.


## 8. Variants

Each of these changes the line of step 5. Write the unit again with it and
then:

```
sudo systemctl daemon-reload
sudo systemctl restart logservercli
```

### Uploads over HTTPS on port 443

```
sudo /opt/logservercli/cloud.charging.open.LogServer --systemd-unit --authorize-ssh-key root=/etc/logservercli/you.pub --upload-port 443 --upload-https-cert /var/lib/logservercli/tls/fullchain.pem --upload-https-key /var/lib/logservercli/tls/privkey.pem --upload-url https://logs.example.org/ | sudo tee /etc/systemd/system/logservercli.service
```

A port below 1024 gives the unit `CAP_NET_BIND_SERVICE`, and that alone;
with [socket activation](#socket-activation) the port is systemd's and the
service needs none. The
service does not run as root, and certbot's `privkey.pem` is root's alone, so
the service keeps a copy of its own in its state directory. A deploy hook of
certbot makes it at every renewal,
`/etc/letsencrypt/renewal-hooks/deploy/logservercli`:

```
#!/bin/sh
set -e
live=/etc/letsencrypt/live/logs.example.org
tls=/var/lib/private/logservercli/tls
owner=$(stat -c %u /var/lib/private/logservercli)
install -d -m 0700 -o "$owner" "$tls"
install -m 0600 -o "$owner" "$live/fullchain.pem" "$live/privkey.pem" "$tls/"
```

`sudo chmod +x` it, and run it once before the service is started with it.
The log server reads the files again when they change, without a restart.
`/var/lib/logservercli` is a link to `/var/lib/private/logservercli`: the
directory of a service with a user made up for it (`DynamicUser=yes`).

### Uploads over SFTP from outside

SFTP is on the SSH server, which listens where the web interface does: on
127.0.0.1. `--any` opens both to every address - and the web interface then
belongs behind TLS, which `--https` and the certificate store, or
`--https-cert` and `--https-key` as above, give it:

```
sudo /opt/logservercli/cloud.charging.open.LogServer --systemd-unit --authorize-ssh-key root=/etc/logservercli/you.pub --any --https-cert /var/lib/logservercli/tls/fullchain.pem --https-key /var/lib/logservercli/tls/privkey.pem | sudo tee /etc/systemd/system/logservercli.service
```

and `sudo ufw allow 22363/tcp` for SFTP - and `2363/tcp` only where the web
interface is to be reached without a tunnel.

### The uploads on a disk of their own

By default the uploads are in `/var/lib/logservercli/uploads`. Elsewhere:

```
sudo /opt/logservercli/cloud.charging.open.LogServer --systemd-unit --authorize-ssh-key root=/etc/logservercli/you.pub --uploads /srv/logs | sudo tee /etc/systemd/system/logservercli.service
```

The unit makes `/srv/logs` writable (`ReadWritePaths=`), which
`ProtectSystem=strict` would otherwise keep read-only. The directory has to
be there, and be the service's, before it starts with it - after a first
start without it, which made the user:

```
sudo mkdir -p /srv/logs
sudo chown $(sudo stat -c %u /var/lib/private/logservercli) /srv/logs
sudo chmod 0700 /srv/logs
```

What is in `/var/lib/logservercli/uploads` already stays there: move it over
with the service stopped, `chown -R` as above.

### Socket activation

systemd holds the ports itself and hands them over at the start - the web
interface's, SSH's and the upload port - as in
[WWCP_Node's README](../libs/WWCP_Node/README.md#socket-activation). They are
open before the log server is and stay open while it restarts: a charging
station that uploads meanwhile waits rather than being refused. A port below
1024 needs no capability this way. `--systemd-socket` writes the `.socket`
unit, with the same switches as the service:

```
sudo systemctl stop logservercli
sudo /opt/logservercli/cloud.charging.open.LogServer --systemd-socket --upload-port 443 | sudo tee /etc/systemd/system/logservercli.socket
sudo /opt/logservercli/cloud.charging.open.LogServer --systemd-unit --authorize-ssh-key root=/etc/logservercli/you.pub --upload-port 443 | sudo tee /etc/systemd/system/logservercli.service
sudo systemctl daemon-reload
sudo systemctl enable --now logservercli.socket
sudo systemctl start logservercli
```

The service is stopped first: as long as it holds the ports itself, systemd
cannot have them for the socket. `systemctl status logservercli.socket` then
lists the ports under `Listen:`.

The journal then says `The upload port accepts on the socket systemd handed
over`. A port the configuration file says instead of the command line is not
in the `.socket` unit: add a `ListenStream=` for it by hand.

### A watchdog

`# WatchdogSec=30s` in the unit, without its `#`, restarts the service when
it stops answering for half a minute.


## 9. Its files

| | |
|---|---|
| `/opt/logservercli/` | the program, root's |
| `/etc/systemd/system/logservercli.service` | the unit |
| `/etc/logservercli/` | your SSH key |
| `/var/lib/logservercli/` | everything it keeps: `configuration.json`, the accounts, the certificate store, the SSH host key, and the uploads with their `uploads.jsonl` |
| `/var/log/logservercli/` | its log files, one per UTC day |
| `/etc/logrotate.d/logservercli` | optional log rotation ([`logservercli.logrotate`](logservercli.logrotate)) |

To rotate and compress old log files automatically:

```
sudo cp deploy/logservercli.logrotate /etc/logrotate.d/logservercli
```

The configuration file is the one the README describes under
[The configuration](../README.md#the-configuration); most of it is also changed
on the web interface. `sudo systemctl reload logservercli` restarts nothing: it
opens the log file anew (for logrotate), reads the certificate store again, and
reloads live runtime settings of the `logServer` section (quotas, retention,
rate limits, `publicURL`, `anonymousHTTP`, `clientCertificates`). Changing a
port, listen address or storage directory takes `sudo systemctl restart logservercli`.

**A backup** is `/var/lib/private/logservercli`, best with the service
stopped. Its SSH host key is the log server's identity: a server put back
without it is taken for an impostor by every SSH client that knew it.


## 10. Updating it

Build again (step 2), copy again (step 3), and:

```
sudo systemctl restart logservercli
```

Everything it keeps stays where it is. The unit stays as it is too; write it
again (step 5) where the new version's README says that it changed.


## 11. Removing it

```
sudo systemctl disable --now logservercli
sudo rm /etc/systemd/system/logservercli.service
sudo systemctl daemon-reload
sudo rm -r /opt/logservercli /etc/logservercli
```

That leaves what it kept - the uploads among it - and its logs. Those too,
after a backup:

```
sudo rm -r /var/lib/private/logservercli /var/log/logservercli
```
