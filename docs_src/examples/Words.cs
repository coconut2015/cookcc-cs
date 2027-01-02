using System;
using CookCC;

[CookCCOption]
public partial class Words
{
    [CookCCToken]
    private enum Token
    {
        Word = 256,
        Number,
    }

    [Lex ("[0-9]+", Token = Token.Number)]
    private long Number () => long.Parse (YYText);

    [Lex ("[A-Za-z]+", Token = Token.Word)]
    private string Word () => YYText;

    [Lex (@"\s+")]
    [Lex ("<<EOF>>", Token = "$")]
    private void Skip () { }

    [Lex (".")]
    private void Unknown () => Console.WriteLine ($"unknown: {YYText}");

    public void PrintAll ()
    {
        int token;
        while ((token = YYLex ()) != 0)
        {
            Console.WriteLine ($"{(Token)token}: {YYValue}");
        }
    }

    // begin run
    public static void Run (Words words, System.IO.TextReader input)
    {
        words.YYSetInput (input);
        words.PrintAll ();
    }
    // end run
}
