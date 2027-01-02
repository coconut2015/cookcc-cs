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
namespace CookCC.Grammar;

/// <summary>
/// The API that a grammar class gets, after the Java template of CookCC. <see cref="ApiWriter"/> reads it line by line:
/// <c>%if NAME</c> up to <c>%end</c> is for classes with that feature, also nested, and <c>%build DECLARATION</c> is a
/// method that the build step writes.
/// </summary>
internal static class ApiTemplate
{
    public const string Text = """
        %if lexer
        private global::System.IO.TextReader? _yyInput;
        private char[]? _yyBuffer;
        private int _yyBufferSize = 4096;
        // what is left to read of the input, with a place for its end: only a text says how long it is
        private int _yyNeededSize = int.MaxValue;
        private int _yyMatchStart;
        private int _yyBufferEnd;
        private int _yyBaseState;
        private int _yyTextStart;
        private int _yyLength;
        private global::System.Collections.Generic.Stack<int>? _yyLexerStack;
        private global::System.Collections.Generic.Stack<YYSavedInput>? _yyInputStack;
        %if wrap
        // while YYRefreshBuffer () runs: the number of inputs below the one with the text that is being matched, or -1 if
        // the text was dropped
        private int _yyMatchInput;
        %end

        private bool _yyIsNextBol = true;
        private bool _yyBol = true;
        %if bol
        // whether YYSetBol () was called since the current token was matched
        private bool _yyBolSet;
        %end
        %if wrapbol
        // whether YYSetBol () or YYReset () was called, to notice a call in YYWrap ()
        private bool _yyBolCalled;
        // the YYSetBol () and YYReset () calls in YYWrap (): where in the buffer the next input starts, which can be after characters that
        // are not matched yet, and the value for the token that starts there
        private readonly global::System.Collections.Generic.SortedList<int, bool> _yyWrapBols =
            new global::System.Collections.Generic.SortedList<int, bool> ();
        // while YYWrap () runs: the one for the end of the buffer, from an input that ended there before, or null
        private (int Place, bool Bol)? _yyEndBol;
        %end
        // the case of the current token if its pattern has named groups, or 0
        private int _yyGroupCase;
        // where the first part of a trailing context can end, for YYTrailSplit ()
        private bool[]? _yyTrailEnds;
        %if lexeronly
        // the value of the last token
        private object? _yyValue;
        %end
        %if linemode
        private int _yyLineNumber = 1;
        // the number of '\n' at the end of the current token, or dropped by YYResetBuffer () after it; they count when the
        // next token starts
        private int _yyNewLines;
        %end
        %if position

        // where the current token starts
        private readonly YYPosition _yyStart = new YYPosition (null);
        // where the current token ends and the next one starts; out of date while _yyTokenOpen is true
        private readonly YYPosition _yyEnd = new YYPosition (null);
        // the inputs that start within the buffered characters, or null
        private YYPosition? _yyNextInput;
        // whether the action may still change the length of the current token
        private bool _yyTokenOpen;
        // whether the pattern of the current token can match a '\n'
        private bool _yyTokenNewLine;
        %end
        %end
        %if parser
        %if lexer

        %end
        private YYSymbol[] _yyStack = new YYSymbol[16];
        private int _yyStackSize;
        // the tokens that come next, the first one last; there is more than one only after a syntax error
        private YYSymbol[] _yyLookaheads = new YYSymbol[2];
        private int _yyLookaheadCount;
        // the captured tokens before the next token; YYLex () can throw before it returns that one
        private global::System.Collections.Generic.List<(int Token, object? Value)>? _yyCaptured;
        // the place in the stack before the first symbol of the current rule
        private int _yyRuleBase;
        %if position
        // where the current rule starts and ends
        private YYPosition _yyRuleStart = new YYPosition (null);
        private YYPosition _yyRuleEnd = new YYPosition (null);
        %end
        // the value of the last token, and then that of the current rule
        private YYSymbolValue _yyValue;
        private bool _yyParseEnded;
        // whether YYParse () is running; everything that it calls can throw
        private bool _yyParsing;
        private bool _yyInError;
        // whether YYParseError (int) has already printed a message for the token
        private bool _yyErrorPrinted;
        // where the parser has recovered from an error at the current token: the size of the stack, or 0 for nowhere yet,
        // and the states with that size or a bigger one
        private int _yyFailedSize;
        private readonly global::System.Collections.Generic.List<int> _yyFailedStates = [];
        %end
        %if lexer

        /// <summary>Reads the next token and calls its action.</summary>
        /// <returns>the token; 0 is the end of the input.</returns>
        %build public int YYLex ()

        /// <summary>Gets the text of the current token; empty at the end of the input.</summary>
        public string YYText => _yyMatchStart == _yyTextStart ? "" : new string (_yyBuffer!, _yyTextStart, _yyMatchStart - _yyTextStart);

        /// <summary>Gets the text that a named group, <c>(?&lt;name&gt;r)</c>, matched in the current token.</summary>
        /// <param name="name">the name of the group.</param>
        /// <returns>the text, which can be empty.</returns>
        /// <exception cref="global::System.ArgumentException">if the pattern has no such group.</exception>
        %build public string YYGroupText (string name)

        /// <summary>Gets the length of the current token in chars, as it was matched; <see cref="YYLess"/> does not change it.</summary>
        public int YYLength => _yyLength;

        /// <summary>Prints the text of the current token.</summary>
        public void YYEcho ()
        {
            global::System.Console.Write (YYText);
        }

        /// <summary>
        /// Puts all but the first characters of the current token back into the input. With 0, change the lexer state too,
        /// or the same token comes again.
        /// </summary>
        /// <param name="length">the number of chars to keep.</param>
        protected void YYLess (int length)
        {
            if (length < 0 || length > _yyMatchStart - _yyTextStart)
            {
                throw new global::System.ArgumentOutOfRangeException (nameof (length), length, "The current token is shorter.");
            }
            if (length < _yyMatchStart - _yyTextStart)
            {
                _yyMatchStart = _yyTextStart + length;
                YYCheckNewLine ();
            }
        }
        %if lexeronly

        /// <summary>Gets the value of the last token, which its action returned, or null if there is none.</summary>
        public object? YYValue => _yyValue;
        %end

        %states

        /// <summary>Changes the lexer state.</summary>
        /// <param name="state">a constant with the name of the state, such as <c>INITIAL</c>.</param>
        protected void YYBegin (int state)
        {
            if (state < 0 || state >= %statecount)
            {
                throw new global::System.ArgumentOutOfRangeException (nameof (state), state, "There is no such lexer state.");
            }
            _yyBaseState = state;
        }

        /// <summary>Changes the lexer state.</summary>
        /// <param name="state">the name of the state.</param>
        protected void YYBegin (string state)
        {
            YYBegin (YYGetState (state));
        }

        /// <summary>Changes the lexer state, and keeps the current one for <see cref="YYPopLexerState"/>.</summary>
        /// <param name="state">a constant with the name of the state, such as <c>INITIAL</c>.</param>
        protected void YYPushLexerState (int state)
        {
            int old = _yyBaseState;
            YYBegin (state);
            (_yyLexerStack ??= new global::System.Collections.Generic.Stack<int> ()).Push (old);
        }

        /// <summary>Changes the lexer state, and keeps the current one for <see cref="YYPopLexerState"/>.</summary>
        /// <param name="state">the name of the state.</param>
        protected void YYPushLexerState (string state)
        {
            YYPushLexerState (YYGetState (state));
        }

        /// <summary>Goes back to the lexer state before the last <c>YYPushLexerState</c>.</summary>
        protected void YYPopLexerState ()
        {
            if (_yyLexerStack == null || _yyLexerStack.Count == 0)
            {
                throw new global::System.InvalidOperationException ("There is no lexer state to go back to.");
            }
            _yyBaseState = _yyLexerStack.Pop ();
        }

        private static int YYGetState (string state)
        {
            switch (state)
            {
                %statecases
                default:
                    throw new global::System.ArgumentException ("There is no lexer state " + state + ".", nameof (state));
            }
        }
        %if bol

        /// <summary>Gets whether the current token is at the beginning of a line.</summary>
        public bool YYIsBol => _yyBol;

        /// <summary>
        /// Sets whether the next token is at the beginning of a line, whatever the current token ends with. In
        /// <c>YYWrap ()</c>, it is for the first token of the next input.
        /// </summary>
        /// <param name="bol">whether it is.</param>
        public void YYSetBol (bool bol)
        {
            _yyIsNextBol = bol;
            _yyBolSet = true;
            %if wrapbol
            _yyBolCalled = true;
            %end
        }
        %end
        %if linemode

        /// <summary>Gets the line of the current token, from 1.</summary>
        public int YYLineNumber => _yyLineNumber;
        %end
        %if default YYWrap()

        /// <summary>
        /// Called at the end of the input. A method with this name in the grammar replaces this one: it can give the lexer
        /// more to read, with <c>YYSetInput</c> or <c>YYPopInput</c>, and then returns false.
        /// </summary>
        /// <returns>true if this was the last input.</returns>
        protected bool YYWrap ()
        {
            return true;
        }
        %end

        /// <summary>Gets the input, which is the standard input if none was set.</summary>
        /// <returns>the input.</returns>
        public global::System.IO.TextReader YYGetInput ()
        {
            return _yyInput ??= global::System.Console.In;
        }
        %if noposition

        /// <summary>Sets the input. Characters that are already in the buffer come first.</summary>
        /// <param name="input">the input.</param>
        public void YYSetInput (global::System.IO.TextReader input)
        {
            global::System.ArgumentNullException.ThrowIfNull (input);
            _yyInput = input;
            _yyNeededSize = int.MaxValue;
        }

        /// <summary>Sets a text as the input. Characters that are already in the buffer come first.</summary>
        /// <param name="text">the text.</param>
        public void YYSetInput (string text)
        {
            YYSetInput (new global::System.IO.StringReader (text));
            _yyNeededSize = text.Length + 1;
        }

        /// <summary>Reads another input next, until <see cref="YYPopInput"/> goes back to the current one.</summary>
        /// <param name="input">the new input.</param>
        public void YYPushInput (global::System.IO.TextReader input)
        {
            global::System.ArgumentNullException.ThrowIfNull (input);
            YYSaveInput (input);
        }

        /// <summary>Reads a text next, until <see cref="YYPopInput"/> goes back to the current input.</summary>
        /// <param name="text">the text.</param>
        public void YYPushInput (string text)
        {
            YYPushInput (new global::System.IO.StringReader (text));
            _yyNeededSize = text.Length + 1;
        }
        %end
        %if position

        /// <summary>
        /// Sets the input. Characters that are already in the buffer come first; positions then start at line 1,
        /// column 1 again.
        /// </summary>
        /// <param name="input">the input.</param>
        /// <param name="name">the name that <see cref="YYInputName"/> gives, such as a file name.</param>
        public void YYSetInput (global::System.IO.TextReader input, string? name = null)
        {
            global::System.ArgumentNullException.ThrowIfNull (input);
            // the text of the current token stays in the buffer, so YYLess () can still change its end
            YYAddInput (new YYPosition (name));
            _yyInput = input;
            _yyNeededSize = int.MaxValue;
        }

        /// <summary>
        /// Sets a text as the input. Characters that are already in the buffer come first; positions then start at line 1,
        /// column 1 again.
        /// </summary>
        /// <param name="text">the text.</param>
        /// <param name="name">the name that <see cref="YYInputName"/> gives, such as a file name.</param>
        public void YYSetInput (string text, string? name = null)
        {
            YYSetInput (new global::System.IO.StringReader (text), name);
            _yyNeededSize = text.Length + 1;
        }

        /// <summary>
        /// Reads another input next, until <see cref="YYPopInput"/> goes back to the current one and its position.
        /// </summary>
        /// <param name="input">the new input.</param>
        /// <param name="name">the name that <see cref="YYInputName"/> gives, such as a file name.</param>
        public void YYPushInput (global::System.IO.TextReader input, string? name = null)
        {
            global::System.ArgumentNullException.ThrowIfNull (input);
            YYEndToken ();
            YYSaveInput (input);
            // _yyEnd stays the end of the current token; the next one starts in the new input
            _yyNextInput = new YYPosition (name);
        }

        /// <summary>
        /// Reads a text next, until <see cref="YYPopInput"/> goes back to the current input and its position.
        /// </summary>
        /// <param name="text">the text.</param>
        /// <param name="name">the name that <see cref="YYInputName"/> gives, such as a file name.</param>
        public void YYPushInput (string text, string? name = null)
        {
            YYPushInput (new global::System.IO.StringReader (text), name);
            _yyNeededSize = text.Length + 1;
        }
        %end

        /// <summary>
        /// Goes back to the input before the last <c>YYPushInput</c>. What is left in the buffer comes first.
        /// </summary>
        public void YYPopInput ()
        {
            if (_yyInputStack == null || _yyInputStack.Count == 0)
            {
                throw new global::System.InvalidOperationException ("There is no input to go back to.");
            }
            YYSavedInput saved = _yyInputStack.Pop ();
            %if wrap
            if (_yyMatchInput > _yyInputStack.Count)
            {
                // the text that is being matched comes before that of the saved input
                _yyMatchInput = _yyInputStack.Count;
            }
            %end
            %if position
            YYEndToken ();
            YYAddInput (saved.Position);
            %end
            _yyInput = saved.Input;
            _yyNeededSize = saved.NeededSize;

            int length = _yyBufferEnd - _yyMatchStart;
            %if wrapbol
            YYAddWrapBols (YYCutWrapBols (), 0);
            YYAddWrapBols (saved.WrapBols, length);
            %end
            int newLength = length + saved.Text.Length;
            char[]? buffer = _yyBuffer;
            if (buffer == null || newLength > buffer.Length)
            {
                buffer = new char[global::System.Math.Max (newLength, YYGetFittingSize (newLength))];
            }
            if (length > 0)
            {
                global::System.Array.Copy (_yyBuffer!, _yyMatchStart, buffer, 0, length);
            }
            saved.Text.CopyTo (buffer, length);
            YYClearBuffer ();
            _yyBuffer = buffer;
            _yyBufferEnd = newLength;
        }

        /// <summary>Gets the number of inputs that <see cref="YYPopInput"/> can go back to.</summary>
        public int YYInputStackSize => _yyInputStack == null ? 0 : _yyInputStack.Count;

        /// <summary>Drops the characters that are in the buffer.</summary>
        public void YYResetBuffer ()
        {
            %if wrap
            if (_yyMatchInput == YYInputStackSize)
            {
                _yyMatchInput = -1;
                %if wrapbol
                if (_yyEndBol?.Place > 0)
                {
                    _yyEndBol = null;
                }
                %end
            }
            %end
            %if linemode
            for (int i = _yyMatchStart; i < _yyBufferEnd; ++i)
            {
                if (_yyBuffer![i] == '\n')
                {
                    ++_yyNewLines;
                }
            }
            %end
            %if position
            // the dropped characters are not a part of the current token, but the next one starts after them
            YYEndToken ();
            YYPosition end = _yyEnd.Copy ();
            YYAdvance (_yyMatchStart, _yyBufferEnd, true);
            YYEnterInputs (_yyBufferEnd - _yyMatchStart);
            YYPosition next = _yyEnd.Copy ();
            next.Next = _yyNextInput;
            _yyNextInput = next;
            _yyEnd.Set (end);
            %end
            %if wrapbol
            YYCutWrapBols ();
            %end
            YYClearBuffer ();
        }

        /// <summary>
        /// Sets the size of the buffer, which must be empty. It still grows for a longer token, and starts smaller for a
        /// shorter text.
        /// </summary>
        /// <param name="size">the number of chars.</param>
        public void YYSetBufferSize (int size)
        {
            global::System.ArgumentOutOfRangeException.ThrowIfNegativeOrZero (size);
            if (_yyBufferEnd > _yyMatchStart)
            {
                throw new global::System.InvalidOperationException ("The buffer is in use.");
            }
            %if position
            YYEndToken ();
            %end
            %if wrapbol
            YYCutWrapBols ();
            %end
            _yyBufferSize = size;
            _yyBuffer = null;
            YYClearBuffer ();
        }
        %if position

        /// <summary>Gets the line that the current token starts on. The first line of each input is 1.</summary>
        public int YYLine => _yyStart.Line;

        /// <summary>Gets the column that the current token starts at, from 1. Each char, also a tab, is one column.</summary>
        public int YYColumn => _yyStart.Column;

        /// <summary>Gets the number of chars before the current token in its input.</summary>
        public int YYOffset => _yyStart.Offset;

        /// <summary>Gets the line right after the last character of the current token.</summary>
        public int YYEndLine
        {
            get
            {
                YYFindEnd ();
                return _yyEnd.Line;
            }
        }

        /// <summary>Gets the column right after the last character of the current token.</summary>
        public int YYEndColumn
        {
            get
            {
                YYFindEnd ();
                return _yyEnd.Column;
            }
        }

        /// <summary>Gets the offset right after the last character of the current token.</summary>
        public int YYEndOffset
        {
            get
            {
                YYFindEnd ();
                return _yyEnd.Offset;
            }
        }

        /// <summary>Gets the name of the input that the current token starts in, or null if it has none.</summary>
        public string? YYInputName => _yyStart.Name;
        %end
        %end
        %if parseronly

        %if default YYLex()
        /// <summary>
        /// Reads the next token. This grammar has no patterns, so a method with this name in the class replaces this one.
        /// </summary>
        /// <returns>the token; 0 is the end of the input.</returns>
        protected int YYLex ()
        {
            return 0;
        }

        %end
        %if default YYValue
        /// <summary>
        /// Gets the value of the last token, or null if there is none. This grammar has no patterns, so a property with this
        /// name in the class replaces this one.
        /// </summary>
        protected object? YYValue => null;
        %end
        %end
        %if parser

        /// <summary>Parses the input. Call <see cref="YYReset"/> before another parse.</summary>
        /// <returns>0 if it is correct, 1 after a syntax error, or what an action returned to end the parse.</returns>
        /// <exception cref="global::System.InvalidOperationException">if the parse has ended, or an action calls this.</exception>
        public int YYParse ()
        {
            if (_yyParsing)
            {
                throw new global::System.InvalidOperationException ("The parser is running, so an action cannot call YYParse ().");
            }
            if (_yyParseEnded)
            {
                throw new global::System.InvalidOperationException ("The parse has ended. Call YYReset () before another one.");
            }
            _yyParsing = true;
            try
            {
                return YYRunParser ();
            }
            finally
            {
                _yyParsing = false;
            }
        }

        /// <summary>Gets the value of a symbol of the current rule.</summary>
        /// <param name="arg">the position of the symbol, from 1.</param>
        /// <returns>the value, or null if there is none.</returns>
        %build protected object? YYGetValue (int arg)

        /// <summary>Sets the value of the symbol that the current rule defines, for an action that returns void.</summary>
        /// <param name="value">the value.</param>
        %build protected void YYSetValue (object? value)

        /// <summary>Gets the tokens of [Ignore (Capture = ...)] that were skipped before a symbol of the current rule.</summary>
        /// <param name="arg">the position of the symbol, from 1.</param>
        /// <returns>the tokens and their values.</returns>
        protected global::System.Collections.Generic.IReadOnlyList<(int Token, object? Value)> YYGetCapturedTerminals (int arg)
        {
            return YYArgument (arg).Captured ?? (global::System.Collections.Generic.IReadOnlyList<(int Token, object? Value)>)[];
        }
        %if position

        /// <summary>
        /// Gets the line that a symbol of the current rule starts on. A symbol that matched nothing is at the end of the
        /// one before it.
        /// </summary>
        /// <param name="arg">the position of the symbol, from 1, or 0 for the whole rule.</param>
        /// <returns>the line.</returns>
        protected int YYGetLine (int arg)
        {
            return YYGetStart (arg).Line;
        }

        /// <summary>Gets the column that a symbol of the current rule starts at.</summary>
        /// <param name="arg">the position of the symbol, from 1, or 0 for the whole rule.</param>
        /// <returns>the column.</returns>
        protected int YYGetColumn (int arg)
        {
            return YYGetStart (arg).Column;
        }

        /// <summary>Gets the offset of the first character of a symbol of the current rule.</summary>
        /// <param name="arg">the position of the symbol, from 1, or 0 for the whole rule.</param>
        /// <returns>the offset.</returns>
        protected int YYGetOffset (int arg)
        {
            return YYGetStart (arg).Offset;
        }

        /// <summary>Gets the line right after the last character of a symbol of the current rule.</summary>
        /// <param name="arg">the position of the symbol, from 1, or 0 for the whole rule.</param>
        /// <returns>the line.</returns>
        protected int YYGetEndLine (int arg)
        {
            return YYGetEnd (arg).Line;
        }

        /// <summary>Gets the column right after the last character of a symbol of the current rule.</summary>
        /// <param name="arg">the position of the symbol, from 1, or 0 for the whole rule.</param>
        /// <returns>the column.</returns>
        protected int YYGetEndColumn (int arg)
        {
            return YYGetEnd (arg).Column;
        }

        /// <summary>Gets the offset right after the last character of a symbol of the current rule.</summary>
        /// <param name="arg">the position of the symbol, from 1, or 0 for the whole rule.</param>
        /// <returns>the offset.</returns>
        protected int YYGetEndOffset (int arg)
        {
            return YYGetEnd (arg).Offset;
        }

        /// <summary>Gets the name of the input that a symbol of the current rule starts in.</summary>
        /// <param name="arg">the position of the symbol, from 1, or 0 for the whole rule.</param>
        /// <returns>the name, or null if the input has none.</returns>
        protected string? YYGetInputName (int arg)
        {
            return YYGetStart (arg).Name;
        }
        %end

        /// <summary>Gets the name of a token as the grammar has it.</summary>
        /// <param name="symbol">the token.</param>
        /// <returns>the name, such as NUMBER or '+'.</returns>
        %build protected string YYGetSymbolName (int symbol)

        /// <summary>Gets the name of a token for error messages.</summary>
        /// <param name="token">the token; 0 is the end of the input.</param>
        /// <returns>the name from [TokenName], or else that of <see cref="YYGetSymbolName"/>.</returns>
        %build protected string YYGetTokenName (int token)

        /// <summary>
        /// Gets the tokens that the parser can go on with, for use in <see cref="YYParseError"/>. Some can be missing if the
        /// parser reduced a rule before it found the error.
        /// </summary>
        /// <returns>the tokens in ascending order; 0 is the end of the input.</returns>
        %build protected int[] YYGetExpectedTokens ()

        /// <summary>Gets a message for a syntax error, for use in <see cref="YYParseError"/>.</summary>
        /// <param name="token">the token that the parser cannot go on with.</param>
        /// <returns>the message, with what was expected if that is at most five tokens.</returns>
        protected string YYGetErrorMessage (int token)
        {
            string message = "syntax error: unexpected " + YYGetTokenName (token);
            %if position
            YYPosition place = _yyLookaheadCount == 0 ? _yyStart : _yyLookaheads[_yyLookaheadCount - 1].Start;
            message = (place.Name == null ? "" : place.Name + ": ") + "line " + place.Line + ", column " + place.Column + ": " + message;
            %end
            int[] tokens = YYGetExpectedTokens ();
            // tokens can have the same name, and the end of the input goes last
            global::System.Collections.Generic.List<string> names = [];
            int first = tokens.Length > 0 && tokens[0] == 0 ? 1 : 0;
            for (int i = 0; i < tokens.Length; ++i)
            {
                string name = YYGetTokenName (tokens[(first + i) % tokens.Length]);
                if (!names.Contains (name))
                {
                    names.Add (name);
                }
            }
            for (int i = 0; i < names.Count && names.Count <= 5; ++i)
            {
                message += (i == 0 ? ", expecting " : i == names.Count - 1 ? " or " : ", ") + names[i];
            }
            return message;
        }

        /// <summary>Finds out whether a token is one that no rule of the grammar has.</summary>
        /// <param name="token">the token.</param>
        /// <returns>whether it is unknown; false for 1, the error token.</returns>
        %build protected bool YYIsUnhandledTerminal (int token)

        /// <summary>Gets the next token, for an action of a rule with <c>error</c>: the one that the error was at.</summary>
        /// <returns>the token; 0 is the end of the input.</returns>
        /// <exception cref="global::System.InvalidOperationException">if <see cref="YYPopLookahead"/> dropped it.</exception>
        protected int YYPeekLookahead ()
        {
            if (_yyLookaheadCount == 0)
            {
                throw new global::System.InvalidOperationException ("There is no token that was read but not used.");
            }
            return _yyLookaheads[_yyLookaheadCount - 1].Token;
        }

        /// <summary>
        /// Drops the token that <see cref="YYPeekLookahead"/> gives. The end of the input stays, since there is nothing after it.
        /// </summary>
        /// <exception cref="global::System.InvalidOperationException">if it is dropped already.</exception>
        protected void YYPopLookahead ()
        {
            // the lexer would only return the end again, and the error recovery could go on for ever
            if (YYPeekLookahead () != 0)
            {
                YYDropLookahead ();
            }
        }

        private void YYDropLookahead ()
        {
            _yyLookaheads[--_yyLookaheadCount] = default;
        }

        /// <summary>
        /// Ends the error recovery, so that the next syntax error is reported again at once.
        /// </summary>
        protected void YYClearError ()
        {
            _yyInError = false;
        }
        %if default YYParseError(int)

        /// <summary>
        /// Called for a syntax error. This one prints <see cref="YYGetErrorMessage"/> to the standard error output; a method
        /// with this name in the grammar replaces it.
        /// </summary>
        /// <param name="token">the token that the parser cannot go on with.</param>
        /// <returns>true to end the parse, false to go on with the rules that have <c>error</c>.</returns>
        protected bool YYParseError (int token)
        {
            // after a rule such as "stmt : error", the same token can be an error again
            if (!_yyErrorPrinted)
            {
                _yyErrorPrinted = true;
                global::System.Console.Error.WriteLine (YYGetErrorMessage (token));
            }
            return YYIsUnhandledTerminal (token);
        }
        %end
        %end

        /// <summary>
        /// Goes back to the state of a new object, to read another input. The input, the size of the buffer and the members
        /// that you wrote stay as they are.
        /// </summary>
        protected void YYReset ()
        {
            %if parser
            if (_yyParsing)
            {
                throw new global::System.InvalidOperationException ("The parser is running, so an action cannot call YYReset ().");
            }
            YYClearParser ();
            _yyParseEnded = false;
            _yyInError = false;
            _yyErrorPrinted = false;
            _yyValue = default;
            %end
            %if lexer
            YYClearBuffer ();
            %if wrap
            _yyMatchInput = -1;
            %end
            _yyBaseState = 0;
            _yyLength = 0;
            %if lexeronly
            _yyValue = null;
            %end
            _yyLexerStack?.Clear ();
            _yyInputStack?.Clear ();
            _yyIsNextBol = true;
            _yyBol = true;
            %if bol
            _yyBolSet = false;
            %end
            %if wrapbol
            _yyWrapBols.Clear ();
            _yyEndBol = null;
            // in YYWrap (), this is for the first token of the next input, as with YYSetBol ()
            _yyBolCalled = true;
            %end
            %if linemode
            _yyLineNumber = 1;
            _yyNewLines = 0;
            %end
            %if position
            // the buffer is empty, so the current input is the last one that was set
            string? name = _yyEnd.Name;
            for (YYPosition? input = _yyNextInput; input != null; input = input.Next)
            {
                name = input.Name;
            }
            _yyStart.Set (new YYPosition (name));
            _yyEnd.Set (_yyStart);
            _yyNextInput = null;
            _yyTokenOpen = false;
            %end
            %end
        }

        // The tables, which the build step writes.
        private static partial class YYTables
        {
        }
        %if parser

        // A value without boxing. The build step writes its members, since it knows the types.
        private partial struct YYSymbolValue
        {
        }

        // a symbol on one of the stacks
        private struct YYSymbol
        {
            // the token, or a negative number for the rule of another symbol
            public int Token;
            // whether it is the error of the rules, which only the parser adds; a 1 from the lexer is not
            public bool IsError;
            // the state of the parser after the symbol
            public int State;
            public YYSymbolValue Value;
            public global::System.Collections.Generic.List<(int Token, object? Value)>? Captured;
            %if position
            // the same object if the symbol matched nothing
            public YYPosition Start;
            public YYPosition End;
            %end
        }

        // Parses until the end, or until an action or the lexer throws.
        %build private int YYRunParser ()

        // Calls the action of a rule. The result is null, or the number that ends the parse.
        %build private int? YYReduce (int rule)

        // Finds out whether the parser can shift a token, or accept the input, after the reductions that come before it.
        %build private bool YYIsExpected (int column)

        private ref YYSymbol YYArgument (int arg)
        {
            if (arg < 1 || arg >= _yyStackSize - _yyRuleBase)
            {
                throw new global::System.ArgumentOutOfRangeException (nameof (arg), arg, "The current rule has no such symbol.");
            }
            return ref _yyStack[_yyRuleBase + arg];
        }

        // Adds the values of some symbols of the current rule to a node.
        private global::CookCC.ASTNode YYAddToNode (object? node, int first, int last)
        {
            global::CookCC.ASTNode result = (global::CookCC.ASTNode)node!;
            for (int i = first; i <= last; ++i)
            {
                result.Add (YYGetValue (i));
            }
            return result;
        }

        private static void YYPush (ref YYSymbol[] stack, ref int size, in YYSymbol symbol)
        {
            if (size == stack.Length)
            {
                global::System.Array.Resize (ref stack, 2 * size);
            }
            stack[size++] = symbol;
        }

        // Notes that the parser goes on after an error in the current state. Returns false if it did so before for the same
        // token. Further down in the stack is another place, where an outer rule can go on with the token.
        private bool YYTryRecovery ()
        {
            int state = _yyStack[_yyStackSize - 1].State;
            if (_yyFailedSize == 0 || _yyStackSize < _yyFailedSize)
            {
                _yyFailedSize = _yyStackSize;
                _yyFailedStates.Clear ();
            }
            else if (_yyFailedStates.Contains (state))
            {
                return false;
            }
            _yyFailedStates.Add (state);
            return true;
        }

        private int YYEndParse (int result)
        {
            YYClearParser ();
            _yyParseEnded = true;
            return result;
        }

        // Removes everything from the stacks, so that they do not keep the values alive.
        private void YYClearParser ()
        {
            global::System.Array.Clear (_yyStack);
            global::System.Array.Clear (_yyLookaheads);
            _yyStackSize = 0;
            _yyLookaheadCount = 0;
            _yyCaptured = null;
            _yyRuleBase = 0;
        }
        %if position

        private YYPosition YYGetStart (int arg)
        {
            return arg == 0 ? _yyRuleStart : YYArgument (arg).Start;
        }

        private YYPosition YYGetEnd (int arg)
        {
            return arg == 0 ? _yyRuleEnd : YYArgument (arg).End;
        }

        // Finds where the current rule starts and ends. It starts at its first symbol that is not empty. If there is none,
        // it is the empty place after the symbol before it.
        private void YYFindRule ()
        {
            _yyRuleEnd = _yyStack[_yyStackSize - 1].End;
            _yyRuleStart = _yyRuleEnd;
            for (int i = _yyRuleBase + 1; i < _yyStackSize; ++i)
            {
                if (_yyStack[i].Start != _yyStack[i].End)
                {
                    _yyRuleStart = _yyStack[i].Start;
                    break;
                }
            }
        }

        // Makes a symbol cover the text of one right before or after it too.
        private static void YYCover (ref YYSymbol symbol, in YYSymbol other, bool before)
        {
            if (other.Start == other.End)
            {
                return;
            }
            if (before || symbol.Start == symbol.End)
            {
                YYPosition start = other.Start;
                symbol.End = symbol.Start == symbol.End ? other.End : symbol.End;
                symbol.Start = start;
            }
            else
            {
                symbol.End = other.End;
            }
        }
        %end
        %end
        %if lexer

        // Empties the buffer. The text of the current token is gone then.
        private void YYClearBuffer ()
        {
            _yyTextStart = 0;
            _yyMatchStart = 0;
            _yyBufferEnd = 0;
            _yyGroupCase = 0;
        }

        // Gets the size of a buffer for some characters and the rest of the input, but not more than the usual size.
        private int YYGetFittingSize (int length)
        {
            return _yyNeededSize < _yyBufferSize - length ? length + _yyNeededSize : _yyBufferSize;
        }

        // Reads more characters after those that are not matched yet, which move to the start of the buffer.
        private bool YYRefreshBuffer ()
        {
            %if position
            YYEndToken ();
            %end
            int pending = _yyBufferEnd - _yyMatchStart;
            %if wrap
            _yyMatchInput = YYInputStackSize;
            %end
            while (true)
            {
                int length = _yyBufferEnd - _yyMatchStart;
                _yyBuffer ??= new char[YYGetFittingSize (length)];
                char[] buffer = _yyBuffer;
                if (buffer.Length < YYGetFittingSize (length))
                {
                    // it was made for a shorter text: read as far ahead as with a buffer of the usual size
                    _yyBuffer = new char[_yyBufferSize];
                }
                if (_yyMatchStart > 0)
                {
                    %if wrapbol
                    YYAddWrapBols (YYCutWrapBols (), 0);
                    %end
                    global::System.Array.Copy (buffer, _yyMatchStart, _yyBuffer, 0, length);
                }
                else if (_yyBuffer != buffer)
                {
                    global::System.Array.Copy (buffer, _yyBuffer, length);
                }
                else if (length == _yyBuffer.Length)
                {
                    global::System.Array.Resize (ref _yyBuffer, length + global::System.Math.Max (1, length / 2));
                }
                YYClearBuffer ();
                _yyBufferEnd = length;

                int count = YYGetInput ().Read (_yyBuffer, length, _yyBuffer.Length - length);
                if (count > 0)
                {
                    _yyBufferEnd += count;
                    if (_yyNeededSize != int.MaxValue)
                    {
                        _yyNeededSize -= count;
                    }
                    return true;
                }
                %if wrapbol
                bool last = YYCallWrap ();
                %end
                %if nowrapbol
                bool last = YYWrap ();
                %end
                %if wrap
                if (_yyBufferEnd - _yyMatchStart > (YYIsMatchGone () ? 0 : pending))
                %end
                %if default YYWrap()
                if (_yyBufferEnd - _yyMatchStart > pending)
                %end
                {
                    // YYWrap () brought characters back, which come before anything else that the input has
                    return true;
                }
                if (last)
                {
                    return false;
                }
            }
        }

        %if wrap
        // Checks whether YYWrap () took the text that is being matched away from the start of the buffer, with YYPushInput (),
        // YYResetBuffer () or YYReset (). The lexer starts the match again then.
        private bool YYIsMatchGone ()
        {
            return _yyMatchInput != YYInputStackSize;
        }

        %end
        %if wrapbol
        // Calls YYWrap (). A YYSetBol () call in it is for the first token after the switch to another input, which may come
        // after the token that is being matched and others.
        private bool YYCallWrap ()
        {
            bool isNextBol = _yyIsNextBol;
            bool bolSet = _yyBolSet;
            int end = _yyBufferEnd;
            // the input before this one may have ended here too
            _yyEndBol = _yyWrapBols.TryGetValue (end, out bool bol) ? (end, bol) : null;
            _yyWrapBols.Remove (end);
            _yyBolCalled = false;
            try
            {
                return YYWrap ();
            }
            finally
            {
                if (end > 0 && YYIsMatchGone ())
                {
                    // the next input starts right here, and not after the text that was matched
                    end = 0;
                }
                if (_yyBolCalled)
                {
                    _yyEndBol = (end, _yyIsNextBol);
                }
                // YYPopInput () may have brought back the value of an input that ends here too, which comes later
                if (_yyEndBol is (int place, bool isBol) && !_yyWrapBols.ContainsKey (place))
                {
                    _yyWrapBols.Add (place, isBol);
                }
                _yyEndBol = null;
                _yyIsNextBol = isNextBol;
                _yyBolSet = bolSet;
            }
        }

        // Checks whether there is a value for a place that the lexer has reached.
        private bool YYIsWrapBolReached ()
        {
            return _yyWrapBols.Count > 0 && _yyWrapBols.Keys[0] <= _yyMatchStart;
        }

        // Removes the values for the places that the lexer has reached, and returns the last one, or null if there is none.
        private (int Place, bool Bol)? YYReachWrapBol ()
        {
            (int Place, bool Bol)? last = null;
            while (YYIsWrapBolReached ())
            {
                last = (_yyWrapBols.Keys[0], _yyWrapBols.Values[0]);
                _yyWrapBols.RemoveAt (0);
            }
            return last;
        }

        // Removes the values for the places that are not reached yet, and returns them with the distance from
        // _yyMatchStart. This is before the characters in the buffer move or go away. The last value that was reached stays,
        // for the start of the next token.
        private global::System.Collections.Generic.SortedList<int, bool> YYCutWrapBols ()
        {
            global::System.Collections.Generic.SortedList<int, bool> rest =
                new global::System.Collections.Generic.SortedList<int, bool> ();
            (int Place, bool Bol)? last = YYReachWrapBol ();
            foreach (global::System.Collections.Generic.KeyValuePair<int, bool> bol in _yyWrapBols)
            {
                rest.Add (bol.Key - _yyMatchStart, bol.Value);
            }
            _yyWrapBols.Clear ();
            if (last != null)
            {
                _yyWrapBols.Add (last.Value.Place - _yyMatchStart, last.Value.Bol);
            }
            return rest;
        }

        private void YYAddWrapBols (global::System.Collections.Generic.SortedList<int, bool> bols, int distance)
        {
            foreach (global::System.Collections.Generic.KeyValuePair<int, bool> bol in bols)
            {
                _yyWrapBols[bol.Key + distance] = bol.Value;
            }
        }

        %end
        // Checks whether the current token ends with a '\n'. This is before the action, for the patterns that can match a
        // '\n' or no text, and again in YYLess ().
        private void YYCheckNewLine ()
        {
            bool empty = _yyMatchStart == _yyTextStart;
            bool newLine = !empty && _yyBuffer![_yyMatchStart - 1] == '\n';
            %if bol
            // the action decides
            if (!_yyBolSet)
            %end
            {
                // after an empty token, the next one is at the same place
                _yyIsNextBol = empty ? _yyBol : newLine;
            }
            %if linemode
            _yyNewLines = newLine ? 1 : 0;
            %end
        }

        // Moves a position in the current token by whole characters; a surrogate pair is one.
        private int YYMoveChars (int position, int count)
        {
            for (; count > 0; --count)
            {
                position += YYIsPair (position) ? 2 : 1;
            }
            for (; count < 0; ++count)
            {
                position -= YYIsPair (position - 2) ? 2 : 1;
            }
            return position;
        }

        private bool YYIsPair (int position)
        {
            return position >= 0 && position + 1 < _yyLength
                && char.IsSurrogatePair (_yyBuffer![_yyTextStart + position], _yyBuffer[_yyTextStart + position + 1]);
        }

        // Finds the first character in some ranges, each given as its first and its last character.
        private int YYGroupScan (int position, string ranges)
        {
            for (; position < _yyLength; ++position)
            {
                char c = _yyBuffer![_yyTextStart + position];
                for (int i = 0; i < ranges.Length; i += 2)
                {
                    if (c >= ranges[i] && c <= ranges[i + 1])
                    {
                        return position;
                    }
                }
            }
            return position;
        }

        private string YYCopyText (int start, int end)
        {
            return new string (_yyBuffer!, _yyTextStart + start, end - start);
        }

        // Finds the end of the text before a trailing context: the last place where the head, which reads forward, and
        // the tail, which reads backward from the end of the match, both accept.
        private int YYTrailSplit (global::System.ReadOnlySpan<int> head, global::System.ReadOnlySpan<int> tail)
        {
            int length = _yyLength;
            if (_yyTrailEnds == null || _yyTrailEnds.Length <= length)
            {
                _yyTrailEnds = new bool[length + 1];
            }
            int limit = 0;
            for (int state = 0; ; ++limit)
            {
                _yyTrailEnds[limit] = head[state] != 0;
                if (limit == length || (state = YYTrailMove (head, state, _yyBuffer![_yyTextStart + limit])) < 0)
                {
                    break;
                }
            }
            int position = length;
            for (int state = 0; ; --position)
            {
                if (tail[state] != 0 && position <= limit && _yyTrailEnds[position])
                {
                    return position;
                }
                if (position == 0 || (state = YYTrailMove (tail, state, _yyBuffer![_yyTextStart + position - 1])) < 0)
                {
                    return length;
                }
            }
        }

        // A state is whether it accepts, the number of its ranges, and for each the first and last character and the next
        // state.
        private static int YYTrailMove (global::System.ReadOnlySpan<int> dfa, int state, char c)
        {
            int end = state + 2 + 3 * dfa[state + 1];
            for (int i = state + 2; i < end; i += 3)
            {
                if (c >= dfa[i] && c <= dfa[i + 1])
                {
                    return dfa[i + 2];
                }
            }
            return -1;
        }

        private void YYSaveInput (global::System.IO.TextReader input)
        {
            // nothing is buffered before the first YYLex ()
            char[] text = new char[_yyBufferEnd - _yyMatchStart];
            if (text.Length > 0)
            {
                global::System.Array.Copy (_yyBuffer!, _yyMatchStart, text, 0, text.Length);
            }
            YYSavedInput saved = new YYSavedInput (YYGetInput (), text, _yyNeededSize);
            %if position
            saved.Position.Set (_yyEnd);
            saved.Position.Next = _yyNextInput;
            %end
            %if wrapbol
            saved.WrapBols = YYCutWrapBols ();
            if (_yyEndBol is (int place, bool isBol) && place > 0)
            {
                // it is for what comes after the text
                if (!saved.WrapBols.ContainsKey (place))
                {
                    saved.WrapBols.Add (place, isBol);
                }
                _yyEndBol = null;
            }
            if (_yyWrapBols.TryGetValue (0, out bool bol))
            {
                // the new input comes before the place that was just reached
                saved.WrapBols[0] = bol;
                _yyWrapBols.Clear ();
            }
            %end
            (_yyInputStack ??= new global::System.Collections.Generic.Stack<YYSavedInput> ()).Push (saved);
            _yyInput = input;
            _yyNeededSize = int.MaxValue;
            YYClearBuffer ();
        }

        // an input that YYPopInput () goes back to
        private sealed class YYSavedInput
        {
            public readonly global::System.IO.TextReader Input;
            public readonly char[] Text;
            public readonly int NeededSize;
            %if position
            public readonly YYPosition Position = new YYPosition (null);
            %end
            %if wrapbol
            // the YYSetBol () calls in YYWrap () for places in the text
            public global::System.Collections.Generic.SortedList<int, bool> WrapBols = null!;
            %end

            public YYSavedInput (global::System.IO.TextReader input, char[] text, int neededSize)
            {
                Input = input;
                Text = text;
                NeededSize = neededSize;
            }
        }
        %if position

        // a position in an input
        private sealed class YYPosition
        {
            public int Line = 1;
            public int Column = 1;
            public int Offset;
            public string? Name;

            // for an input that starts within the buffered characters: the number of chars before it, from the one before
            public int Distance;
            public YYPosition? Next;

            public YYPosition (string? name)
            {
                Name = name;
            }

            public YYPosition Copy ()
            {
                YYPosition copy = new YYPosition (Name);
                copy.Set (this);
                return copy;
            }

            public void Set (YYPosition position)
            {
                Line = position.Line;
                Column = position.Column;
                Offset = position.Offset;
                Name = position.Name;
            }
        }

        // Computes _yyEnd from the text of the current token.
        private void YYFindEnd ()
        {
            if (_yyTokenOpen)
            {
                _yyEnd.Set (_yyStart);
                YYAdvance (_yyTextStart, _yyMatchStart, _yyTokenNewLine);
            }
        }

        // Starts the next token where the last one ended, or at an input that starts there.
        private void YYStartToken ()
        {
            while (_yyNextInput != null && _yyNextInput.Distance == 0)
            {
                _yyEnd.Set (_yyNextInput);
                _yyNextInput = _yyNextInput.Next;
            }
            _yyStart.Set (_yyEnd);
        }
        %if parser

        // Gets where the next token starts.
        private YYPosition YYNextStart ()
        {
            YYEndToken ();
            YYPosition position = _yyEnd;
            for (YYPosition? input = _yyNextInput; input != null && input.Distance == 0; input = input.Next)
            {
                position = input;
            }
            return position.Copy ();
        }
        %end

        // Computes _yyEnd for the last time, before the buffer changes and before the next token.
        private void YYEndToken ()
        {
            if (_yyTokenOpen)
            {
                YYFindEnd ();
                _yyTokenOpen = false;
                YYEnterInputs (_yyMatchStart - _yyTextStart);
            }
        }

        // Moves _yyEnd over the characters from start to end in the buffer.
        private void YYAdvance (int start, int end, bool newLine)
        {
            int inputStart = start;
            for (YYPosition? input = _yyNextInput; input != null; input = input.Next)
            {
                inputStart += input.Distance;
                if (inputStart >= end)
                {
                    break;
                }
                // the characters from here on are from another input
                _yyEnd.Set (input);
                start = inputStart;
                newLine = true;
            }
            _yyEnd.Offset += end - start;
            if (newLine)
            {
                for (int i = start; i < end; ++i)
                {
                    if (_yyBuffer![i] == '\n')
                    {
                        ++_yyEnd.Line;
                        _yyEnd.Column = 1;
                        start = i + 1;
                    }
                }
            }
            _yyEnd.Column += end - start;
        }

        // Removes the inputs that start within the next characters, which YYAdvance () went over. One that starts
        // right after them stays, with the distance 0, for YYStartToken ().
        private void YYEnterInputs (int length)
        {
            while (_yyNextInput != null && _yyNextInput.Distance < length)
            {
                length -= _yyNextInput.Distance;
                _yyNextInput = _yyNextInput.Next;
            }
            if (_yyNextInput != null)
            {
                _yyNextInput.Distance -= length;
            }
        }

        // Continues at a position after the characters that are still in the buffer.
        private void YYAddInput (YYPosition position)
        {
            // from the place that the first one in the list counts from
            int distance = _yyBufferEnd - (_yyTokenOpen ? _yyTextStart : _yyMatchStart);
            YYPosition? last = null;
            for (YYPosition? input = _yyNextInput; input != null; input = input.Next)
            {
                distance -= input.Distance;
                last = input;
            }
            position.Distance = distance;
            if (last == null)
            {
                _yyNextInput = position;
            }
            else
            {
                last.Next = position;
            }
        }
        %end
        %end
        """;
}
