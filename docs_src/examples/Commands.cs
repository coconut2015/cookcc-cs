using System;
using System.IO;
using CookCC;

[CookCCOption]
public partial class Commands
{
    [CookCCToken]
    private enum Token
    {
        NUMBER,
        EXIT,
    }

    [Lex ("[0-9]+", Token = Token.NUMBER)]
    private long Number () => long.Parse (YyText ());

    [Lex ("exit", Token = Token.EXIT)]
    [Lex (@"\n", Token = '\n')]
    private void Symbol () { }

    [Lex (".")]
    [Lex ("<<EOF>>", Token = "$")]
    private void Skip () { }

    [Rule ("commands", "command*")]
    private void All () { }

    [Rule ("command", "NUMBER '\\n'")]
    private void Print (long value) => Console.WriteLine (value);

    // begin int
    [Rule ("command", "EXIT NUMBER '\\n'", Args = new[] { 2 })]
    private int Exit (long code) => (int)code;
    // end int

    // begin run
    public static void Run (Commands parser, TextReader input)
    {
        parser.SetInput (input);
        Console.WriteLine ($"the parse returned {parser.YyParse ()}");
    }
    // end run
}
