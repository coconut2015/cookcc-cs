.. Made from the source by DocumentationTest. Do not edit.

The lexer
---------

Every class with a pattern has these members.

.. list-table::
   :header-rows: 1
   :widths: 40 60

   * - Member
     - Meaning
   * - ``int YYLex ()``
     - Reads the next token and calls its action. Returns the token; 0 is the end of the input.
   * - ``string YYText``
     - Gets the text of the current token; empty at the end of the input.
   * - ``string YYGroupText (string name)``
     - Gets the text that a named group, ``(?<name>r)``, matched in the current token. ``name``: the name of the group. Returns the text, which can be empty. Throws ``ArgumentException`` if the pattern has no such group.
   * - ``int YYLength``
     - Gets the length of the current token in chars, as it was matched; ``YYLess`` does not change it.
   * - ``void YYEcho ()``
     - Prints the text of the current token.
   * - ``void YYLess (int length)``
     - Puts all but the first characters of the current token back into the input. With 0, change the lexer state too, or the same token comes again. ``length``: the number of chars to keep.
   * - ``void YYBegin (int state)``
     - Changes the lexer state. ``state``: a constant with the name of the state, such as ``INITIAL``.
   * - ``void YYBegin (string state)``
     - Changes the lexer state. ``state``: the name of the state.
   * - ``void YYPushLexerState (int state)``
     - Changes the lexer state, and keeps the current one for ``YYPopLexerState``. ``state``: a constant with the name of the state, such as ``INITIAL``.
   * - ``void YYPushLexerState (string state)``
     - Changes the lexer state, and keeps the current one for ``YYPopLexerState``. ``state``: the name of the state.
   * - ``void YYPopLexerState ()``
     - Goes back to the lexer state before the last ``YYPushLexerState``.
   * - ``bool YYWrap ()``
     - Called at the end of the input. A method with this name in the grammar replaces this one: it can give the lexer more to read, with ``YYSetInput`` or ``YYPopInput``, and then returns false. Returns true if this was the last input.
   * - ``TextReader YYGetInput ()``
     - Gets the input, which is the standard input if none was set. Returns the input.
   * - ``void YYSetInput (TextReader input)``
     - Sets the input. Characters that are already in the buffer come first. ``input``: the input.
   * - ``void YYSetInput (string text)``
     - Sets a text as the input. Characters that are already in the buffer come first. ``text``: the text.
   * - ``void YYPushInput (TextReader input)``
     - Reads another input next, until ``YYPopInput`` goes back to the current one. ``input``: the new input.
   * - ``void YYPushInput (string text)``
     - Reads a text next, until ``YYPopInput`` goes back to the current input. ``text``: the text.
   * - ``void YYPopInput ()``
     - Goes back to the input before the last ``YYPushInput``. What is left in the buffer comes first.
   * - ``int YYInputStackSize``
     - Gets the number of inputs that ``YYPopInput`` can go back to.
   * - ``void YYResetBuffer ()``
     - Drops the characters that are in the buffer.
   * - ``void YYSetBufferSize (int size)``
     - Sets the size of the buffer, which must be empty. It still grows for a longer token, and starts smaller for a shorter text. ``size``: the number of chars.
   * - ``void YYReset ()``
     - Goes back to the state of a new object, to read another input. The input, the size of the buffer and the members that you wrote stay as they are.

A lexer without a parser
------------------------

Only a class without rules has this one.

.. list-table::
   :header-rows: 1
   :widths: 40 60

   * - Member
     - Meaning
   * - ``object? YYValue``
     - Gets the value of the last token, which its action returned, or null if there is none.

The parser
----------

Every class with a rule has these members.

.. list-table::
   :header-rows: 1
   :widths: 40 60

   * - Member
     - Meaning
   * - ``int YYParse ()``
     - Parses the input. Call ``YYReset`` before another parse. Returns 0 if it is correct, 1 after a syntax error, or what an action returned to end the parse. Throws ``InvalidOperationException`` if the parse has ended, or an action calls this.
   * - ``object? YYGetValue (int arg)``
     - Gets the value of a symbol of the current rule. ``arg``: the position of the symbol, from 1. Returns the value, or null if there is none.
   * - ``void YYSetValue (object? value)``
     - Sets the value of the symbol that the current rule defines, for an action that returns void. ``value``: the value.
   * - ``IReadOnlyList<(int Token, object? Value)> YYGetCapturedTerminals (int arg)``
     - Gets the tokens of [Ignore (Capture = ...)] that were skipped before a symbol of the current rule. ``arg``: the position of the symbol, from 1. Returns the tokens and their values.
   * - ``string YYGetSymbolName (int symbol)``
     - Gets the name of a token as the grammar has it. ``symbol``: the token. Returns the name, such as NUMBER or '+'.
   * - ``string YYGetTokenName (int token)``
     - Gets the name of a token for error messages. ``token``: the token; 0 is the end of the input. Returns the name from [TokenName], or else that of ``YYGetSymbolName``.
   * - ``int[] YYGetExpectedTokens ()``
     - Gets the tokens that the parser can go on with, for use in ``YYParseError``. Some can be missing if the parser reduced a rule before it found the error. Returns the tokens in ascending order; 0 is the end of the input.
   * - ``string YYGetErrorMessage (int token)``
     - Gets a message for a syntax error, for use in ``YYParseError``. ``token``: the token that the parser cannot go on with. Returns the message, with what was expected if that is at most five tokens.
   * - ``bool YYIsUnhandledTerminal (int token)``
     - Finds out whether a token is one that no rule of the grammar has. ``token``: the token. Returns whether it is unknown; false for 1, the error token.
   * - ``int YYPeekLookahead ()``
     - Gets the next token, for an action of a rule with ``error``: the one that the error was at. Returns the token; 0 is the end of the input. Throws ``InvalidOperationException`` if ``YYPopLookahead`` dropped it.
   * - ``void YYPopLookahead ()``
     - Drops the token that ``YYPeekLookahead`` gives. The end of the input stays, since there is nothing after it. Throws ``InvalidOperationException`` if it is dropped already.
   * - ``void YYClearError ()``
     - Ends the error recovery, so that the next syntax error is reported again at once.
   * - ``bool YYParseError (int token)``
     - Called for a syntax error. This one prints ``YYGetErrorMessage`` to the standard error output; a method with this name in the grammar replaces it. ``token``: the token that the parser cannot go on with. Returns true to end the parse, false to go on with the rules that have ``error``.

Option Position
---------------

``[CookCCOption (Position = true)]`` adds these, and the names of inputs to ``YYSetInput`` and ``YYPushInput``. Those with ``YYGet`` need a parser too.

.. list-table::
   :header-rows: 1
   :widths: 40 60

   * - Member
     - Meaning
   * - ``void YYSetInput (TextReader input, string? name = null)``
     - Sets the input. Characters that are already in the buffer come first; positions then start at line 1, column 1 again. ``input``: the input. ``name``: the name that ``YYInputName`` gives, such as a file name.
   * - ``void YYSetInput (string text, string? name = null)``
     - Sets a text as the input. Characters that are already in the buffer come first; positions then start at line 1, column 1 again. ``text``: the text. ``name``: the name that ``YYInputName`` gives, such as a file name.
   * - ``void YYPushInput (TextReader input, string? name = null)``
     - Reads another input next, until ``YYPopInput`` goes back to the current one and its position. ``input``: the new input. ``name``: the name that ``YYInputName`` gives, such as a file name.
   * - ``void YYPushInput (string text, string? name = null)``
     - Reads a text next, until ``YYPopInput`` goes back to the current input and its position. ``text``: the text. ``name``: the name that ``YYInputName`` gives, such as a file name.
   * - ``int YYLine``
     - Gets the line that the current token starts on. The first line of each input is 1.
   * - ``int YYColumn``
     - Gets the column that the current token starts at, from 1. Each char, also a tab, is one column.
   * - ``int YYOffset``
     - Gets the number of chars before the current token in its input.
   * - ``int YYEndLine``
     - Gets the line right after the last character of the current token.
   * - ``int YYEndColumn``
     - Gets the column right after the last character of the current token.
   * - ``int YYEndOffset``
     - Gets the offset right after the last character of the current token.
   * - ``string? YYInputName``
     - Gets the name of the input that the current token starts in, or null if it has none.
   * - ``int YYGetLine (int arg)``
     - Gets the line that a symbol of the current rule starts on. A symbol that matched nothing is at the end of the one before it. ``arg``: the position of the symbol, from 1, or 0 for the whole rule. Returns the line.
   * - ``int YYGetColumn (int arg)``
     - Gets the column that a symbol of the current rule starts at. ``arg``: the position of the symbol, from 1, or 0 for the whole rule. Returns the column.
   * - ``int YYGetOffset (int arg)``
     - Gets the offset of the first character of a symbol of the current rule. ``arg``: the position of the symbol, from 1, or 0 for the whole rule. Returns the offset.
   * - ``int YYGetEndLine (int arg)``
     - Gets the line right after the last character of a symbol of the current rule. ``arg``: the position of the symbol, from 1, or 0 for the whole rule. Returns the line.
   * - ``int YYGetEndColumn (int arg)``
     - Gets the column right after the last character of a symbol of the current rule. ``arg``: the position of the symbol, from 1, or 0 for the whole rule. Returns the column.
   * - ``int YYGetEndOffset (int arg)``
     - Gets the offset right after the last character of a symbol of the current rule. ``arg``: the position of the symbol, from 1, or 0 for the whole rule. Returns the offset.
   * - ``string? YYGetInputName (int arg)``
     - Gets the name of the input that a symbol of the current rule starts in. ``arg``: the position of the symbol, from 1, or 0 for the whole rule. Returns the name, or null if the input has none.

Option LineMode
---------------

``[CookCCOption (LineMode = true)]`` adds this.

.. list-table::
   :header-rows: 1
   :widths: 40 60

   * - Member
     - Meaning
   * - ``int YYLineNumber``
     - Gets the line of the current token, from 1.

Option Bol
----------

``[CookCCOption (Bol = true)]`` adds these.

.. list-table::
   :header-rows: 1
   :widths: 40 60

   * - Member
     - Meaning
   * - ``bool YYIsBol``
     - Gets whether the current token is at the beginning of a line.
   * - ``void YYSetBol (bool bol)``
     - Sets whether the next token is at the beginning of a line, whatever the current token ends with. In ``YYWrap ()``, it is for the first token of the next input. ``bol``: whether it is.

A parser without a lexer
------------------------

A class with rules and no patterns has these, and has to replace the first one.

.. list-table::
   :header-rows: 1
   :widths: 40 60

   * - Member
     - Meaning
   * - ``int YYLex ()``
     - Reads the next token. This grammar has no patterns, so a method with this name in the class replaces this one. Returns the token; 0 is the end of the input.
   * - ``object? YYValue``
     - Gets the value of the last token, or null if there is none. This grammar has no patterns, so a property with this name in the class replaces this one.

ASTNode and ASTListNode
-----------------------

``ASTNode``: The value of several symbols that count as one in a rule, such as ``(A B)?`` or the second part of ``(A | B C)``: the values of the symbols in their order. A symbol without a value is null.

``ASTListNode``, its subclass: The value of a list in a rule, ``A*`` or ``A+``: the values of all its symbols in their order. A list of groups, such as ``(A B)*``, has them all in one node. An empty list has no values.

Both are an ``IReadOnlyList<object?>`` in the namespace ``CookCC``, and ``internal`` as the attributes are. All grammars of a project share them.

.. list-table::
   :header-rows: 1
   :widths: 40 60

   * - Member
     - Meaning
   * - ``int Count``
     - The number of values.
   * - ``object? this[int index]``
     - Gets a value. ``index``: its index, from 0.
   * - ``T Get<T> (int index)``
     - Gets a value with its type. ``T``: the type that the action returned. ``index``: its index, from 0. Returns the value.
