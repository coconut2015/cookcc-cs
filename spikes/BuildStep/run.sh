#!/bin/sh
# Plays builds and edits on a private copy of the spike and prints how often the tool ran in each.
# usage: run.sh <work folder> <scenario>: cli, source, race, old, vs or watch [--no-hot-reload]
set -e
here=$(cd "$(dirname "$0")/.." && pwd)
work=${1:?work folder}/${2:?scenario}$3
rm -rf "$work"
mkdir -p "$work"
cp -r "$here/Directory.Build.props" "$here/Generator" "$here/BuildStep" "$work/"
find "$work" -type d \( -name bin -o -name obj \) -prune -exec rm -rf {} +
cd "$work/BuildStep"
# servers that outlive the build would keep files of this copy open
export MSBUILDDISABLENODEREUSE=1
dotnet build Tool -v q >/dev/null
dotnet build ../Generator -v q >/dev/null
cd App
cs=Calculator.cs; out=obj/cookcc/Calculator.cookcc.cs; log=obj/cookcc/runs.log
build() { dotnet build --nologo -v q "$@" 2>&1 | grep -E "error|Build FAILED" | sort -u | cut -c1-220 || true; }
runs() { if [ -f $log ]; then wc -l < $log; rm $log; else echo 0; fi; }
t() { [ -f "$out" ] && stat -c %Y.%y "$out" || echo none; }
step() { name=$1; shift; before=$(t); "$@"; [ "$before" = "$(t)" ] && k=kept || k=written; echo "$name | runs: $(runs) | file: $k"; }

case $2 in
cli)
    step "first build" build
    step "build again" build
    sed -i 's/Integer () => 1/Integer () => 2/' $cs
    step "action body edited" build
    step "build again" build
    sed -i 's/Lex ("a")/Lex ("ab")/' $cs
    step "pattern edited (the spike's output does not show it)" build
    echo "class Other { }" > Other.cs
    step "file added" build
    rm Other.cs
    step "file removed" build
    step "symbol added" build "-p:ExtraConstants=1" "-p:DefineConstants=FOO"
    step "symbol removed" build
    rm $out
    step "generated file deleted" build
    step "design-time build" dotnet msbuild -v:q -t:Compile -p:DesignTimeBuild=true -p:SkipCompilerExecution=true -p:ProvideCommandLineArgs=true -p:TargetFramework=net11.0
    printf "design-time build, the compiler gets: "; dotnet msbuild -t:Compile -p:DesignTimeBuild=true -p:SkipCompilerExecution=true -p:ProvideCommandLineArgs=true -p:NonExistentFile=none.cs -p:TargetFramework=net11.0 -getItem:CscCommandLineArgs | grep -o '[^\\/]*cookcc.cs' | sort | uniq -c
    dotnet clean -v q >/dev/null; printf "after dotnet clean: "; ls obj/cookcc 2>/dev/null | tr '\n' ' '; echo
    step "build only net11.0" build -f net11.0
    ;;
source)
    # the generated file next to the grammar, to be checked in
    out=Calculator.cookcc.cs; log=runs.log
    step "first build" build "-p:CookCCOutputDir=$(pwd -W)/"
    step "build again" build "-p:CookCCOutputDir=$(pwd -W)/"
    dotnet clean -v q "-p:CookCCOutputDir=$(pwd -W)/" >/dev/null; [ -f $out ] && echo "dotnet clean keeps it" || echo "dotnet clean deletes it"
    ;;
race)
    for i in 1 2 3 4 5 6; do dotnet clean -v q >/dev/null; rm -rf obj/cookcc; build; printf "build $i runs: "; runs; done
    ;;
old)
    # the tool with Roslyn 4.8 in place of the one of the SDK
    p=$(cygpath -u "${NUGET_PACKAGES:-$USERPROFILE/.nuget/packages}"); mkdir ../r48
    cp $p/microsoft.codeanalysis.common/4.8.0/lib/net7.0/*.dll $p/microsoft.codeanalysis.csharp/4.8.0/lib/net7.0/*.dll ../r48/
    dotnet build --nologo -v m "-p:CookCCRoslyn=$(cd ../r48; pwd -W)" 2>&1 | grep -E "COOKCCSPIKE|spike:" | sort -u
    ;;
vs)
    m="/c/Program Files/Microsoft Visual Studio/18/Community/MSBuild/Current/Bin/amd64/MSBuild.exe"
    "$m" -nologo -restore -v:m -nr:false BuildStepApp.csproj 2>&1 | grep -vE "^ *$"
    "$m" -nologo -nr:false BuildStepApp.csproj -p:TargetFramework=net11.0 -getProperty:RoslynTargetsPath -getProperty:NetCoreRoot -getProperty:NETCoreSdkVersion -getProperty:DOTNET_HOST_PATH -getProperty:CookCCDotnet -getProperty:MSBuildRuntimeType
    ;;
watch)
    sed -i 's/TargetFrameworks>net10.0;net11.0/TargetFramework>net11.0/;s/TargetFrameworks>/TargetFramework>/' BuildStepApp.csproj
    dotnet watch --non-interactive $3 run -- loop > ../watch.log 2>&1 &
    pid=$!
    last() { echo "$1 | runs: $(runs) | app prints: $(grep "YyLex ()" ../watch.log | tail -1)"; }
    i=0; while [ $i -lt 40 ] && ! grep -q "YyLex ()" ../watch.log; do sleep 0.5; i=$((i+1)); done; sleep 3
    last started
    sed -i 's/Integer () => 1/Integer () => 3/' $cs; sleep 5; last "action body edited"
    sed -i 's/        \[Lex ("b")\]/        [Lex ("z")]\n        int Added () => 1;\n\n&/' $cs; sleep 7; last "rule added"
    winpid=$(cat /proc/$pid/winpid); taskkill //PID $winpid //T //F >/dev/null 2>&1 || true
    grep "dotnet watch" ../watch.log
    ;;
esac
