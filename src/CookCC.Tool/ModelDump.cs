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
using System.Collections;
using System.Globalization;
using System.Reflection;
using Microsoft.CodeAnalysis.CSharp;

namespace CookCC.Tool;

/// <summary>
/// Prints a model, with a line for each property. It goes by the records themselves, so nothing can be missing.
/// </summary>
internal static class ModelDump
{
    /// <summary>Prints a value.</summary>
    /// <param name="name">what to call it.</param>
    /// <param name="value">a record of the model, a list, or a plain value.</param>
    /// <param name="output">where to print.</param>
    /// <param name="indent">the spaces before the line.</param>
    public static void Write (string name, object? value, TextWriter output, string indent = "")
    {
        if (value is IEnumerable list and not string)
        {
            output.WriteLine ($"{indent}{name}:");
            foreach (object item in list)
            {
                Write ("-", item, output, indent + "  ");
            }
        }
        else if (value != null && IsModel (value.GetType ()))
        {
            output.WriteLine ($"{indent}{name}:");
            // the parameters of a record are its properties; the others are computed from them
            foreach (ParameterInfo parameter in value.GetType ().GetConstructors ()[0].GetParameters ())
            {
                object? part = value.GetType ().GetProperty (parameter.Name!)!.GetValue (value);
                Write (parameter.Name!, part, output, indent + "  ");
            }
        }
        else
        {
            string text = value switch
            {
                null => "none",
                string s => SymbolDisplay.FormatLiteral (s, true),
                _ => Convert.ToString (value, CultureInfo.InvariantCulture)!,
            };
            output.WriteLine ($"{indent}{name}: {text}");
        }
    }

    private static bool IsModel (Type type)
    {
        return type.Namespace == "CookCC.Grammar" && !type.IsEnum && type.Name != nameof (Grammar.SourceRange);
    }
}
