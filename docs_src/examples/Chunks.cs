using System;
using System.Collections.Generic;
using CookCC;

[CookCCOption]
public partial class Chunks
{
    private readonly Queue<string> _next = new (["cd e", "", "f\n"]);

    [Lex ("[a-z]+")]
    private void Word () => Console.WriteLine (YyText ());

    [Lex (@"\n|.")]
    [Lex ("<<EOF>>", Token = "$")]
    private void Skip () { }

    private bool YyWrap ()
    {
        if (_next.Count == 0)
        {
            return true;
        }
        SetInput (_next.Dequeue ());
        return false;
    }
}
