Generated Members
=================

These are members of your class. ``YYLex ()``, ``YYParse ()``, ``YYSetInput ()`` and what else a caller needs are ``public``,
and what only makes sense in the class itself is ``protected``. All names start with ``YY``, so that they do not get in the
way of yours; only the constants of the lexer states have the names that you gave them. Members without parentheses are
properties.

A method of yours with the same name and parameters is an error (COOKCC005), and so is any member with the name of a
property. The exceptions are ``YYWrap ()``, ``YYParseError (int)``, and in a class without patterns ``YYLex ()`` and
``YYValue``: yours replace the generated ones.

All tokens here are the numbers that ``YYLex ()`` returns: the values of the token enum if all of them are 256 or more,
and otherwise numbers of CookCC. A character is its own number.

.. include:: ../generated/api.inc
