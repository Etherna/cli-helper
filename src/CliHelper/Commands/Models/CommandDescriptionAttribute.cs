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

namespace Etherna.CliHelper.Commands.Models
{
    /// <summary>
    /// Declare the description of a command, shown in its help and in the one of its parent command, and its
    /// details, shown in its help alone. Every command declares it: the help reads it from the command type,
    /// with no instance of the command.
    /// </summary>
    /// <param name="description">The description of the command, on one line</param>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class CommandDescriptionAttribute(string description) : Attribute
    {
        // Properties.
        /// <summary>
        /// The description of the command, on one line: it is also the line of the command in the help of its
        /// parent command.
        /// </summary>
        public string Description { get; } = description;
        /// <summary>
        /// The details of the command, like notes, the format of a file it reads or examples of use, on as many
        /// lines as they need. They are shown in the help of the command alone, after its arguments and its
        /// options, as they are given. Null by default, for no details.
        /// </summary>
        public string? Details { get; set; }
        /// <summary>
        /// Whether the command prints its help when nothing follows it in the args, instead of being executed.
        /// True by default: a command that runs with no args sets it to false.
        /// </summary>
        public bool PrintHelpWithNoArgs { get; set; } = true;
    }
}
