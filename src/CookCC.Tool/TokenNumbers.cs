/*
 * Copyright (c) 2026, Heng Yuan
 *
 * Licensed under the Apache License, Version 2.0 (the "License");
 * you may not use this file except in compliance with the License.
 * You may obtain a copy of the License at
 *
 *     http://www.apache.org/licenses/LICENSE-2.0
 *
 * Unless required by applicable law or agreed to in writing, software
 * distributed under the License is distributed on an "AS IS" BASIS,
 * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
 * See the License for the specific language governing permissions and
 * limitations under the License.
 */
using System.Globalization;
using CookCC.Grammar;

namespace CookCC.Tool;

/// <summary>
/// The numbers of the tokens where tokens are passed as int. If all values of the token enum are from 256 to
/// 2147483647, so that none is the end of the input or a character, a token has the value of its constant. Otherwise
/// it has CookCC's number.
/// </summary>
internal sealed class TokenNumbers
{
    // as in CookCC
    private const int Error = 1;

    private readonly TokenEnum? _tokens;
    private readonly IReadOnlyDictionary<string, int> _numbers;

    /// <summary>Finds the numbers.</summary>
    /// <param name="model">the grammar.</param>
    /// <param name="tables">its tables.</param>
    public TokenNumbers (GrammarModel model, XtxFile tables)
    {
        _tokens = model.Tokens;
        _numbers = tables.Tokens;
        AreValues = All.All (t => int.TryParse (t.Value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int value)
            && value >= 256);
    }

    /// <summary>Whether the number of a token is the value of its constant.</summary>
    public bool AreValues { get; }

    /// <summary>The tokens of the enum.</summary>
    public IEnumerable<TokenModel> All => _tokens?.Groups.SelectMany (g => g.Tokens) ?? [];

    /// <summary>Gets the number of a token of the enum.</summary>
    /// <param name="token">the token.</param>
    /// <returns>the number.</returns>
    public int Value (TokenModel token)
    {
        return AreValues ? int.Parse (token.Value, CultureInfo.InvariantCulture) : _numbers[token.Name];
    }

    /// <summary>Gets the constant of a token.</summary>
    /// <param name="name">the name of the token.</param>
    /// <returns>the constant as C# code.</returns>
    public string Constant (string name)
    {
        return $"{_tokens!.Type}.{ClassReader.Identifier (name)}";
    }

    /// <summary>Gets the number of a token as C# code.</summary>
    /// <param name="token">the token.</param>
    /// <returns>the code, with a comment if it does not say which token it is.</returns>
    public string Number (TokenRef token)
    {
        return token.Kind switch
        {
            TokenRefKind.EndOfInput => "0",
            TokenRefKind.Error => $"{Error} /* error */",
            TokenRefKind.Character => ((int)token.Text[0]).ToString (CultureInfo.InvariantCulture),
            _ when AreValues => $"(int){Constant (token.Text)}",
            _ => $"{_numbers[token.Text].ToString (CultureInfo.InvariantCulture)} /* {token.Text} */",
        };
    }
}
