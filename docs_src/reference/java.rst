Differences from CookCC for Java
================================

The attributes mean the same as CookCC's annotations (:cookcc:`grammars/java-annotations`). This page has what is different.

Names
-----

- All generated methods and properties start with ``YY``, also those without a prefix in Java: ``yyLex ()`` is ``YYLex ()``, ``begin ()`` is
  ``YYBegin ()``, and ``setInput ()`` is ``YYSetInput ()``.
- These are properties, without parentheses: ``YYText``, ``YYLength``, ``YYValue``, ``YYLine``, ``YYColumn``, ``YYOffset``,
  ``YYEndLine``, ``YYEndColumn``, ``YYEndOffset``, ``YYInputName``, ``YYInputStackSize``, ``YYIsBol``, and ``YYLineNumber`` for
  ``getLineNumber ()``. All others are methods, also those that take nothing and give a value, such as ``YYGetInput ()``.
- ``yyText ("name")`` is ``YYGroupText ("name")``, since a property and a method cannot have the same name.

The class
---------

- The class is ``partial``. There is no generated parent class, and no placeholder for it.
- Actions can be ``private``.
- ``YYWrap ()``, ``YYParseError (int)``, ``YYLex ()`` and ``YYValue`` are replaced by a member of the class with that name,
  not by overriding: they are not ``virtual``.
- The lexer always reads Unicode. There are no lexers for bytes.
- There are no debug methods, and no generated ``main`` and ``open`` methods.

Tokens
------

- ``Token`` is a constant of the enum or a ``char``, not a string. Only ``"$"`` and ``"error"`` are strings.
- A grammar without a token enum can have character tokens only.
- The token enum is the one with ``[CookCCToken]`` in the class, or the one that ``TokenClass`` names, and not just the first
  enum. It cannot be in a generic class, since C# does not allow its constants in attributes there.
- If all values of the enum are 256 or more, ``YYLex ()`` and all other methods use them.
- A ``[TokenGroup]`` always starts a precedence. In Java, the first group has none if it is ``nonassoc``.

The lexer
---------

- An action without a ``Token`` has to return ``void``, ``int`` or the token enum.
- A lexer state is a constant, so ``YYBegin (COMMENT)`` with a wrong name does not compile. It cannot have the name of a
  generated member.
- ``YYText`` is empty at the end of the input, not null. It is empty too after an action changed the input, and in
  ``YYWrap ()``.
- An action for ``<<EOF>>`` without a token ends the input, unless it gives the lexer more to read or changes the state. In
  Java it would be called for ever.
- The generated ``YYWrap ()`` only returns true. The one of a Java grammar with annotations goes back to the input before
  ``yyPushInput ()``. In C#, do that in the action for ``<<EOF>>``: see :doc:`../guide/inputs`.
- ``YYIsBol`` and ``YYSetBol ()`` need the option ``Bol``. ``^`` in patterns does not.
- There is no table format ``"full"``. Java has it for byte lexers only: for Unicode it would be very large, and not faster
  than ``"ecs"``. There is no option for the end-of-buffer marker either.

The parser
----------

- The build checks the types of values. In Java, a wrong one is a ``ClassCastException`` in the parse. Only two cases are
  left for the parse: the values of :doc:`your own lexer <../guide/parser>`, and a token that an action returned as a number
  without giving it a value.
- A result of type ``int`` is a value. In Java it ends the parse, which takes ``Value = false`` in the ``[Rule]`` here
  (:ref:`parser-int`). So add it to such rules of a grammar from Java.
- Several symbols with ``?`` or in a choice, such as ``(x y)?``, give an ``ASTNode`` and a list an ``ASTListNode``, as in
  Java. All grammars of a project share the two classes, and the nodes have no names, positions or rule numbers.
- A value that can be null for a parameter that cannot is a warning (COOKCC074).
- ``x?`` and ``(x | y)`` give the value of the symbol itself.
- A symbol that no input can match is an error (COOKCC073, or COOKCC121 for the start symbol). In Java it is only a warning,
  except for the start symbol.
- An action cannot call ``YYParse ()`` or ``YYReset ()``, and after a parse, ``YYParse ()`` throws until ``YYReset ()`` is called.
  An exception from an action or the lexer does not end the parse.
- ``YYSetValue ()`` works in lexer actions too, for an action that returns the token itself.
- ``YYGetCapturedTerminals ()`` gives an empty list if there are none, not null.
- ``YYGetSymbolName ()`` is for tokens only. ``getStateString`` does not exist.
