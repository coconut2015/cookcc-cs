Messages
========

Messages are at the attribute, the argument or the place in the pattern that they are about. An id never gets another
meaning. ``<NoWarn>$(NoWarn);COOKCC101</NoWarn>`` in the project turns a warning off.

The grammar
-----------

The source generator finds these while you type, and the build does too. Only the build finds COOKCC070 to COOKCC074, and
only the source generator COOKCC080.

.. include:: ../generated/messages.inc

Warnings of CookCC
------------------

:cookcc:`lexer/warnings` and :cookcc:`parser/overview` explain them, with examples.

.. list-table::
   :header-rows: 1
   :widths: 16 84

   * - Id
     - Meaning
   * - COOKCC101
     - A lexer state does not match every character. Add a pattern such as ``.|\n`` at the end.
   * - COOKCC102
     - A lexer state has no patterns.
   * - COOKCC103
     - A pattern can match more than one line, and the option ``LineMode`` does not allow that. Fix this one first.
   * - COOKCC104
     - A pattern can never match, since those before it match everything that it does. Move it up.
   * - COOKCC105
     - In ``r/s``, ``r`` can be empty. Then the lexer could match nothing, again and again.
   * - COOKCC106
     - The lexer may have to go back some characters, which costs a little time. Only with the option ``WarnBackup``.
   * - COOKCC107
     - A lexer state has no pattern ``<<EOF>>``, so the lexer returns 0 at the end of the input. Add one.
   * - COOKCC110
     - A shift/reduce conflict: the parser could end a rule or go on with one, and goes on. See :doc:`../guide/parser`.
   * - COOKCC111
     - A reduce/reduce conflict: two rules fit, and the parser uses the first one.
   * - COOKCC112
     - No rule uses the token.
   * - COOKCC119
     - Another warning, from a newer CookCC.

Errors of CookCC
----------------

.. list-table::
   :header-rows: 1
   :widths: 16 84

   * - Id
     - Meaning
   * - COOKCC120
     - A mistake in a pattern. See :cookcc:`lexer/patterns`.
   * - COOKCC121
     - A mistake in the right side of a rule, or no input can match the start symbol.
   * - COOKCC122
     - A mistake in the grammar as a whole, such as a symbol without a rule.
   * - COOKCC123
     - CookCC could not read the file with the grammar that the build wrote. Please report it.
   * - COOKCC124
     - An internal error of CookCC. Please report it.
   * - COOKCC129
     - Another error, from a newer CookCC.

.. _messages-tool:

Errors of the build step
------------------------

.. list-table::
   :header-rows: 1
   :widths: 16 84

   * - Id
     - Meaning
   * - COOKCC901
     - There is no Java in ``JAVA_HOME`` or on the ``PATH``, or it does not start. Install Java 8 or newer. If ``JAVA_HOME`` is
       set, only that one counts.
   * - COOKCC902
     - The CookCC jar is not there. ``CookCCJar`` in the project or the environment variable ``COOKCC_JAR`` names a wrong
       file: correct it, or remove it to use the jar in the package. An editor or a build server that was running before has to
       be started again to see the variable.
   * - COOKCC903
     - CookCC failed without a message about the grammar, or its answer cannot be read. If the jar is too old or not CookCC,
       the message says so: see :doc:`../getting-started/installation`.
   * - COOKCC904
     - The C# compiler of the .NET SDK was not found, or is older than that of SDK 8.0.100.
   * - COOKCC905
     - A source file, a reference or the file of ``CookCCHeaderFile`` cannot be read, or that one has more than comments, or the
       SDK does not know the ``LangVersion`` of the project.
   * - COOKCC906
     - A file cannot be written, or another build of the project uses the folder for minutes.
