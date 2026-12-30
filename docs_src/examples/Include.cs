using System;
using System.Collections.Generic;
using CookCC;

[CookCCOption (Position = true, Bol = true)]
public partial class Include
{
    private readonly Dictionary<string, string> _files = new () { ["b"] = "two\nthree", ["c"] = "four\n" };

    [Lex (@"^@(?<name>[a-z]+)\r?\n")]
    private void Open ()
    {
        string name = YyText ("name");
        YyPushInput (_files[name], name);
        SetBol (true);
    }

    [Lex ("[a-z]+")]
    private void Word () => Console.WriteLine ($"{YyInputName () ?? "main"}:{YyLine ()}: {YyText ()}");

    [Lex (@"\n|.")]
    private void Skip () { }

    [Lex ("<<EOF>>")]
    private void EndOfFile ()
    {
        if (YyInputStackSize () > 0)
        {
            YyPopInput ();
            SetBol (true);
        }
    }
}
