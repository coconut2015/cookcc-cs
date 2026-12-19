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
using System.Diagnostics;

namespace CookCC.Tool;

/// <summary>
/// Keeps other runs of the tool out of a folder until it is disposed. Two builds of one project can run at the same time, for
/// example for two runtimes, and they share the folder.
/// </summary>
internal sealed class FolderLock : IDisposable
{
    /// <summary>The name of the file that is open as long as a run lasts. It stays there, since deleting it would let two in.</summary>
    public const string FileName = "cookcc.lock";

    private readonly FileStream _file;

    /// <summary>Waits until no other run uses the folder.</summary>
    /// <param name="folder">the folder, which is created if necessary.</param>
    /// <param name="limit">how long to wait.</param>
    /// <exception cref="ToolException">if it takes longer, or the folder cannot be written.</exception>
    public FolderLock (string folder, TimeSpan limit)
    {
        string path = Path.Combine (folder, FileName);
        Stopwatch watch = Stopwatch.StartNew ();
        while (true)
        {
            try
            {
                Directory.CreateDirectory (folder);
                _file = new FileStream (path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                return;
            }
            catch (IOException) when (File.Exists (path) && watch.Elapsed < limit)
            {
                Thread.Sleep (50);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                throw new ToolException (ToolException.CannotWrite, File.Exists (path) && ex is IOException
                    ? $"another build has been using {folder} for {limit.TotalSeconds:0} seconds. If there is none, delete {path}"
                    : $"cannot write to {folder}: {ex.Message}");
            }
        }
    }

    public void Dispose () => _file.Dispose ();
}
