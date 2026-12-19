# Sphinx configuration for the documentation of cookcc-cs, after that of CookCC.
#
# Build with
#   sphinx-build -W --keep-going -b html docs_src docs_src/_build/html
#
# Copyright (c) 2026, Heng Yuan
#
# Licensed under the Apache License, Version 2.0 (the "License");
# you may not use this file except in compliance with the License.
# You may obtain a copy of the License at
#
#     http://www.apache.org/licenses/LICENSE-2.0
#
# Unless required by applicable law or agreed to in writing, software
# distributed under the License is distributed on an "AS IS" BASIS,
# WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
# See the License for the specific language governing permissions and
# limitations under the License.

from pygments.lexer import bygroups
from pygments.lexers.dotnet import CSharpLexer
from pygments.token import Name, Punctuation, Whitespace

project = 'CookCC for C#'
copyright = '2026, Heng Yuan'
author = 'Heng Yuan'

extensions = ['sphinx.ext.extlinks']
source_suffix = {'.rst': 'restructuredtext'}
root_doc = 'index'
language = 'en'
exclude_patterns = ['_build', 'Thumbs.db', '.DS_Store']

# the pages of CookCC, whose development version has the features that this uses
extlinks = {'cookcc': ('https://coconut2015.github.io/cookcc/dev/%s.html', None)}

html_theme = 'sphinx_rtd_theme'
html_title = 'CookCC for C# documentation'
html_static_path = ['_static']
html_css_files = ['theme_overrides.css']    # wrap text in wide tables in the RTD theme
html_theme_options = {
    'navigation_depth': 3,
    'collapse_navigation': False,
}
html_context = {
    'display_github': True,
    'github_user': 'coconut2015',
    'github_repo': 'cookcc-cs',
    'github_version': 'master',
    'conf_py_path': '/docs_src/',
}
html_show_sourcelink = False
html_copy_source = False


class PatternLexer (CSharpLexer):
    """The C# of Pygments ends an attribute at the first ']', which is often inside of a pattern. So here only the name is
    the attribute, and the rest is read as code."""

    tokens = {
        level: dict (states, root=[
            (r'^(\s*)(\[)([A-Z]\w*)', bygroups (Whitespace, Punctuation, Name.Attribute))
            if isinstance (rule, tuple) and rule[0] == r'^(\s*)(\[.*?\])' else rule
            for rule in states['root']])
        for level, states in CSharpLexer.tokens.items ()
    }


def setup (app):
    app.add_lexer ('csharp', PatternLexer)
