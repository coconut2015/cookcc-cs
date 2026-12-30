%namespace Benchmarks.GplexCalc
%visibility internal
%union { public double Number; }

%token <Number> NUMBER
%left PLUS MINUS
%left TIMES DIVIDE
%right NEGATE
%type <Number> expr
%start program

%%

program : /* empty */
        | program expr ';'      { Sum += $2; }
        ;

expr    : NUMBER                { $$ = $1; }
        | '(' expr ')'          { $$ = $2; }
        | expr PLUS expr        { $$ = $1 + $3; }
        | expr MINUS expr       { $$ = $1 - $3; }
        | expr TIMES expr       { $$ = $1 * $3; }
        | expr DIVIDE expr      { $$ = $1 / $3; }
        | MINUS expr %prec NEGATE   { $$ = -$2; }
        ;

%%

public double Sum;

public Parser (Scanner scanner) : base (scanner) { }
