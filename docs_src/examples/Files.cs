using System;
using System.Collections.Generic;
using CookCC;

[CookCCOption (Bol = true)]
public partial class Files
{
    private readonly Queue<string> _next = new (["cd", "# ef"]);

    [Lex ("^#")]
    private void Heading () => Console.WriteLine ("heading");

    [Lex ("[a-z]+")]
    private void Word () => Console.WriteLine (YYText);

    [Lex (@"\n|.")]
    private void Skip () { }

    [Lex ("<<EOF>>")]
    private void EndOfFile ()
    {
        if (_next.Count > 0)
        {
            YYSetInput (_next.Dequeue ());
            YYSetBol (true);
        }
    }
}
