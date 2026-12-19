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
namespace CookCC.Tool;

/// <summary>An error for the user, which ends the run.</summary>
/// <param name="id">the message id, such as COOKCC901.</param>
/// <param name="message">what is wrong and what to do about it.</param>
internal sealed class ToolException (string id, string message) : Exception (message)
{
    public const string NoJava = "COOKCC901";
    public const string NoJar = "COOKCC902";
    public const string CookCCFailed = "COOKCC903";
    public const string NoRoslyn = "COOKCC904";
    public const string BadInput = "COOKCC905";
    public const string CannotWrite = "COOKCC906";

    public string Id { get; } = id;
}
