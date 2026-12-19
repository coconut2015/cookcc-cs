using System;
using System.Linq;
using CookCC;

[CookCCOption]
[Ignore (Token.SPACE, Capture = new object[] { Token.COMMENT })]
public partial class Remarks
{
    [CookCCToken]
    private enum Token
    {
        NAME = 256,
        SPACE,
        COMMENT,
    }

    [Lex ("[a-z]+", Token = Token.NAME)]
    [Lex ("#.*", Token = Token.COMMENT)]
    private string Text () => YyText ();

    [Lex (@"\s+", Token = Token.SPACE)]
    [Lex (";", Token = ';')]
    [Lex ("<<EOF>>", Token = "$")]
    private void Symbol () { }

    [Lex (".")]
    private void Unknown () => Console.WriteLine ($"unknown: {YyText ()}");

    [Rule ("file", "name*")]
    private void File () { }

    [Rule ("name", "NAME ';'")]
    private void Name (string name)
    {
        string comments = string.Join (", ", GetCapturedTerminals (1).Select (c => c.Value));
        Console.WriteLine ($"{name}: {comments}");
    }
}
