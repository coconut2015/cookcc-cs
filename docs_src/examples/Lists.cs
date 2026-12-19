using System;
using System.Linq;
using CookCC;

[CookCCOption]
public partial class Lists
{
    [CookCCToken]
    private enum Token
    {
        NUMBER,
        NAME,
    }

    [Lex ("[0-9]+", Token = Token.NUMBER)]
    private long Number () => long.Parse (YyText ());

    [Lex ("[a-z]+", Token = Token.NAME)]
    private string Name () => YyText ();

    [Lex ("=", Token = '=')]
    [Lex (",", Token = ',')]
    [Lex (";", Token = ';')]
    private void Symbol () { }

    [Lex (@"\s+")]
    [Lex ("<<EOF>>", Token = "$")]
    private void Skip () { }

    [Lex (".")]
    private void Unknown () => Console.WriteLine ($"unknown: {YyText ()}");

    [Rule ("file", "statement*")]
    private void File (ASTListNode statements) => Console.WriteLine ($"{statements.Count} statements");

    // begin statement
    [Rule ("statement", "(NAME '=')? list ';'")]
    private string Statement (ASTNode? name, long[] values)
    {
        string result = $"{name?.Get<string> (0) ?? "nothing"} = {string.Join (" ", values)}";
        Console.WriteLine (result);
        return result;
    }

    [Rule ("list", "NUMBER (',' NUMBER)*")]
    private long[] List (long first, ASTListNode rest)
    {
        // the values of all groups: that of ',', which is null, and that of NUMBER, again and again
        return [first, .. rest.OfType<long> ()];
    }
    // end statement
}
