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
using CookCC.Tool;

namespace CookCC.Tests.Unit;

/// <summary>One run of the tool at a time in a folder.</summary>
public class FolderLockTest
{
    [Fact]
    public async Task TheSecondWaits ()
    {
        using TempDirectory temp = new TempDirectory ();
        string folder = Path.Combine (temp.Path, "new", "folder");
        FolderLock first = new FolderLock (folder, TimeSpan.Zero);

        Task<FolderLock> second = Task.Run (() => new FolderLock (folder, TimeSpan.FromMinutes (1)));
        await Task.Delay (200);
        Assert.False (second.IsCompleted);

        first.Dispose ();
        (await second).Dispose ();
    }

    [Fact]
    public void WaitsNotForEver ()
    {
        using TempDirectory temp = new TempDirectory ();
        using FolderLock first = new FolderLock (temp.Path, TimeSpan.Zero);

        ToolException ex = Assert.Throws<ToolException> (() => new FolderLock (temp.Path, TimeSpan.FromMilliseconds (100)));

        Assert.Equal (ToolException.CannotWrite, ex.Id);
        Assert.StartsWith ($"another build has been using {temp.Path} for 0 seconds", ex.Message);
    }

    [Fact]
    public void FolderThatCannotBe ()
    {
        using TempDirectory temp = new TempDirectory ();
        string file = temp.Write ("file", "");

        ToolException ex = Assert.Throws<ToolException> (() => new FolderLock (file, TimeSpan.FromMinutes (1)));

        Assert.StartsWith ($"cannot write to {file}", ex.Message);
    }
}
