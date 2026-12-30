grammar Json;

json returns [object v] : value EOF { $v = $value.v; } ;

value returns [object v]
    : STRING    { $v = Values.Unquote ($STRING.text); }
    | NUMBER    { $v = Values.Number ($NUMBER.text); }
    | 'true'    { $v = true; }
    | 'false'   { $v = false; }
    | 'null'    { $v = null; }
    | map       { $v = $map.v; }
    | list      { $v = $list.v; }
    ;

map returns [Dictionary<string, object> v]
@init { $v = new Dictionary<string, object> (); }
    : '{' (member[$v] (',' member[$v])*)? '}'
    ;

member [Dictionary<string, object> members]
    : STRING ':' value { $members[Values.Unquote ($STRING.text)] = $value.v; }
    ;

list returns [List<object> v]
@init { $v = new List<object> (); }
    : '[' (a=value { $v.Add ($a.v); } (',' b=value { $v.Add ($b.v); })*)? ']'
    ;

STRING : '"' (~["\\\u0000-\u001f] | '\\' (["\\/bfnrt] | 'u' HEX HEX HEX HEX))* '"' ;
fragment HEX : [0-9a-fA-F] ;
NUMBER : '-'? ('0' | [1-9] [0-9]*) ('.' [0-9]+)? ([eE] [+-]? [0-9]+)? ;
SPACE : [ \t\r\n]+ -> skip ;
