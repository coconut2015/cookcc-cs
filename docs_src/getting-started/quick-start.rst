Quick Start
===========

This calculator reads statements such as ``x = 1 + 2 * 3;`` and ``print x;``. It is the project in `examples/Calculator
<https://github.com/coconut2015/cookcc-cs/tree/master/examples/Calculator>`__.

The class
---------

.. literalinclude:: ../../examples/Calculator/Calculator.cs
   :language: csharp
   :start-at: using System;
   :end-before: // ---- the lexer

The class has to be ``partial``, since the rest of it is generated. ``[CookCCOption]`` makes it a grammar. ``Position``
is an option: with it, the messages about syntax errors have the line and the column.

The enum with ``[CookCCToken]`` has the tokens. ``[TokenGroup]`` starts a precedence, so ``*`` binds more than ``+``, and
``[TokenName]`` is how a message calls the token.

The lexer
---------

.. literalinclude:: ../../examples/Calculator/Calculator.cs
   :language: csharp
   :start-at: // ---- the lexer
   :end-before: // ---- the parser

Each ``[Lex]`` has a pattern, and its method is called when the pattern matches. With ``Token``, the lexer returns that
token, and what the method returns is its value. A token of one character can be written as a ``char``, without a
constant in the enum.

A method without a ``Token`` that returns ``void``, such as ``Unknown``, returns no token: the lexer goes on. ``"$"`` is
the end of the input.

The parser
----------

.. literalinclude:: ../../examples/Calculator/Calculator.cs
   :language: csharp
   :start-at: // ---- the parser

Each ``[Rule]`` has a symbol and what it consists of. Its method is called when the parser has found all of that, with
the values of the symbols, and what it returns is the value of the symbol on the left. ``Args`` says which symbols to
pass, counted from 1: ``Add`` gets the first and the third symbol of ``expr PLUS expr``.

The first rule has the start symbol. ``statement*`` is any number of statements.

Run it
------

.. literalinclude:: ../../examples/Calculator/Program.cs
   :language: csharp
   :start-at: using System;

.. code-block:: console

   $ dotnet run "x = 2; print (1 + ; print x * 3.5;"
   line 1, column 19: syntax error: unexpected ';', expecting '(', a number, a name or '-'
   7

``YyParse ()`` returns 0 if the input is correct or the parser could go on after each mistake, and 1 if it could not. The
rule with ``error`` is where it goes on: see :doc:`../guide/errors`.
