#!/bin/bash
#
# Pull this repository, sync its submodules to the commits pinned here, and
# build the solution.
#
# Pass --tips to move every submodule to its remote master branch instead
# (for local integration checks; leaves the working tree dirty).

set -euo pipefail

cd "$(dirname "$0")"

git pull --ff-only
git submodule update --init --recursive

if [[ "${1:-}" == "--tips" ]]; then
    git submodule foreach git checkout master
    git submodule foreach git pull --ff-only
fi

dotnet build LogServerCLI.slnx
