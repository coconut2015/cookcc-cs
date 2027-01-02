.. Made from the source by DocumentationTest. Do not edit.

.. _attribute-cookccoption:

CookCCOption
------------

Marks a partial class as a grammar: a lexer, a parser or both.

Goes on a class.

.. list-table::
   :header-rows: 1
   :widths: 18 14 18 50

   * - Property
     - Type
     - Default
     - Meaning
   * - ``LexerTable``
     - ``string``
     - ``"compressed"``
     - The format of the lexer tables: "compressed" (the default) is small and "ecs" is fast.
   * - ``ParserTable``
     - ``string``
     - ``"compressed"``
     - The format of the parser tables: "compressed" (the default) or "ecs".
   * - ``TokenClass``
     - ``Type?``
     - ``null``
     - The enum with the tokens, if it is not inside the class.
   * - ``Start``
     - ``string?``
     - ``null``
     - The start symbol; without it, the symbol that the first [Rule] defines.
   * - ``LineMode``
     - ``bool``
     - ``false``
     - Whether the lexer matches line by line and counts the lines.
   * - ``Position``
     - ``bool``
     - ``false``
     - Whether the lexer and the parser keep the line, column and offset of each token and symbol.
   * - ``Bol``
     - ``bool``
     - ``false``
     - Whether to add YYIsBol and YYSetBol (), for the beginning of a line.
   * - ``WarnBackup``
     - ``bool``
     - ``false``
     - Whether to warn about lexer states that need to back up.

.. _attribute-cookcctoken:

CookCCToken
-----------

Marks the enum with the tokens of the grammar.

Goes on an enum.

.. _attribute-tokentype:

TokenType
---------

How operators of the same precedence are grouped.

.. list-table::
   :header-rows: 1
   :widths: 20 80

   * - Value
     - Meaning
   * - ``Left``
     - a - b - c is (a - b) - c.
   * - ``Right``
     - a = b = c is a = (b = c).
   * - ``NonAssoc``
     - a == b == c is an error.

.. _attribute-tokengroup:

TokenGroup
----------

Starts a precedence with a token. It goes on to the next [TokenGroup], which is higher.

Goes on a constant of the token enum.

Written as ``[TokenGroup (TokenType type = TokenType.NonAssoc)]``.

.. _attribute-tokenname:

TokenName
---------

Gives a token a readable name for syntax error messages.

Goes on a constant of the token enum.

Written as ``[TokenName (string name)]``.

.. _attribute-shortcut:

Shortcut
--------

Names a pattern, which other patterns use as {name}.

Goes on a class or a method, more than once if needed.

Written as ``[Shortcut (string name, string pattern)]``.

.. _attribute-lex:

Lex
---

Calls the method when the pattern matches. A method that returns void or the token needs nothing more; with ``Token``, the result is the value of the token.

Goes on a method, more than once if needed.

Written as ``[Lex (string pattern)]``.

.. list-table::
   :header-rows: 1
   :widths: 18 14 18 50

   * - Property
     - Type
     - Default
     - Meaning
   * - ``Token``
     - ``object?``
     - ``null``
     - The token to return: a constant of the token enum, a character, "$" for the end of the input or "error".
   * - ``State``
     - ``string``
     - ``"INITIAL"``
     - The lexer states that the pattern is for, separated by spaces.
   * - ``NoCase``
     - ``bool``
     - ``false``
     - Whether upper and lower case are the same.

.. _attribute-rule:

Rule
----

Calls the method when the symbols on the right are found, to make the value of the symbol on the left.

Goes on a method, more than once if needed.

Written as ``[Rule (string lhs, string rhs)]``.

.. list-table::
   :header-rows: 1
   :widths: 18 14 18 50

   * - Property
     - Type
     - Default
     - Meaning
   * - ``Args``
     - ``int[]?``
     - ``null``
     - The symbols to pass to the method, counted from 1; without it, the first ones in order.
   * - ``Precedence``
     - ``object?``
     - ``null``
     - The token whose precedence the rule has: a constant of the token enum.
   * - ``Value``
     - ``bool``
     - ``true``
     - Whether the result is the value of the symbol. With false, the method has to return int, which ends the parse with that number.

.. _attribute-ignore:

Ignore
------

Tokens that the lexer returns and the parser skips.

Goes on a class or a method, more than once if needed.

Written as ``[Ignore (params object[] tokens)]``.

.. list-table::
   :header-rows: 1
   :widths: 18 14 18 50

   * - Property
     - Type
     - Default
     - Meaning
   * - ``Capture``
     - ``object[]?``
     - ``null``
     - Tokens to skip, but to keep for YYGetCapturedTerminals ().
