using System;
using CookCC;

[CookCCOption (Position = true)]
public partial class Comments
{
    [Lex (@"\/\*")]
    private void Start () => YYPushLexerState (COMMENT);

    [Lex (@"[^*]+|\*", State = "COMMENT")]
    private void Inside () { }

    [Lex (@"\*\/", State = "COMMENT")]
    private void End () => YYPopLexerState ();

    [Lex ("<<EOF>>", Token = "$", State = "COMMENT")]
    private void Open () => Console.WriteLine ($"line {YYLine}: the comment has no end");

    [Lex (@".|\n")]
    private void Other () => YYEcho ();

    [Lex ("<<EOF>>", Token = "$")]
    private void Finish () { }
}
