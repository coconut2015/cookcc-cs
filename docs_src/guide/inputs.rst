Switching inputs
================

A lexer can read more than one input, such as a file and the files that it includes, or a text that comes in chunks. Where to
switch depends on whether a token can start in one input and end in the next one:

.. list-table::
   :header-rows: 1
   :widths: 36 34 30

   * - What you read
     - Where to switch
     - ``xy``, then ``cd``, with ``[a-z]+``
   * - Separate texts, such as files
     - the action for ``<<EOF>>``
     - two tokens, ``xy`` and ``cd``
   * - A file that another one includes
     - ``YYPushInput ()`` in the action for the include line, ``YYPopInput ()`` in the one for ``<<EOF>>``
     - two tokens
   * - One text in chunks
     - ``YYWrap ()``
     - one token, ``xycd``

In flex, a token always ends with its input, and ``yywrap ()`` is called after the action of the last token. Here,
``YYWrap ()`` can be called while the last token can still go on, so before its action. Switch in the action for ``<<EOF>>``
to get what flex does.

Separate files
--------------

An action for ``<<EOF>>`` that has no token and returns nothing ends the input, unless it switches to another
input or changes the state:

.. literalinclude:: ../examples/Files.cs
   :language: csharp

With ``# xy`` as the first file, this gives

.. literalinclude:: ../examples/Files.out.txt
   :language: text

``YYSetBol (true)`` lets ``^`` match at the start of a file, also if the last line of the file before has no ``\n``. It needs the
option ``Bol``. Leave both out if no pattern has a ``^``.

Included files
--------------

.. literalinclude:: ../examples/Include.cs
   :language: csharp

.. literalinclude:: ../examples/Include.in.txt
   :language: text

gives

.. literalinclude:: ../examples/Include.out.txt
   :language: text

The pattern takes the complete line with its end, so the first file goes on at the start of a line. The end is optional,
since the last line of a file may not have one, as in ``b``. If your pattern leaves the rest of the line, call
``YYSetBol (false)`` after ``YYPopInput ()``.

The lexer does not close a reader. If you opened one for the file, call ``YYGetInput ().Dispose ()`` before ``YYPopInput ()``.

``YYPushInput ()`` and ``YYPopInput ()`` do not change the state of the lexer. If a file can end in another state, such as one
for comments, that state needs an action for ``<<EOF>>`` too. It has to go back to the right state for the first file as well
as to its input, or report an error. To keep that state, call ``YYPushLexerState (INITIAL)`` with ``YYPushInput ()``, and
``YYPopLexerState ()`` with ``YYPopInput ()``. This needs a ``YYPopLexerState ()`` for each other ``YYPushLexerState ()`` in
the file.

One text in chunks
------------------

A method ``YYWrap ()`` in the class replaces the generated one, which only returns true. It can give the lexer the next chunk:

.. literalinclude:: ../examples/Chunks.cs
   :language: csharp

With ``xy`` as the first chunk, this gives

.. literalinclude:: ../examples/Chunks.out.txt
   :language: text

A chunk can be empty: the lexer calls ``YYWrap ()`` again.

Often this is not needed. A token can also go on if one ``TextReader`` gives all of the text and its ``Read ()`` waits for
more, such as a ``StreamReader`` for a network connection. With the option ``Position``, lines and columns then go on too, while
each ``YYSetInput ()`` starts them at 1 again. If the chunks are bytes, use one reader for all of them: with a new one for each
chunk, a character whose bytes are in two chunks is not decoded correctly.

What ``YYWrap ()`` can do
-------------------------

The lexer can call ``YYWrap ()`` in the middle of a token, whose action has not run yet. So keep it simple. One call can

- switch the input once, with ``YYSetInput ()`` or ``YYPopInput ()``, and return false. After the switch, it can call ``YYBegin ()``
  and ``YYSetBol ()`` for the first token of the next input. A token that began before keeps its state.
- return true without a switch, if there is no more input. ``YYBegin ()`` then sets the state for ``<<EOF>>``.

These are not supported in ``YYWrap ()``, although some of them may work:

- ``YYPushInput ()``, ``YYResetBuffer ()`` and ``YYReset ()``
- more than one switch in a call
- returning true after a switch
- using what the action of the last token does, such as a field or a state that it sets

If you need more than this, switch in the action for ``<<EOF>>``. All tokens before it have had their actions then.
The exception is ``YYReset ()`` in a class with a parser: it throws while ``YYParse ()`` is running.

Be careful with ``YYBegin ()`` in ``YYWrap ()``. If the action of the last token calls ``YYBegin ()`` too, that call comes later, so
its state is the one that counts. And if the lexer looked at more text than the token has, the rest of that text is matched in
the new state, although it is from the old input.

With a parser
-------------

Switch in the actions of the lexer, not in those of the parser. The parser often has to read the next token before it runs
the action of a rule. That token is from the old input then. After ``YYSetInput ()``, more tokens can be, since the text that the
lexer has already read comes first.
