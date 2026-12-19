#!/bin/sh
# Builds for each runtime, then measures: one process at a time, three times each.
# .NET 8 comes as a runtime package from NuGet (self-contained), so it does not have to be installed.
# usage: run.sh <work folder>
set -e
here=$(cd "$(dirname "$0")" && pwd)
: "${1:?work folder}"
python "$here/tables.py" "$here/Tables.cs"
for t in net8.0 net10.0 net11.0; do
    [ $t = net8.0 ] && self=true || self=false
    dotnet publish "$here" -c Release -f $t -r win-x64 --self-contained $self --artifacts-path "$1/build-$t" -o "$1/$t" -v q &
done
wait
for i in 1 2 3; do for t in net8.0 net10.0 net11.0; do "$1/$t/Bench.exe"; done; done
echo "first use of the tables in a new process: microseconds, bytes allocated"
for t in net8.0 net10.0 net11.0; do for k in spans arrays; do
    printf "$t $k: "; for i in 1 2 3 4 5 6 7 8 9; do "$1/$t/Bench.exe" start $k; done | sort -n | awk '{t[NR]=$1; b=$2} END {print "median " t[5] " range " t[1] "-" t[NR] " bytes " b}'
done; done
