# CookCC for C#

Write lexers and LALR(1) parsers for C# the way [CookCC](https://github.com/coconut2015/cookcc) does for Java: patterns
and grammar rules are attributes on the methods that act on them, so the grammar is ordinary C# code.

A source generator adds the API, such as `YyText ()`, as you type. When the project is built, the package runs CookCC to
compute the tables and writes the lexer and the parser. The built program needs neither CookCC nor Java.

To build, you need the .NET SDK 8 or newer, Java 8 or newer, and a CookCC jar, whose path is in the environment variable
`COOKCC_JAR` or the property `CookCCJar` of the project.

See <https://github.com/coconut2015/cookcc-cs> for a quick start, the attributes and an example.
