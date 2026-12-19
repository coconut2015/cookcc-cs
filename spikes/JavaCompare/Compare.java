// Times the lexers that run.sh makes from CookCC's fastwc test, as App/Program.cs does for C#.
import java.io.*;
import java.nio.file.*;
import java.util.*;

public class Compare
{
	public static void main (String[] args) throws Exception
	{
		String text = new String (Files.readAllBytes (Paths.get (args[0])), "UTF-8");
		PrintStream console = System.out;
		System.setOut (new PrintStream (new OutputStream () { public void write (int b) {} }));
		double[][] times = new double[4][15];
		for (int round = -10; round < 15; ++round)
		{
			for (int i = 0; i < 4; ++i)
			{
				long start = System.nanoTime ();
				switch (i)
				{
					case 0: { Wc1Compressed l = new Wc1Compressed (); l.setInput (new StringReader (text)); l.yyLex (); break; }
					case 1: { Wc1Ecs l = new Wc1Ecs (); l.setInput (new StringReader (text)); l.yyLex (); break; }
					case 2: { Wc3Compressed l = new Wc3Compressed (); l.setInput (new StringReader (text)); l.yyLex (); break; }
					case 3: { Wc3Ecs l = new Wc3Ecs (); l.setInput (new StringReader (text)); l.yyLex (); break; }
				}
				if (round >= 0)
				{
					times[i][round] = (double)(System.nanoTime () - start) / text.length ();
				}
			}
		}
		StringBuilder line = new StringBuilder ("Java ");
		for (double[] t : times)
		{
			Arrays.sort (t);
			line.append (String.format ("  %.2f", t[7]));
		}
		console.println (line);
	}
}
