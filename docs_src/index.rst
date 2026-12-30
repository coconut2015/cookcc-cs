CookCC for C#
=============

Write lexers and LALR(1) parsers for C# the way `CookCC <https://github.com/coconut2015/cookcc>`__ does for Java:
patterns and grammar rules are attributes on the methods that act on them, so the grammar is ordinary C# code.

- **You write one partial class.** A source generator adds the methods that you call, such as ``YyText ()``, while you
  type, and the build adds the lexer and the parser.
- **The compiler and CookCC check it.** Tokens are constants of an enum, and a value that does not fit the parameter of
  an action is an error in the build, at the rule.
- **Nothing is needed at run time.** The generated code is part of your class. There is no library, and no Java.

It is in development, and there is no release yet. :doc:`getting-started/installation` shows how to try it.

.. toctree::
   :maxdepth: 2
   :caption: Getting Started
   :hidden:

   getting-started/installation
   getting-started/quick-start

.. toctree::
   :maxdepth: 2
   :caption: Guide
   :hidden:

   guide/lexer
   guide/inputs
   guide/parser
   guide/errors

.. toctree::
   :maxdepth: 2
   :caption: Reference
   :hidden:

   reference/attributes
   reference/api
   reference/build
   reference/messages
   reference/java

.. toctree::
   :maxdepth: 1
   :caption: Project
   :hidden:

   GitHub repository <https://github.com/coconut2015/cookcc-cs>
   CookCC <https://coconut2015.github.io/cookcc/dev/>

Where to go next
----------------

- New here? Start with :doc:`getting-started/installation` and the :doc:`getting-started/quick-start`.
- You know CookCC for Java? :doc:`reference/java` has what is different.
- A message in the build? :doc:`reference/messages` lists all of them.

License
-------

CookCC for C# is licensed under the `Apache License 2.0 <https://www.apache.org/licenses/LICENSE-2.0>`__. The code that it
generates for your grammar belongs to you.
