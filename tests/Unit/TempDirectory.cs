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
namespace CookCC.Tests.Unit;

/// <summary>A folder for one test, with spaces and letters outside ASCII in its name.</summary>
internal sealed class TempDirectory : IDisposable
{
    public string Path { get; } = Directory.CreateTempSubdirectory ("cookcc cs \u00e9\u4e2d ").FullName;

    public string Write (string name, string text)
    {
        string file = System.IO.Path.Combine (Path, name);
        Directory.CreateDirectory (System.IO.Path.GetDirectoryName (file)!);
        File.WriteAllText (file, text);
        return file;
    }

    public void Dispose ()
    {
        Directory.Delete (Path, true);
    }
}
