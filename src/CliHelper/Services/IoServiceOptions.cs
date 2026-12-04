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

namespace Etherna.CliHelper.Services
{
    /// <summary>
    /// The options of the io service, given to
    /// <see cref="ServiceCollectionExtensions.AddCliHelper{TIoService}"/>, which registers them for the io service
    /// to receive in its constructor, as <see cref="ConsoleIoService"/> does.
    /// </summary>
    public sealed class IoServiceOptions
    {
        // Properties.
        /// <summary>
        /// Whether the log is written on the standard error: the lines, the successes, the colored writes and the
        /// progress go there with the errors, colored and rewritten in place as the standard error allows,
        /// leaving the standard output to the data of the program, like the help. False by default: the log is
        /// written on the standard output, with the data.
        /// </summary>
        public bool IsLogOnStandardError { get; init; }

        /// <summary>
        /// Whether a write that doesn't say starts with the time stamp, as the lines of a log do. When true, the
        /// overloads without <c>addTimeStamp</c> stamp a value starting a line, and leave unstamped a value that
        /// continues the line an earlier write left open, and an empty one. False by default: only the writes
        /// asking for it are stamped. The overloads taking <c>addTimeStamp</c> follow it whatever this is.
        /// </summary>
        public bool IsTimeStampAdded { get; init; }
    }
}
