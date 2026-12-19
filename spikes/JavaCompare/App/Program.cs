// Times the lexers of CookCC's fastwc test, whose C# code run.sh copies here under four names.
using System.Diagnostics;

string text = File.ReadAllText (args[0]);
TextWriter console = Console.Out;
Action[] lexers =
[
    () => { Wc1Compressed l = new (); l.SetInput (new StringReader (text)); l.YyLex (); },
    () => { Wc1Ecs l = new (); l.SetInput (new StringReader (text)); l.YyLex (); },
    () => { Wc3Compressed l = new (); l.SetInput (new StringReader (text)); l.YyLex (); },
    () => { Wc3Ecs l = new (); l.SetInput (new StringReader (text)); l.YyLex (); },
];
double[][] times = lexers.Select (_ => new double[15]).ToArray ();
Console.SetOut (TextWriter.Null);
for (int round = -10; round < 15; ++round)
{
    for (int i = 0; i < lexers.Length; ++i)
    {
        long start = Stopwatch.GetTimestamp ();
        lexers[i] ();
        if (round >= 0)
        {
            times[i][round] = Stopwatch.GetElapsedTime (start).TotalNanoseconds / text.Length;
        }
    }
}
console.WriteLine ("C#   " + string.Join ("  ", times.Select (t => t.Order ().ElementAt (7).ToString ("0.00"))));
