%namespace Benchmarks.GplexCalc
%visibility internal
%option unicode, noEmbedBuffers, noFiles

%%

[0-9]+(\.[0-9]+)?   { yylval.Number = Values.Number (yytext); return (int)Tokens.NUMBER; }
"+"                 { return (int)Tokens.PLUS; }
"-"                 { return (int)Tokens.MINUS; }
"*"                 { return (int)Tokens.TIMES; }
"/"                 { return (int)Tokens.DIVIDE; }
"("                 { return '('; }
")"                 { return ')'; }
";"                 { return ';'; }
[ \t\r\n]+          { }
.                   { throw new FormatException (yytext); }

%%

public override void yyerror (string format, params object[] args) => throw new FormatException (string.Format (format, args));
