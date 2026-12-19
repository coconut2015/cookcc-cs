Generated Methods
=================

These are members of your class. ``YyLex ()``, ``YyParse ()``, ``SetInput ()`` and what else a caller needs are ``public``,
and what only makes sense in the class itself is ``protected``.

A method of yours with the same name and parameters is an error (COOKCC005), except for ``YyWrap ()``,
``YyParseError (int)``, and in a class without patterns ``YyLex ()`` and ``YyValue ()``: yours replace the generated ones.

All tokens here are the numbers that ``YyLex ()`` returns: the values of the token enum if all of them are 256 or more,
and otherwise numbers of CookCC. A character is its own number.

.. include:: ../generated/api.inc
