#!/bin/sh
# Compares the generated C# lexers with CookCC's Java lexers for Unicode, on the same patterns and text.
# First: dotnet pack src/CookCC.Package -c Release -o local/packages
# usage: run.sh <folder of cookcc> <work folder>; JAVAC names the java compiler, and COOKCC_JAR the jar
# prints ns per character: wc1 compressed, wc1 ecs, wc3 compressed, wc3 ecs
set -e
here=$(cd "$(dirname "$0")" && pwd)
root=$(cd "$here/../.." && pwd)
test=${1:?cookcc}/tests/java/lexer/fastwc
work=${2:?work folder}
export COOKCC_JAR="${COOKCC_JAR:-$root/local/cookcc.jar}"
rm -rf "$work"
mkdir -p "$work"
cp -r "$here/App" "$here/Compare.java" "$root/examples/nuget.config" "$work/"
cp "$test/test.input" "$work/"
cd "$work"
sed -i "s|\.\./local|$(cygpath -m "$root" 2>/dev/null || echo "$root")/local|" nuget.config
for n in 1 3; do
    for t in Compressed Ecs; do
        table=$(echo $t | tr CE ce)
        sed "s/<cookcc>/<cookcc unicode=\"true\">/; s/<lexer>/<lexer table=\"$table\">/" "$test/wc$n.xcc" > Wc$n$t.xcc
        java -jar "$COOKCC_JAR" -lang java -class Wc$n$t Wc$n$t.xcc >cookcc.log 2>&1 || { cat cookcc.log; exit 1; }
        sed "s/class Lexer/class Wc$n$t/; s/\[CookCCOption\]/[CookCCOption (LexerTable = \"$table\")]/" \
            "$root/tests/Unit/Lexers/fastwc/wc$n.cs.txt" > App/Wc$n$t.cs
    done
done
${JAVAC:-javac} -nowarn -encoding UTF-8 *.java
dotnet build App -c Release -v q --nologo
for i in 1 2 3; do
    java -cp . Compare test.input
    dotnet App/bin/Release/net11.0/App.dll test.input
done
