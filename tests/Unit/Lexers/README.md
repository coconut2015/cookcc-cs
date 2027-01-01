# CookCC's lexer tests

These are the tests of `tests/java/lexer/` in CookCC (commit 49cff66), with the Java actions written in C#. A
`.output` file is what CookCC's Java lexer prints for the same patterns and input, copied from there. `PortedTest`
runs each one with every table format, with several sizes of the buffer, and with a reader that gives one character at
a time.

What is different from CookCC:

- Left out: the tests of byte lexers, of the table format `full`, of debug output, of the messages of CookCC, and
  `compress`, which looks at CookCC's own tables.
- `api/api.output` and `group/group.output` have other texts for the exceptions.
- `fastwc/test.input` is the start of the original, which has 5 MB. The expected counts of lines, words and characters
  were made with Python.
