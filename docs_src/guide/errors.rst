Syntax Errors
=============

For a token that does not fit, the parser calls ``YyParseError ()``. The generated one prints a message to the standard
error output:

.. code-block:: text

   line 2, column 3: syntax error: unexpected a number, expecting '+' or ';'

The position is there with the option ``Position``, and ``[TokenName]`` gives a token the name for the message. The tokens
that the parser expected are left out if there are more than five.

Going on after an error
-----------------------

Without a rule for it, ``YyParse ()`` returns 1. A rule with ``error`` says where the parser can go on, so that it finds
more than one mistake. ``error ';'`` takes everything up to the next semicolon for a statement.

A method ``YyParseError (int)`` in the class replaces the generated one. This parser counts the messages:

.. literalinclude:: ../examples/Errors.cs
   :language: csharp
   :start-after: // begin errors
   :end-before: // end errors
   :dedent: 4

.. literalinclude:: ../examples/Errors.in.txt
   :language: text

gives

.. literalinclude:: ../examples/Errors.out.txt
   :language: text

It returns false to go on, and true to end the parse. The generated one returns true only for a token that no rule of the
grammar has. ``YyGetErrorMessage ()`` makes the usual message, and ``YyGetExpectedTokens ()`` and ``YyGetTokenName ()`` help
to write another one.

.. note::

   After a mistake that a rule with ``error`` could handle, ``YyParse ()`` returns 0. Count the errors, as above, to know
   whether the input was correct.

What the parser does
--------------------

1. It calls ``YyParseError ()``, and ends with 1 if that returns true.
2. It drops symbols that it has read until a rule with ``error`` can go on from there. If there is none, it ends with 1.
3. It skips tokens until one fits after ``error``. At the end of the input it ends with 1.

A rule that ends with ``error`` keeps the token that the error was at, since the next rule may start with it. If the token
is an error again and the parser gets back to the same place, it skips the token instead of repeating the same steps.

There are no more messages until the parser has gone on and completed a rule, which is usually the one with ``error``.
``YyClearError ()`` ends that at once. ``YyPeekLookahead ()`` gets the token that comes next, and ``YyPopLookahead ()`` drops it:
in a rule that ends with ``error``, that is the token that the error was at. The end of the input is never dropped.

Errors in the lexer
-------------------

``[Lex (".", Token = "error")]`` makes a character that nothing else matches a syntax error: the parser calls
``YyParseError (1)``, where 1 is the error token, and goes on with the same rules. An ``int`` action that returns 1 does the
same. Or report it in the action and return no token, as ``Unknown`` in the :doc:`../getting-started/quick-start` does.
