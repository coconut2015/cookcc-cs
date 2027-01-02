Parsers
=======

A class with ``[Rule]`` on its methods is a parser. ``YYParse ()`` reads the input and calls the method of each rule that
it finds. The :doc:`../getting-started/quick-start` has a whole one.

Rules
-----

``[Rule ("expr", "expr PLUS expr")]`` has the symbol on the left and the symbols on the right, separated by spaces:

- a name of the token enum, or a character in single quotes, such as ``';'``;
- the symbol of another rule;
- ``error``, for :doc:`syntax errors <errors>`.

An empty string is a rule that matches nothing. Several rules for one symbol are alternatives, on one method or on
several; ``|`` in a rule does the same. The start symbol is that of the first rule, unless the option ``Start`` names
another one.

Values
------

What the method returns is the value of the symbol on the left, with its own type: ``long`` is not boxed. A method that
returns ``void`` can give the value with ``YYSetValue ()``, and has none otherwise.

Each parameter gets the value of a symbol. Without ``Args`` these are the first ones, in order, and there can be fewer
parameters than symbols. The build checks that each value fits (COOKCC070):

- A value has to convert to the type of the parameter as a reference does, such as ``string`` to ``object``, or from
  ``long`` to ``long?``. ``long`` to ``double`` is an error, since it changes the value.
- A symbol without a value is null: a character, a token whose action returns ``void``, or an optional part that is
  missing. Its parameter has to take null, such as ``long?`` or ``string?``.
- A method that returns ``string?`` for a parameter of type ``string`` is a warning (COOKCC074). In code without nullable
  annotations, every reference type can be null.

.. _parser-int:

Ending the parse
~~~~~~~~~~~~~~~~

An ``int`` that a rule returns is a value as any other. With ``Value = false`` in the ``[Rule]``, it **ends the parse**
instead, and ``YYParse ()`` returns that number:

.. literalinclude:: ../examples/Commands.cs
   :language: csharp
   :start-after: // begin int
   :end-before: // end int
   :dedent: 4

In an example that also prints numbers, the input

.. literalinclude:: ../examples/Commands.in.txt
   :language: text

gives this, and the last line is never read:

.. literalinclude:: ../examples/Commands.out.txt
   :language: text

- Each ``[Rule]`` says it for itself, so the other rules of the symbol can give values.
- The method has to return ``int`` (COOKCC059).
- The value of the start symbol is not returned: without ``Value = false``, ``YYParse ()`` returns 0 after a correct input.

Optional parts and lists
------------------------

.. list-table::
   :header-rows: 1
   :widths: 20 40 40

   * - Operator
     - Meaning
     - Value
   * - ``x?``
     - ``x`` or nothing
     - that of ``x``, or null
   * - ``x*``
     - any number of ``x``
     - an ``ASTListNode`` with all values
   * - ``x+``
     - one or more ``x``
     - an ``ASTListNode`` with all values
   * - ``(x | y)``
     - either one
     - that of the one that matched
   * - ``(x y)?``
     - ``x y`` or nothing
     - an ``ASTNode`` with the values of ``x`` and ``y``, or null
   * - ``(x y | z)``
     - either ``x y`` or ``z``
     - an ``ASTNode`` for ``x y``, or that of ``z``

Each of these is one symbol of the rule, so it has one parameter. Parentheses without an operator or ``|`` change nothing:
``x (y z)`` is the same as ``x y z``, with three parameters.

A choice can be the whole rule too, with or without parentheses: ``x y | z`` is one symbol, as in the last line of the table.
For a parameter for each of ``x`` and ``y``, write two rules: ``x y`` on a method with two parameters, and ``z`` on another
method with one.

``ASTNode`` and ``ASTListNode`` are an ``IReadOnlyList<object?>``, and ``Get<T> (i)`` gets a value with its type.
``ASTListNode`` is a subclass, which says that the value is a list, so a parameter of type ``ASTNode`` takes both. A list of
groups has the values of all groups in one node:

.. literalinclude:: ../examples/Lists.cs
   :language: csharp
   :start-after: // begin statement
   :end-before: // end statement
   :dedent: 4

.. literalinclude:: ../examples/Lists.in.txt
   :language: text

gives

.. literalinclude:: ../examples/Lists.out.txt
   :language: text

The two classes are ``internal``. So in a ``public`` class, a method that takes one cannot be ``public`` or ``protected`` (the
compiler says CS0051): make the action ``private``.

Precedence
----------

``1 - 2 - 3`` and ``1 + 2 * 3`` can be read in two ways. The order of the token enum decides: ``[TokenGroup]`` starts a
precedence, which goes on to the next ``[TokenGroup]`` and is higher than the ones before. ``TokenType`` says what happens
between tokens of the same one.

A rule has the precedence of its last token, or that of ``Precedence``. The calculator has ``NEGATE``, which no pattern
returns, for the minus in front of a number. Only tokens of the enum can have a precedence, not characters.

The build warns about what is still ambiguous (COOKCC110 and COOKCC111), with an example of an input that can be read in
two ways if CookCC finds one. :cookcc:`parser/overview` explains these messages.

Tokens to skip
--------------

``[Ignore]`` names tokens that the parser skips wherever they are, so that the rules do not need them. Those in ``Capture``
are skipped too, but kept for the symbol after them:

.. literalinclude:: ../examples/Remarks.cs
   :language: csharp

.. literalinclude:: ../examples/Remarks.in.txt
   :language: text

gives

.. literalinclude:: ../examples/Remarks.out.txt
   :language: text

Text that nobody needs is simpler to skip in the lexer, with an action that returns no token.

Positions
---------

With the option ``Position``, ``YYGetLine (n)``, ``YYGetColumn (n)`` and the others give the place of a symbol of the rule,
counted from 1, or that of the whole rule for 0. Do not use ``YYLine`` in a rule: it belongs to the last token that was
read, which is often the one after the rule.

Your own lexer
--------------

A class with rules and no patterns gets its tokens from a method ``YYLex ()`` that you write, and their values from
a property ``YYValue``. The values of the token enum have to be 256 or more:

.. literalinclude:: ../examples/OwnLexer.cs
   :language: csharp

The build cannot know the types of these values. One that does not fit throws an exception in the parse.

Another parse
-------------

After ``YYParse ()`` has returned, it throws until ``YYReset ()`` is called. ``YYReset ()`` is ``protected``; a public method
of your own can call it and ``YYSetInput ()``. An action can call neither ``YYParse ()`` nor ``YYReset ()``: use another object for
a parse inside of a parse.

An exception from an action or the lexer leaves ``YYParse ()`` as it is, and does not count as the end of the parse. Call
``YYReset ()`` before the next input.
