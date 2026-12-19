# CookCC's parser tests

These are the tests of `tests/java/parser/` in CookCC (commit 49cff66), with the Java actions written in C#. A
`.output` file is what CookCC's Java parser prints for the same grammar and input, to both outputs, copied from there.
`PortedTest` runs each one with both table formats and with a reader that gives a few characters at a time.

What is different from CookCC:

- Left out: the tests of debug output, of the messages of CookCC, of generated files and packages, and `error2`, which
  turns error recovery off.
- A node of `*`, `+` or a group does not say which rule made it, so `@1 : ` before a list is not in the outputs.
- `api/api.output` has no line with the stack of the parser, which is not in the API.
- `api/reset.output` has `captured 0` where Java has `captured null`: a list without tokens is empty, not null.
- `conflict/nonassoc.output` and `tokenname/tokenname.output` list the expected tokens in another order, since the
  operators have token groups here (or the enum another order), and so other numbers.
