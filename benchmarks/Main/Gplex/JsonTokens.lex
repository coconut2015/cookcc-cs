%namespace Benchmarks.GplexJsonTokens
%visibility internal
%option unicode, noEmbedBuffers, noFiles, noParser

%%

\"([^\"\\\x00-\x1f]|\\([\"\\/bfnrt]|u[0-9a-fA-F]{4}))*\"   { return 's'; }
-?(0|[1-9][0-9]*)(\.[0-9]+)?([eE][+\-]?[0-9]+)?   { return 'n'; }
"true"              { return 't'; }
"false"             { return 'f'; }
"null"              { return '0'; }
"{"                 { return '{'; }
"}"                 { return '}'; }
"["                 { return '['; }
"]"                 { return ']'; }
","                 { return ','; }
":"                 { return ':'; }
[ \t\r\n]+          { }
.                   { throw new FormatException (yytext); }
