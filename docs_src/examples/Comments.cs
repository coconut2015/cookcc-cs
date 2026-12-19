using System;
using CookCC;

[CookCCOption (Position = true)]
public partial class Comments
{
    [Lex (@"\/\*")]
    private void Start () => YyPushLexerState (COMMENT);

    [Lex (@"[^*]+|\*", State = "COMMENT")]
    private void Inside () { }

    [Lex (@"\*\/", State = "COMMENT")]
    private void End () => YyPopLexerState ();

    [Lex ("<<EOF>>", Token = "$", State = "COMMENT")]
    private void Open () => Console.WriteLine ($"line {YyLine ()}: the comment has no end");

    [Lex (@".|\n")]
    private void Other () => Echo ();

    [Lex ("<<EOF>>", Token = "$")]
    private void Finish () { }
}
