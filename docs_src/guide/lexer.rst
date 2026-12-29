Lexers
======

A class with ``[Lex]`` on its methods is a lexer. With ``[Rule]`` on others it is a parser too, and reads its own tokens.
Without rules, call ``YyLex ()`` until it returns 0:

.. literalinclude:: ../examples/Words.cs
   :language: csharp
   :end-before: // begin run

For the input

.. literalinclude:: ../examples/Words.in.txt
   :language: text

it prints

.. literalinclude:: ../examples/Words.out.txt
   :language: text

How matching works
------------------

- The longest match wins. Of the patterns that match the same text, the first one in the class wins, so write keywords
  before the pattern for names.
- If the class is in several files, the file with ``[CookCCOption]`` comes first, and then the others by path.
- Text that no pattern matches is printed, and the build warns that this can happen (COOKCC101). End the list with a
  pattern such as ``.|\n`` to handle it yourself.

The patterns are those of CookCC, which are close to those of flex: see :cookcc:`lexer/patterns` for all of them. The
lexer reads UTF-16, and ``.`` or ``[^a]`` match a character above U+FFFF as one.

Write patterns as verbatim strings, ``@"\s+"``, so that a backslash does not have to be doubled. An error in a pattern
(COOKCC120) is shown at its place in the string.

``[Shortcut ("digit", "[0-9]")]`` names a pattern, which others use as ``{digit}``. Shortcuts can be on the class or on
any action.

Actions
-------

What an action returns depends on ``Token``:

.. list-table::
   :header-rows: 1
   :widths: 30 25 45

   * - ``Token``
     - The method returns
     - The lexer
   * - a constant of the token enum, or a ``char``
     - ``void``
     - returns the token, without a value
   * - the same
     - any other type
     - returns the token with the result as its value
   * - ``"$"``
     - ``void``
     - returns 0, the end of the input
   * - ``"error"``
     - ``void``
     - returns the error token, which is a syntax error for the parser
   * - none
     - ``void``
     - goes on with the next token
   * - none
     - the token enum, or ``int``
     - returns the result as the token

With the last one, the action decides which token it is. For ``int``, the values of the enum must be 256 or more
(COOKCC032), since smaller numbers are characters, and 0 is the end of the input. An action that returns the enum can return ``0`` for the end
of the input too, if its values are 256 or more. In a class with rules,
``YySetValue ()`` gives such a token its value.

``YyLex ()`` returns the values of the enum if all of them are 256 or more, as in the example above. Otherwise the
numbers are CookCC's own, which is fine for a class that is also the parser.

Several ``[Lex]`` can be on one method.

.. _lexer-states:

States
------

A pattern belongs to the lexer states that ``State`` names, separated by spaces, or to ``INITIAL``. Only the patterns of
the current state can match. The names become constants in the class:

.. literalinclude:: ../examples/Comments.cs
   :language: csharp

The input

.. literalinclude:: ../examples/Comments.in.txt
   :language: text

gives

.. literalinclude:: ../examples/Comments.out.txt
   :language: text

``Begin (COMMENT)`` changes the state too, without keeping the current one. Every state should have a
pattern ``<<EOF>>`` for an input that ends there. Without one, the lexer returns 0, and the build warns (COOKCC107).

Named groups
------------

``(?<name>r)`` matches the same as ``r``, and ``YyText ("name")`` gets the text of that part:

.. literalinclude:: ../examples/KeyValue.cs
   :language: csharp

CookCC works out where a group is when it makes the tables, so there are limits to where one can be:
:cookcc:`lexer/overview` has the details.

Other inputs
------------

``SetInput ()`` takes a ``TextReader`` or a ``string``. Without it, the lexer reads the standard input. Decoding is up to the
reader: ``new StreamReader (path)`` reads UTF-8, and other encodings with a byte order mark.

``YyPushInput ()`` reads another input first, such as an included file, and ``YyPopInput ()`` goes back. At the end of an
input the lexer calls ``YyWrap ()``, and a method of this name in the class replaces the generated one:

.. literalinclude:: ../examples/Include.cs
   :language: csharp

.. literalinclude:: ../examples/Include.in.txt
   :language: text

gives

.. literalinclude:: ../examples/Include.out.txt
   :language: text

If ``YyWrap ()`` calls ``Begin ()``, the first token of the next input is matched in the new state, or ``<<EOF>>`` if there is no
other input. A token that began before keeps its state, also if it goes on in the next input. The lexer may have to look
past a token to see where it ends, so ``YyWrap ()`` can be called before the action of the last token of an input. A
``Begin ()`` in that action then comes after the one in ``YyWrap ()``. If the lexer looked at more text than the token has, the
rest of it is matched in the new state too.

A token can go on in an input from ``SetInput ()`` or ``YyPopInput ()``. The input of ``YyPushInput ()`` comes before the text
of such a token, and ``YyResetBuffer ()`` drops that text, so the lexer starts the token again with what comes next.

Call ``Reset ()`` before another input is read with the same object. It is ``protected``, so add a public method that
calls it if you need that.

Lines and positions
-------------------

With the option ``Position``, ``YyLine ()``, ``YyColumn ()`` and the others say where the token is, as in two of the examples
above. Lines and columns start at 1, and each ``char`` is a column.

The option ``LineMode`` is for input that someone types: the lexer handles a line when it ends, and does not wait for the
next one. No pattern can match across lines then.

Speed
-----

``LexerTable = "ecs"`` makes larger tables that are faster. With the patterns of CookCC's word count test, such a lexer took
about 30% less time than one with the usual ``"compressed"``.
