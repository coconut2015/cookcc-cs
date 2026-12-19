using System;
using System.IO;
using CookCC;

[CookCCOption]
public partial class OwnLexer
{
    [CookCCToken]
    private enum Token
    {
        WORD = 256,
    }

    private string[] _words = [];
    private int _next;

    private int YyLex () => _next++ < _words.Length ? (int)Token.WORD : 0;

    private object? YyValue () => _next <= _words.Length ? _words[_next - 1] : null;

    [Rule ("words", "WORD+")]
    private void Words (ASTListNode words) => Console.WriteLine ($"{words.Count} words, the last is {words[^1]}");

    // begin run
    public static void Run (OwnLexer parser, TextReader input)
    {
        parser._words = input.ReadToEnd ().Split ((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        parser.YyParse ();
    }
    // end run
}
