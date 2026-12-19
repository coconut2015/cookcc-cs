#!/bin/sh
# Starts a net8.0 program with each RollForward value on .NET folders that hold only some runtimes.
# usage: run.sh <work folder>
set -e
here=$(cd "$(dirname "$0")" && pwd)
: "${1:?work folder}"
net="/c/Program Files/dotnet"
for v in $(ls "$net/shared/Microsoft.NETCore.App"); do
    r="$1/only-$v"; mkdir -p "$r/host" "$r/shared/Microsoft.NETCore.App"
    cp "$net/dotnet.exe" "$r/"; cp -r "$net/host/fxr" "$r/host/"
    cp -r "$net/shared/Microsoft.NETCore.App/$v" "$r/shared/Microsoft.NETCore.App/"
done
for p in Minor Major LatestMajor; do dotnet build "$here" -v q -p:RollForward=$p --artifacts-path "$1/$p" >/dev/null & done
wait
for p in Minor Major LatestMajor; do for r in "$net" "$1"/only-*; do
    printf "%-12s %-22s " $p "$(basename "$r")"
    DOTNET_ROOT="$r" "$r/dotnet.exe" "$(cygpath -w "$1/$p/bin/RollForward/debug/RollForward.dll")" 2>&1 | head -1
done; done
