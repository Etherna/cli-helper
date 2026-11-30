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

namespace Etherna.CliHelper
{
    /// <summary>
    /// Resolves the paths that reach the application without passing through a shell, like a value of a
    /// configuration file, an environment variable or an answer to a prompt, expanding a leading <c>~</c> to the
    /// home directory: .NET would read it as a directory named <c>~</c> in the current one.
    /// </summary>
    /// <remarks>
    /// Not for the args: a shell expands the tilde of an unquoted path before the application starts. Where it
    /// leaves it, in a quoted path (<c>"~/my files"</c>) or in a word that doesn't start with it
    /// (<c>-o~/out</c>), every other tool reads a directory called <c>~</c>.
    /// </remarks>
    public static class PathResolver
    {
        // Methods.
        /// <summary>
        /// Resolve a path to a full path. <c>~</c> alone, or followed by a directory separator, is the home
        /// directory of the user; a relative path starts from the current directory.
        /// </summary>
        /// <remarks>
        /// The other names starting with a tilde, like <c>~user</c> or <c>~$report.docx</c>, are not expanded:
        /// they are relative to the current directory.
        /// </remarks>
        /// <param name="path">The path, absolute, relative, or starting from the home directory</param>
        /// <returns>The full path</returns>
        /// <exception cref="ArgumentException">The path is not valid. The message is meant for the user</exception>
        public static string Resolve(string path)
        {
            ArgumentNullException.ThrowIfNull(path);

            var expandedPath = path;
            if (path == "~" ||
                (path.Length > 1 &&
                 path[0] == '~' &&
                 (path[1] == Path.DirectorySeparatorChar || path[1] == Path.AltDirectorySeparatorChar)))
            {
                // Like a shell, expand the home directory even when it doesn't exist: verified, it would be empty.
                expandedPath = Environment.GetFolderPath(
                    Environment.SpecialFolder.UserProfile,
                    Environment.SpecialFolderOption.DoNotVerify) + path[1..];
            }

            try
            {
                return Path.GetFullPath(expandedPath);
            }
            catch (ArgumentException e)
            {
                throw new ArgumentException($"'{path}' is not a valid path.", e);
            }
        }
    }
}