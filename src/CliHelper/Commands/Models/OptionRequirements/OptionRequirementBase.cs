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

namespace Etherna.CliHelper.Commands.Models.OptionRequirements
{
    /// <summary>
    /// Base class of a requirement on the options of a command, verified after the args are parsed, and
    /// described in the help. It references the definitions of the options it is about, which must be options
    /// of the same <see cref="CommandOptionsBase"/>.
    /// </summary>
    /// <param name="options">The options the requirement is about</param>
    public abstract class OptionRequirementBase(
        IReadOnlyCollection<CommandOption> options)
    {
        // Properties.
        /// <summary>
        /// The options the requirement is about.
        /// </summary>
        public IReadOnlyCollection<CommandOption> Options { get; protected set; } = options;

        // Methods.
        /// <summary>
        /// Compose the line describing the requirement in the help.
        /// </summary>
        /// <param name="commandOptions">The options the requirement belongs to</param>
        /// <returns>The help line</returns>
        public abstract string PrintHelpLine(
            CommandOptionsBase commandOptions);

        /// <summary>
        /// Verify the requirement on the options found in the args.
        /// </summary>
        /// <param name="commandOptions">The options the requirement belongs to</param>
        /// <param name="parsedOptions">The options found in the args</param>
        /// <returns>The violations of the requirement, none when it is satisfied</returns>
        public abstract IEnumerable<OptionRequirementError> ValidateOptions(
            CommandOptionsBase commandOptions,
            IEnumerable<ParsedOption> parsedOptions);

        // Protected helpers.
        /// <summary>
        /// Find an option in the options found in the args.
        /// </summary>
        /// <param name="parsedOptions">The options found in the args</param>
        /// <param name="option">The definition of the option</param>
        /// <param name="foundParsedOption">The parsed option, or null when it is not found</param>
        /// <returns>Whether the option is found</returns>
        protected static bool TryFindParsedOption(
            IEnumerable<ParsedOption> parsedOptions,
            CommandOption option,
            out ParsedOption? foundParsedOption)
        {
            foundParsedOption = parsedOptions.SingleOrDefault(parsOpt => ReferenceEquals(parsOpt.Option, option));
            return foundParsedOption is not null;
        }

        /// <summary>
        /// Name an arg of an option: by the name of the option, with the position of the arg when the option
        /// requires more than one.
        /// </summary>
        /// <param name="arg">The arg</param>
        /// <param name="optionName">The name of the option, short or long</param>
        /// <returns>The name of the arg</returns>
        private protected static string NameArg<TArg>(ICommandOptionArg<TArg> arg, string optionName) =>
            arg.CommandOption.RequiredArgTypes.Count() > 1 ? $"{optionName} arg {arg.Position}" : optionName;
    }
}