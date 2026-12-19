using System;
using System.Collections.Generic;
using CookCC;

[CookCCOption (Position = true)]
public partial class Include
{
    private readonly Dictionary<string, string> _files = new () { ["b"] = "two\nthree\n" };

    [Lex (@"@(?<name>[a-z]+)\n")]
    private void Open ()
    {
        string name = YyText ("name");
        YyPushInput (_files[name], name);
    }

    [Lex ("[a-z]+")]
    private void Word () => Console.WriteLine ($"{YyInputName () ?? "main"}:{YyLine ()}: {YyText ()}");

    [Lex (@"\n|.")]
    [Lex ("<<EOF>>", Token = "$")]
    private void Skip () { }

    private bool YyWrap ()
    {
        if (YyInputStackSize () == 0)
        {
            return true;
        }
        YyPopInput ();
        return false;
    }
}
