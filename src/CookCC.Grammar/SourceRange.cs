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
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace CookCC.Grammar;

/// <summary>
/// A place in a source file. A Location of Roslyn would keep its whole compilation in memory, and is never equal to the
/// one of the next run.
/// </summary>
internal sealed record SourceRange (string Path, TextSpan Span, LinePositionSpan Lines)
{
    public static SourceRange Of (SyntaxNodeOrToken syntax) => Of (syntax.GetLocation ()!);

    public static SourceRange Of (Location location) =>
        new SourceRange (location.SourceTree?.FilePath ?? "", location.SourceSpan, location.GetLineSpan ().Span);

    /// <inheritdoc/>
    public override string ToString () => // as in the messages of the compiler
        $"{Path}({Lines.Start.Line + 1},{Lines.Start.Character + 1},{Lines.End.Line + 1},{Lines.End.Character + 1})";

    public Location ToLocation () => Location.Create (Path, Span, Lines);
}
