grammar Calc;

@members {
public double Sum;
}

program : (expr ';' { Sum += $expr.v; })* EOF ;

expr returns [double v]
    : '-' e=expr                        { $v = -$e.v; }
    | a=expr op=('*' | '/') b=expr      { $v = $op.type == TIMES ? $a.v * $b.v : $a.v / $b.v; }
    | a=expr op=('+' | '-') b=expr      { $v = $op.type == PLUS ? $a.v + $b.v : $a.v - $b.v; }
    | '(' e=expr ')'                    { $v = $e.v; }
    | NUMBER                            { $v = Values.Number ($NUMBER.text); }
    ;

NUMBER : [0-9]+ ('.' [0-9]+)? ;
PLUS : '+' ;
MINUS : '-' ;
TIMES : '*' ;
DIVIDE : '/' ;
SPACE : [ \t\r\n]+ -> skip ;
