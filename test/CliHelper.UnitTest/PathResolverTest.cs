// Copyright 2024-present Etherna SA
// This file is part of Cli Helper.
// 
// Cli Helper is free software: you can redistribute it and/or modify it under the terms of the
// GNU Lesser General Public License as published by the Free Software Foundation,
// either version 3 of the License, or (at your option) any later version.
// 
// Cli Helper is distributed in the hope that it will be useful, but WITHOUT ANY WARRANTY;
// without even the implied warranty of MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.
// See the GNU Lesser General Public License for more details.
// 
// You should have received a copy of the GNU Lesser General Public License along with Cli Helper.
// If not, see <https://www.gnu.org/licenses/>.

using System;
using System.IO;
using Xunit;

namespace Etherna.CliHelper
{
    public class PathResolverTest
    {
        // Data.
        public static TheoryData<string, string> PathsAndTheirResolutions
        {
            get
            {
                var currentDirectory = Environment.CurrentDirectory;
                var homeDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                var rootDirectory = Path.GetPathRoot(currentDirectory)!;
                return new()
                {
                    { "~", homeDirectory },
                    { "~/notes.txt", Path.Join(homeDirectory, "notes.txt") },
                    { "~/docs/../notes.txt", Path.Join(homeDirectory, "notes.txt") },
                    { "~//notes.txt", Path.Join(homeDirectory, "notes.txt") },
                    { "notes.txt", Path.Join(currentDirectory, "notes.txt") },
                    { "docs/../notes.txt", Path.Join(currentDirectory, "notes.txt") },
                    { "~user/notes.txt", Path.Join(currentDirectory, "~user", "notes.txt") },
                    { "~$notes.txt", Path.Join(currentDirectory, "~$notes.txt") },
                    { "docs/~/notes.txt", Path.Join(currentDirectory, "docs", "~", "notes.txt") },
                    { Path.Join(rootDirectory, "docs", "notes.txt"), Path.Join(rootDirectory, "docs", "notes.txt") }
                };
            }
        }

        // Tests.
        [Theory]
        [MemberData(nameof(PathsAndTheirResolutions))]
        public void ResolveExpandsTheHomeDirectoryToAFullPath(string path, string expectedFullPath)
        {
            // Action.
            var fullPath = PathResolver.Resolve(path);

            // Assert.
            Assert.Equal(expectedFullPath, fullPath);
        }

        [Theory]
        [InlineData("", "'' is not a valid path.")]
        [InlineData("notes\0.txt", "'notes\0.txt' is not a valid path.")]
        public void ResolveRejectsInvalidPaths(string path, string expectedMessage)
        {
            // Action and assert.
            var exception = Assert.Throws<ArgumentException>(() => PathResolver.Resolve(path));
            Assert.Equal(expectedMessage, exception.Message);
        }
    }
}