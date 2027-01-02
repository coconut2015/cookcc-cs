using System;
using CookCC;

[CookCCOption]
public partial class KeyValue
{
    [Lex (@"(?<key>[a-z]+)=(?<value>[0-9]+)\n")]
    private void Pair () => Console.WriteLine ($"{YYGroupText ("key")} is {YYGroupText ("value")}");

    [Lex (@".*\n|.+")]
    private void Wrong () => Console.WriteLine ("wrong line: " + YYText.TrimEnd ());

    [Lex ("<<EOF>>", Token = "$")]
    private void End () { }
}
