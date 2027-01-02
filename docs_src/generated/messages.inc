.. Made from the source by DocumentationTest. Do not edit.

.. list-table::
   :header-rows: 1
   :widths: 16 12 72

   * - Id
     - Kind
     - Text
   * - COOKCC001
     - Error
     - The grammar class '...' must be partial, since CookCC writes the rest of it
   * - COOKCC002
     - Error
     - '...' must be partial, since the grammar class '...' is inside it
   * - COOKCC003
     - Error
     - The grammar class '...' cannot be static
   * - COOKCC004
     - Error
     - The grammar class '...' cannot be in a file-local type, since CookCC writes the rest of it in another file
   * - COOKCC005
     - Error
     - CookCC generates '...' in the grammar class; give this another name
   * - COOKCC006
     - Error
     - '...' replaces a method of CookCC and must be declared as '...'
   * - COOKCC007
     - Error
     - [...] has no effect here: it goes on ...
   * - COOKCC010
     - Error
     - ... must be ..., not "..."
   * - COOKCC011
     - Error
     - No [Rule] defines the start symbol '...'
   * - COOKCC020
     - Error
     - '...' is a second token enum; the first is '...'
   * - COOKCC021
     - Error
     - TokenClass must be an enum, and '...' is not one
   * - COOKCC022
     - Error
     - Token must be a constant of the token enum, a character, "$" for the end of the input or "error"
   * - COOKCC023
     - Error
     - '...' is not the token enum of this grammar, which is '...'
   * - COOKCC024
     - Error
     - '...' is not the token enum of this grammar: name it with TokenClass, or put it into the grammar class and mark it with [CookCCToken]
   * - COOKCC025
     - Error
     - A token cannot be named 'error', which is the error token of the grammar
   * - COOKCC026
     - Error
     - The token '...' has the same value as '...'
   * - COOKCC027
     - Error
     - The name of a token cannot be empty, or have control characters or half of a surrogate pair
   * - COOKCC028
     - Error
     - TokenGroup must have a value of TokenType
   * - COOKCC029
     - Error
     - A character token must be from '\\u0005' to '\\u00ff'
   * - COOKCC030
     - Error
     - The token enum '...' is in a generic class, and C# does not allow its constants in attributes: move it out, and name it with TokenClass
   * - COOKCC031
     - Error
     - The token enum '...' is file-local, so the code that CookCC writes in another file cannot use it
   * - COOKCC032
     - Error
     - ... gives tokens as numbers, where 0 is the end of the input and 1 to 255 are characters. So the value of '...' must be from 256 to 2147483647, not ...; give '...', the first token, the value 256
   * - COOKCC040
     - Error
     - The pattern is empty
   * - COOKCC041
     - Error
     - '...' cannot be the name of a lexer state
   * - COOKCC042
     - Error
     - '...' cannot be the name of a shortcut
   * - COOKCC043
     - Error
     - The shortcut '...' is already defined
   * - COOKCC044
     - Error
     - The lexer state '...' gets a constant with its name, but the class has another member with that name; give the state another name
   * - COOKCC050
     - Error
     - '...' cannot be the name of a grammar symbol
   * - COOKCC051
     - Error
     - '...' has ... parameter(s), but Args has ... value(s)
   * - COOKCC052
     - Error
     - There is no symbol ...: the rule has ... symbol(s)
   * - COOKCC053
     - Error
     - '...' has ... parameter(s), but the rule has ... symbol(s); Args says which symbols to pass
   * - COOKCC054
     - Error
     - Precedence must be a constant of the token enum: only those have a precedence
   * - COOKCC055
     - Error
     - [Ignore] names no token
   * - COOKCC056
     - Error
     - [Ignore] takes constants of the token enum and characters
   * - COOKCC057
     - Error
     - A rule cannot have the character U+... here: a control character has to be a character token in quotes
   * - COOKCC058
     - Error
     - A choice is one symbol, so this rule has only symbol 1: write a [Rule] for each alternative to pass their symbols
   * - COOKCC059
     - Error
     - Value = false ends the parse with the int that the method returns, but '...' returns '...'
   * - COOKCC060
     - Error
     - The action '...' cannot be generic
   * - COOKCC061
     - Error
     - The action '...' cannot be static
   * - COOKCC062
     - Error
     - An action must be an ordinary method
   * - COOKCC063
     - Error
     - '...' is called for a pattern and cannot have parameters; YyText () has the text
   * - COOKCC064
     - Error
     - '...' returns '...' without a Token: it must return void, int or the token enum, or name the Token that it is the value of
   * - COOKCC065
     - Error
     - '...' cannot use ref, out or in: CookCC passes values
   * - COOKCC066
     - Error
     - A value of the type '...' cannot be kept by the parser
   * - COOKCC067
     - Error
     - The type '...' is not known. If another source generator writes it, declare it in the project or in a referenced one: source generators cannot see each other's types
   * - COOKCC070
     - Error
     - The parameter '...' of '...' is '...', but symbol ... of the rule, ..., ...
   * - COOKCC071
     - Error
     - The parameter '...' of '...' gets no value: all rules of ... have Value = false, which ends the parse
   * - COOKCC073
     - Error
     - No input can match '...': every one of its rules leads back to it
   * - COOKCC074
     - Warning
     - The parameter '...' of '...' is '...', but symbol ... of the rule, ..., can be null: it is '...' from '...'
   * - COOKCC080
     - Warning
     - The generated parser or lexer of '...' is not from this grammar. Build the project to update it. A grammar with #if has to be the same for all target frameworks
