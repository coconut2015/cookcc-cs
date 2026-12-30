#!/bin/bash
# Writes the lexers and parsers of GPLEX, GPPG and ANTLR again, after a change of their grammars in Main.
# They are checked in, so that a build of the benchmarks needs neither these tools nor Java 11.
# usage: generate.sh <folder with Gplex.dll> <folder with Gppg.dll> <antlr-4.13.1-complete.jar>; JAVA names a java of 11 or newer
#   the first two are tools/net8.0 in the packages YaccLexTools.Gplex 1.2.3.1 and YaccLexTools.Gppg 1.5.3.1
set -e
gplex=$(realpath "${1:?folder of GPLEX}")/Gplex.dll
gppg=$(realpath "${2:?folder of GPPG}")/Gppg.dll
antlr=$(realpath "${3:?ANTLR jar}")
if command -v cygpath >/dev/null
then
    gplex=$(cygpath -m "$gplex")
    gppg=$(cygpath -m "$gppg")
    antlr=$(cygpath -m "$antlr")
fi
export DOTNET_ROLL_FORWARD=Major
cd "$(dirname "$0")/Main/Gplex"
for name in Calc Json
do
    dotnet "$gppg" -no-lines -gplex "-out:${name}Parser.cs" $name.y
done
for name in Calc Json JsonTokens
do
    dotnet "$gplex" "-out:${name}Scanner.cs" $name.lex
done
# the time of day would make every run a change
sed -i -E '/^\/\/ +DateTime:/d; s/^(\/\/ .*[Ii]nput file <[^ ]+) - .*>/\1>/' ./*.cs
rm -f ./*.lst
cd ../Antlr
for name in Calc Json
do
    "${JAVA:-java}" -jar "$antlr" -Dlanguage=CSharp -package Benchmarks.Antlr$name -no-listener -no-visitor $name.g4
done
rm -f ./*.interp ./*.tokens
