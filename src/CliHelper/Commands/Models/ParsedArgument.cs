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
using System.Collections.ObjectModel;

namespace Etherna.CliHelper.Commands.Models
{
    /// <summary>
    /// An argument found in the args, with the values it was found with.
    /// </summary>
    /// <param name="argument">The definition of the argument</param>
    /// <param name="parsedValues">The values of the argument, as found in the args</param>
    public class ParsedArgument(
        CommandArgument argument,
        params string[] parsedValues)
    {
        // Properties.
        /// <summary>
        /// The definition of the argument.
        /// </summary>
        public CommandArgument Argument { get; } = argument;
        /// <summary>
        /// The values of the argument, as found in the args.
        /// </summary>
        public ReadOnlyCollection<string> ParsedValues { get; } = Array.AsReadOnly(parsedValues);
    }
}
