The Build
=========

The package adds a step before the compiler. It writes each grammar for CookCC, runs CookCC to compute the tables, and
writes ``<class>.cookcc.cs`` with the lexer and the parser.

- The step runs only when a source file, a reference, an option, the jar or the package has changed, or when its last run
  had warnings, so that you see them again.
- Java starts only when the patterns, rules or options of a grammar, the jar or the package have changed, and not after a
  change inside of an action.
- With several target frameworks it runs once, and all of them use the same code. So ``#if`` cannot give them different
  grammars.
- An editor does not run it. Until the next build, the last tables are used, and COOKCC080 warns if the grammar is not the
  same any more.

The files are in ``obj/<configuration>/cookcc``, and ``dotnet clean`` deletes them.

Properties
----------

.. list-table::
   :header-rows: 1
   :widths: 25 75

   * - Property
     - Meaning
   * - ``CookCCCodeFolder``
     - A folder for the ``*.cookcc.cs`` files, such as ``Generated``. Without it they are in ``obj``.
   * - ``CookCCGenerate``
     - ``false`` leaves the step out and uses the files of that folder as they are.
   * - ``CookCCHeaderFile``
     - A file with comments for the top of the generated files. Without it they get the comments at the top of the file with
       the grammar.
   * - ``CookCCJar``
     - Another CookCC jar than the one in the package, relative to the project. The environment variable ``COOKCC_JAR`` does
       the same for all projects; the property wins over it.

.. _build-check-in:

Building without Java
---------------------

To let others build without Java, check the generated code in:

.. code-block:: xml

   <PropertyGroup>
     <CookCCCodeFolder>Generated</CookCCCodeFolder>
     <CookCCGenerate Condition="'$(JAVA_HOME)' == ''">false</CookCCGenerate>
   </PropertyGroup>

Here, a build with the environment variable ``JAVA_HOME`` writes the files, and one without it uses them. ``dotnet clean``
leaves the folder as it is. The next build deletes the generated file of a grammar that is gone.

COOKCC080 warns if somebody changed the grammar and did not build with CookCC. Make it an error where that must not
happen, such as in CI:

.. code-block:: xml

   <WarningsAsErrors>$(WarningsAsErrors);COOKCC080</WarningsAsErrors>

Types from other source generators
----------------------------------

The step reads your source files, and not what other source generators add to them. A type of theirs in the parameters
or the result of an action is an error (COOKCC067). Inside of an action it is fine.
