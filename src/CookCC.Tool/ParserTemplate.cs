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
namespace CookCC.Tool;

/// <summary>
/// The part of a parser that needs the tables, after the Java template of CookCC. <see cref="Grammar.ApiWriter"/> has the
/// other part, and its <c>Select</c> takes the lines for the features of a parser.
/// </summary>
internal static class ParserTemplate
{
    public const string Text = """
        public partial int YyParse ()
        {
            if (_yyParseEnded)
            {
                throw new global::System.InvalidOperationException ("The parse has ended. Call Reset () before another one.");
            }
            if (_yyStackSize == 0)
            {
                YySymbol bottom = default;
                %if position
                YyFindEnd ();
                bottom.Start = _yyEnd.Copy ();
                bottom.End = bottom.Start;
                %end
                YyPush (ref _yyStack, ref _yyStackSize, bottom);
            }
            %if capture
            global::System.Collections.Generic.List<(int Token, object? Value)>? captured = null;
            %end
            while (true)
            {
                if (_yyLookaheadCount == 0)
                {
                    YySymbol next = default;
                    _yyValue = default;
                    next.Token = YyLex ();
                    %if parseronly
                    _yyValue.SetObject (YyValue ());
                    %end
                    %if ignore
                    int kind = YyTables.Column (next.Token);
                    if (kind == 3)
                    {
                        continue;
                    }
                    %end
                    %if capture
                    if (kind == 4)
                    {
                        (captured ??= []).Add ((next.Token, _yyValue.Get ()));
                        continue;
                    }
                    next.Captured = captured;
                    captured = null;
                    %end
                    next.Value = _yyValue;
                    %if position
                    YyFindEnd ();
                    next.Start = _yyStart.Copy ();
                    next.End = _yyEnd.Copy ();
                    %end
                    YyPush (ref _yyLookaheads, ref _yyLookaheadCount, next);
                    _yyErrorPrinted = false;
                }

                ref YySymbol lookahead = ref _yyLookaheads[_yyLookaheadCount - 1];
                int column = YyTables.Column (lookahead.Token);
                int state = YyTables.Action (_yyStack[_yyStackSize - 1].State, column);
                if (state > 0)
                {
                    // shift
                    lookahead.State = state;
                    YyPush (ref _yyStack, ref _yyStackSize, lookahead);
                    YyPopLookahead ();
                    continue;
                }
                if (state == 0)
                {
                    if (!_yyInError)
                    {
                        YySymbol error = default;
                        error.Token = 1;
                        %if position
                        // it covers nothing yet
                        error.Start = lookahead.Start;
                        error.End = lookahead.Start;
                        %end
                        if (YyParseError (lookahead.Token))
                        {
                            return YyEndParse (1);
                        }
                        YyPush (ref _yyLookaheads, ref _yyLookaheadCount, error);
                        _yyInError = true;
                    }
                    else if (column == 1)
                    {
                        // look for a state that takes the error token
                        if (_yyStackSize == 1)
                        {
                            return YyEndParse (1);
                        }
                        %if position
                        YyCover (ref lookahead, _yyStack[_yyStackSize - 1], true);
                        %end
                        _yyStack[--_yyStackSize] = default;
                    }
                    else
                    {
                        // skip the token, unless it is the end of the input
                        if (column == 0)
                        {
                            return YyEndParse (1);
                        }
                        %if position
                        if (_yyStack[_yyStackSize - 1].Token == 1)
                        {
                            YyCover (ref _yyStack[_yyStackSize - 1], lookahead, false);
                        }
                        %end
                        YyPopLookahead ();
                    }
                    continue;
                }

                // reduce
                _yyInError = false;
                int rule = -state;
                if (rule == 1)
                {
                    return YyEndParse (0);
                }
                _yyRuleBase = _yyStackSize - YyTables.ParserLengths[rule] - 1;
                YySymbol reduced = default;
                reduced.Token = state;
                reduced.State = YyTables.Goto (_yyStack[_yyRuleBase].State, rule);
                %if position
                YyFindRule ();
                reduced.Start = _yyRuleStart;
                reduced.End = _yyRuleEnd;
                %end
                _yyValue = default;
                if (YyReduce (rule) is int result)
                {
                    return YyEndParse (result);
                }
                reduced.Value = _yyValue;
                // cleared, so that the stack does not keep the values alive
                global::System.Array.Clear (_yyStack, _yyRuleBase + 1, _yyStackSize - _yyRuleBase - 1);
                _yyStackSize = _yyRuleBase + 1;
                YyPush (ref _yyStack, ref _yyStackSize, reduced);
            }
        }

        protected partial object? YyGetValue (int arg)
        {
            return YyArgument (arg).Value.Get ();
        }

        protected partial void YySetValue (object? value)
        {
            _yyValue.SetObject (value);
        }

        protected partial string GetSymbolName (int symbol)
        {
            switch (symbol)
            {
                case 0:
                    return "$";
                case 1:
                    return "error";
                case '\n':
                    return "'\\n'";
                case '\r':
                    return "'\\r'";
                case '\t':
                    return "'\\t'";
                case '\\':
                    return "'\\\\'";
                case > 1 and < ' ':
                case >= 127 and < 256:
                    return "'\\x" + symbol.ToString ("x") + "'";
                case >= ' ' and < 127:
                    return "'" + (char)symbol + "'";
                default:
                    return YyTables.TokenName (symbol) ?? "token " + symbol;
            }
        }

        protected partial string YyGetTokenName (int token)
        {
            return token == 0 ? "end of input" : YyTables.ReadableName (token) ?? GetSymbolName (token);
        }

        protected partial bool IsUnhandledTerminal (int token)
        {
            return YyTables.Column (token) == 2;
        }

        protected partial int[] YyGetExpectedTokens ()
        {
            global::System.Collections.Generic.List<int> tokens = [];
            if (_yyStackSize > 0)
            {
                foreach (int token in YyTables.ParserTokens)
                {
                    if (YyIsExpected (YyTables.Column (token)))
                    {
                        tokens.Add (token);
                    }
                }
            }
            return tokens.ToArray ();
        }

        private partial bool YyIsExpected (int column)
        {
            int size = _yyStackSize;
            int[] states = new int[size + 16];
            for (int i = 0; i < size; ++i)
            {
                states[i] = _yyStack[i].State;
            }
            // the limit is for ambiguous grammars that can reduce for ever
            for (int steps = size + 10000; steps > 0; --steps)
            {
                int state = YyTables.Action (states[size - 1], column);
                if (state >= 0)
                {
                    return state > 0;
                }
                if (state == -1)
                {
                    return column == 0;
                }
                size -= YyTables.ParserLengths[-state];
                if (size == states.Length)
                {
                    global::System.Array.Resize (ref states, 2 * size);
                }
                states[size] = YyTables.Goto (states[size - 1], -state);
                ++size;
            }
            return false;
        }
        """;

    public const string Tables = """
        // What to do in a state: a state to shift to, the negative number of a rule to reduce, or 0 for an error.
        public static int Action (int state, int symbol)
        {
            %if ecs
            return ParserNext[state * $COLUMNS + symbol];
            %end
            %if compressed
            %if nodefault
            int place = symbol + ParserBase[state];
            return ParserCheck[place] == state ? ParserNext[place] : 0;
            %end
            %if default
            while (ParserCheck[symbol + ParserBase[state]] != state)
            {
                state = ParserDefault[state];
                if (state >= $STATES)
                {
                    symbol = $META;
                }
            }
            return ParserNext[symbol + ParserBase[state]];
            %end
            %end
        }

        // The state after the symbol that a rule defines.
        public static int Goto (int state, int rule)
        {
            %if ecs
            return ParserNext[state * $COLUMNS + ParserLeft[rule]];
            %end
            %if compressed
            int symbol = ParserLeft[rule] - $TERMINALS;
            int row = state + $BASEADD;
            %if nogotodefault
            int place = symbol + ParserBase[row];
            return ParserCheck[place] == row ? ParserNext[place] : 0;
            %end
            %if gotodefault
            while (ParserCheck[symbol + ParserBase[row]] != row)
            {
                row = ParserGotoDefault[row - $BASEADD];
            }
            return ParserNext[symbol + ParserBase[row]];
            %end
            %end
        }
        """;
}
