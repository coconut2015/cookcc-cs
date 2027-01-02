Lexers
======

A class with ``[Lex]`` on its methods is a lexer. With ``[Rule]`` on others it is a parser too, and reads its own tokens.
Without rules, call ``YYLex ()`` until it returns 0:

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

The patterns are those of CookCC, which are close to those of flex: see :cookcc:`lexer/patterns` for all of them. They can
have any Unicode character: see :ref:`lexer-unicode`.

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
``YYSetValue ()`` gives such a token its value.

``YYLex ()`` returns the values of the enum if all of them are 256 or more, as in the example above. Otherwise the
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

``YYBegin (COMMENT)`` changes the state too, without keeping the current one. Every state should have a
pattern ``<<EOF>>`` for an input that ends there. Without one, the lexer returns 0, and the build warns (COOKCC107).

Named groups
------------

``(?<name>r)`` matches the same as ``r``, and ``YYGroupText ("name")`` gets the text of that part:

.. literalinclude:: ../examples/KeyValue.cs
   :language: csharp

CookCC works out where a group is when it makes the tables, so there are limits to where one can be:
:cookcc:`lexer/overview` has the details.

Other inputs
------------

``YYSetInput ()`` takes a ``TextReader`` or a ``string``. Without it, the lexer reads the standard input. Decoding is up to the
reader: ``new StreamReader (path)`` reads UTF-8, and other encodings with a byte order mark.

``YYPushInput ()`` reads another input first, such as an included file, and ``YYPopInput ()`` goes back. :doc:`inputs` shows
how to use them, and how to read several files or a text that comes in chunks.

Call ``YYReset ()`` before another input is read with the same object. It is ``protected``, so add a public method that
calls it if you need that.

Lines and positions
-------------------

With the option ``Position``, ``YYLine``, ``YYColumn`` and the others say where the token is, as in two of the examples
above. Lines and columns start at 1, and each ``char`` is a column.

The option ``LineMode`` is for input that someone types: the lexer handles a line when it ends, and does not wait for the
next one. No pattern can match across lines then.

.. _lexer-unicode:

Unicode
-------

Patterns can have every character from U+0000 to U+10FFFF, in text, classes and ranges. ``NoCase`` works for the letters of
other scripts too, not only for ASCII.

**Upper and lower case.** ``NoCase`` compares one character with one, and never one with two, even where Unicode has such a
rule:

.. list-table::
   :header-rows: 1
   :widths: 30 35 35

   * - Pattern with ``NoCase``
     - Matches
     - Does not match
   * - ``ß``
     - ``ß``, ``ẞ`` (U+1E9E)
     - ``ss``, ``SS``
   * - ``ss``
     - ``ss``, ``SS``, ``sS``, also with ``ſ`` (U+017F) for an ``s``
     - ``ß``, ``ẞ``
   * - ``ﬁ`` (U+FB01, one character)
     - ``ﬁ``
     - ``fi``, ``FI``
   * - ``σ``
     - ``σ``, ``Σ``, ``ς``
     -
   * - ``i``
     - ``i``, ``I``, ``İ`` (U+0130), ``ı`` (U+0131)
     -

Write both forms in the few patterns that need them: ``stra(ß|ss)e`` with ``NoCase`` matches ``Straße``, ``STRAẞE`` and
``STRASSE``. The rules are the same for every language, so ``i`` and ``I`` match each other in Turkish text too.

Which letters belong together comes from the Java version that runs CookCC in the build, not from .NET. Each version
of Java knows the letters of one version of Unicode: Java 8 does not know that ``ა`` (U+10D0) got the capital letter U+1C90 in
Unicode 11, and Java 17 does. If a pattern with ``NoCase`` has such letters, build with the same Java version everywhere, or
the lexers can differ. ``ß`` does not match ``ss`` with any version.

**Characters above U+FFFF.** The lexer reads the ``char`` values of UTF-16, where such a character is two, a surrogate pair:

- In patterns it is one character. ``.`` and ``[^a]`` match all of ``😀``, never only a half of it.
- In lengths, columns and offsets it counts as two, as in ``string.Length``. ``YYLess ()`` counts the same way, so it can
  split a pair.
- A half without the other one is an error in the text. ``.``, ``[^a]`` and ranges such as ``[\x80-\u{10ffff}]`` do not match
  it, so the lexer prints it as text that no pattern matches, even with ``.|\n`` at the end of the list. Add
  ``[\ud800-\udfff]`` to handle halves yourself. They can be in a ``string``, but not in what a ``StreamReader`` gets from
  UTF-8: it replaces wrong bytes with U+FFFD, unless its encoding is set to throw.

**Not supported:**

- Equivalent forms. ``é`` can be one character (U+00E9), or an ``e`` and U+0301. They look the same, but a pattern for
  one does not match the other, and ``.`` matches one character, not a letter with its accents. Write both
  forms, or write the patterns with U+00E9 and call ``string.Normalize ()`` on the input first, which makes one character of
  the two. Positions are then those in the new text.
- Unicode properties, such as ``\p{L}`` in .NET's ``Regex``. They are an error (COOKCC120), and ``\w`` and the named
  classes, such as ``[:alpha:]``, have only ASCII characters, and with ``NoCase`` also those that match them. Write the
  ranges, or match more and check the text in the action. ``([A-Za-z]|[\x80-\u{10ffff}])+`` matches words of any script, but
  also symbols and punctuation outside of ASCII, such as all of ``a—b``. The action can go through
  ``YYText.EnumerateRunes ()`` with ``Rune.IsLetter``, which is false for an accent that is a character of its own.

Speed
-----

``LexerTable = "ecs"`` makes larger tables that are faster. With the patterns of CookCC's word count test, such a lexer took
about 30% less time than one with the usual ``"compressed"``.
