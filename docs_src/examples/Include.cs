using System;
using System.Collections.Generic;
using CookCC;

[CookCCOption (Position = true, Bol = true)]
public partial class Include
{
    private readonly Dictionary<string, string> _files = new () { ["b"] = "two\n@c", ["c"] = "three" };

    [Lex (@"^@(?<name>[^\r\n]+)\r?\n?")]
    private void Open ()
    {
        string name = YYGroupText ("name");
        YYPushInput (_files[name], name);
        YYSetBol (true);
    }

    [Lex ("[a-z]+")]
    private void Word () => Console.WriteLine ($"{YYInputName ?? "main"}:{YYLine}: {YYText}");

    [Lex (@"\n|.")]
    private void Skip () { }

    [Lex ("<<EOF>>")]
    private void EndOfFile ()
    {
        if (YYInputStackSize > 0)
        {
            YYPopInput ();
            YYSetBol (true);
        }
    }
}
