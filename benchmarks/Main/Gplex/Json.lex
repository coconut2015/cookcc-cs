%namespace Benchmarks.GplexJson
%visibility internal
%option unicode, noEmbedBuffers, noFiles

%%

\"([^\"\\\x00-\x1f]|\\([\"\\/bfnrt]|u[0-9a-fA-F]{4}))*\"   { yylval.Object = Values.Unquote (yytext); return (int)Tokens.STRING; }
-?(0|[1-9][0-9]*)(\.[0-9]+)?([eE][+\-]?[0-9]+)?   { yylval.Number = Values.Number (yytext); return (int)Tokens.NUMBER; }
"true"              { return (int)Tokens.TRUE; }
"false"             { return (int)Tokens.FALSE; }
"null"              { return (int)Tokens.NULL; }
"{"                 { return '{'; }
"}"                 { return '}'; }
"["                 { return '['; }
"]"                 { return ']'; }
","                 { return ','; }
":"                 { return ':'; }
[ \t\r\n]+          { }
.                   { throw new FormatException (yytext); }

%%

public override void yyerror (string format, params object[] args) => throw new FormatException (string.Format (format, args));
