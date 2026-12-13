#!/bin/bash
#
# Start the log server with whatever was passed here, e.g.
#
#   ./run.sh --upload-port 8080
#
# --help lists the switches.
#
# Nothing is collected here any more: every assembly carries the commit it was
# built from and the banner prints them. That is also what makes --no-build
# safe now - a stale binary says so itself, instead of being described by
# hashes read from a working tree it was never built from.

set -e
cd "$(dirname "$0")"

if [ ! -f "LogServerCLI/bin/Debug/net11.0/cloud.charging.open.LogServer.dll" ]; then
    dotnet build LogServerCLI.slnx
fi

dotnet run --no-build --no-restore --project LogServerCLI -- "$@"
