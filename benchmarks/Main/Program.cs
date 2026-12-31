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
using System.Collections.Generic;
using System.Linq;
using BenchmarkDotNet.Reports;
using BenchmarkDotNet.Running;
using Benchmarks;

// check: whether all tools give the same results; first: the first parse in a new process; otherwise BenchmarkDotNet
switch (args)
{
    case ["check"]:
        return Check.Run () == 0 ? 0 : 1;
    case ["first"]:
        FirstParse.RunAll ();
        return 0;
    case ["first", string tool, string language]:
        FirstParse.RunOne (tool, language);
        return 0;
    default:
        IEnumerable<Summary> summaries = BenchmarkSwitcher.FromAssembly (typeof (Program).Assembly).Run (args);
        return summaries.All (summary => !summary.HasCriticalValidationErrors && summary.Reports.All (report => report.Success)) ? 0 : 1;
}
