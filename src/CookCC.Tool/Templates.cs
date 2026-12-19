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
using System.Collections.Concurrent;
using Scriban;
using Scriban.Parsing;
using Scriban.Runtime;

namespace CookCC.Tool;

/// <summary>Writes code from the Scriban templates in the folder Templates, which are resources of the tool.</summary>
internal sealed class Templates : ITemplateLoader
{
    private static readonly ConcurrentDictionary<string, Template> _templates = new ConcurrentDictionary<string, Template> ();

    /// <summary>Writes the code of a template.</summary>
    /// <param name="name">the name of the template.</param>
    /// <param name="data">an object whose properties the template uses, with names such as <c>line_mode</c> for LineMode.</param>
    /// <returns>the lines.</returns>
    /// <exception cref="InvalidOperationException">if there is no such template, or it cannot be read.</exception>
    /// <exception cref="Scriban.Syntax.ScriptRuntimeException">if it uses a name that is not in the data.</exception>
    public static string[] Write (string name, object data)
    {
        TemplateContext context = new TemplateContext
        {
            TemplateLoader = new Templates (),
            StrictVariables = true,
            EnableRelaxedMemberAccess = false,
            NewLine = "\n",
            // the templates are ours, and some tables are long
            LoopLimit = 0,
            LimitToString = 0,
        };
        ScriptObject values = [];
        values.Import (data);
        context.PushGlobal (values);
        string text = _templates.GetOrAdd (name, Parse).Render (context);
        return text.TrimEnd ('\n').Split ('\n');
    }

    /// <inheritdoc/>
    public string GetPath (TemplateContext context, SourceSpan callerSpan, string templateName) => templateName;

    /// <inheritdoc/>
    public string? Load (TemplateContext context, SourceSpan callerSpan, string templatePath) => Read (templatePath);

    /// <inheritdoc/>
    public ValueTask<string?> LoadAsync (TemplateContext context, SourceSpan callerSpan, string templatePath)
    {
        return ValueTask.FromResult<string?> (Read (templatePath));
    }

    private static Template Parse (string name)
    {
        Template template = Template.Parse (Read (name), name);
        return template.HasErrors ? throw new InvalidOperationException (string.Join ("\n", template.Messages)) : template;
    }

    private static string Read (string name)
    {
        using Stream stream = typeof (Templates).Assembly.GetManifestResourceStream (name + ".scriban")
            ?? throw new InvalidOperationException ("There is no template " + name + ".");
        using StreamReader reader = new StreamReader (stream);
        return reader.ReadToEnd ().ReplaceLineEndings ("\n");
    }
}
