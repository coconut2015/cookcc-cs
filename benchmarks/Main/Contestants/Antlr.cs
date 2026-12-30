/*
 * Copyright (c) 2026, Heng Yuan
 *
 * Licensed under the Apache License, Version 2.0 (the "License");
 * you may not use this file except in compliance with the License.
 * You may obtain a copy of the License at
 *
 *     http://www.apache.org/licenses/LICENSE-2.0
 *
 * Unless required by applicable law or agreed to in writing, software
 * distributed under the License is distributed on an "AS IS" BASIS,
 * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
 * See the License for the specific language governing permissions and
 * limitations under the License.
 */
using System;
using System.IO;
using Antlr4.Runtime;

namespace Benchmarks.Contestants;

/// <summary>ANTLR: the grammars and the generated code are in the folder Antlr. The actions are in the grammar as with the
/// other tools, so it needs no parse tree.</summary>
public static class Antlr
{
    public static double Calc (string text)
    {
        AntlrCalc.CalcLexer lexer = new AntlrCalc.CalcLexer (CharStreams.fromString (text));
        AntlrCalc.CalcParser parser = new AntlrCalc.CalcParser (new CommonTokenStream (lexer)) { BuildParseTree = false };
        Throw.In (lexer, parser);
        parser.program ();
        return parser.Sum;
    }

    public static object? Json (string text)
    {
        AntlrJson.JsonLexer lexer = new AntlrJson.JsonLexer (CharStreams.fromString (text));
        AntlrJson.JsonParser parser = new AntlrJson.JsonParser (new CommonTokenStream (lexer)) { BuildParseTree = false };
        Throw.In (lexer, parser);
        return parser.json ().v;
    }

    public static int Tokens (string text)
    {
        AntlrJson.JsonLexer lexer = new AntlrJson.JsonLexer (CharStreams.fromString (text));
        lexer.RemoveErrorListeners ();
        lexer.AddErrorListener (new Throw ());
        int count = 0;
        while (lexer.NextToken ().Type != TokenConstants.EOF)
        {
            ++count;
        }
        return count;
    }

    private sealed class Throw : IAntlrErrorListener<int>, IAntlrErrorListener<IToken>
    {
        public static void In (Lexer lexer, Parser parser)
        {
            Throw listener = new Throw ();
            lexer.RemoveErrorListeners ();
            lexer.AddErrorListener (listener);
            parser.RemoveErrorListeners ();
            parser.AddErrorListener (listener);
        }

        public void SyntaxError (TextWriter output, IRecognizer recognizer, int offendingSymbol, int line,
            int charPositionInLine, string msg, RecognitionException e) => throw new FormatException (msg);

        public void SyntaxError (TextWriter output, IRecognizer recognizer, IToken offendingSymbol, int line,
            int charPositionInLine, string msg, RecognitionException e) => throw new FormatException (msg);
    }
}
