%namespace Benchmarks.GplexJson
%visibility internal
%union { public double Number; public object Object; }

%token <Object> STRING
%token <Number> NUMBER
%token TRUE FALSE NULL
%type <Object> value members items
%start json

%%

json    : value                         { Result = $1; }
        ;

value   : STRING                        { $$ = $1; }
        | NUMBER                        { $$ = $1; }
        | TRUE                          { $$ = true; }
        | FALSE                         { $$ = false; }
        | NULL                          { $$ = null; }
        | '{' members '}'               { $$ = $2; }
        | '[' items ']'                 { $$ = $2; }
        | '{' '}'                       { $$ = new Dictionary<string, object> (); }
        | '[' ']'                       { $$ = new List<object> (); }
        ;

members : STRING ':' value              { $$ = new Dictionary<string, object> { [(string)$1] = $3 }; }
        | members ',' STRING ':' value  { ((Dictionary<string, object>)$1)[(string)$3] = $5; $$ = $1; }
        ;

items   : value                         { $$ = new List<object> { $1 }; }
        | items ',' value               { ((List<object>)$1).Add ($3); $$ = $1; }
        ;

%%

public object Result;

public Parser (Scanner scanner) : base (scanner) { }
