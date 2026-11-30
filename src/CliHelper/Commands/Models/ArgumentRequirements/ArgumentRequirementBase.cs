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

using System.Collections.Generic;
using System.Linq;

namespace Etherna.CliHelper.Commands.Models.ArgumentRequirements
{
    /// <summary>
    /// Base class of a requirement on the arguments of a command, verified after the args are parsed, and
    /// described in the help. It references the definitions of the arguments it is about, which must be
    /// arguments of the same <see cref="CommandArgumentsBase"/>.
    /// </summary>
    /// <param name="arguments">The arguments the requirement is about</param>
    public abstract class ArgumentRequirementBase(
        IReadOnlyCollection<CommandArgument> arguments)
    {
        // Properties.
        /// <summary>
        /// The arguments the requirement is about.
        /// </summary>
        public IReadOnlyCollection<CommandArgument> Arguments { get; protected set; } = arguments;

        // Methods.
        /// <summary>
        /// Compose the line describing the requirement in the help.
        /// </summary>
        /// <param name="commandArguments">The arguments the requirement belongs to</param>
        /// <returns>The help line</returns>
        public abstract string PrintHelpLine(
            CommandArgumentsBase commandArguments);

        /// <summary>
        /// Verify the requirement on the arguments found in the args.
        /// </summary>
        /// <param name="commandArguments">The arguments the requirement belongs to</param>
        /// <param name="parsedArguments">The arguments found in the args</param>
        /// <returns>The violations of the requirement, none when it is satisfied</returns>
        public abstract IEnumerable<ArgumentRequirementError> ValidateArguments(
            CommandArgumentsBase commandArguments,
            IEnumerable<ParsedArgument> parsedArguments);

        // Protected helpers.
        /// <summary>
        /// Find an argument in the arguments found in the args.
        /// </summary>
        /// <param name="parsedArguments">The arguments found in the args</param>
        /// <param name="argument">The definition of the argument</param>
        /// <param name="foundParsedArgument">The parsed argument, or null when it is not found</param>
        /// <returns>Whether the argument is found</returns>
        protected static bool TryFindParsedArgument(
            IEnumerable<ParsedArgument> parsedArguments,
            CommandArgument argument,
            out ParsedArgument? foundParsedArgument)
        {
            foundParsedArgument = parsedArguments.SingleOrDefault(parsArg => ReferenceEquals(parsArg.Argument, argument));
            return foundParsedArgument is not null;
        }
    }
}
