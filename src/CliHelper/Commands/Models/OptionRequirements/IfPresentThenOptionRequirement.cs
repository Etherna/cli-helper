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
using System.Collections.Generic;
using System.Linq;

namespace Etherna.CliHelper.Commands.Models.OptionRequirements
{
    /// <summary>
    /// Verifies another requirement when an option is present.
    /// </summary>
    /// <param name="option">The option</param>
    /// <param name="thenRequirement">The requirement verified when the option is present</param>
    public class IfPresentThenOptionRequirement(
        CommandOption option,
        OptionRequirementBase thenRequirement)
        : OptionRequirementBase([option, .. thenRequirement?.Options ?? throw new ArgumentNullException(nameof(thenRequirement))])
    {
        // Methods.
        /// <inheritdoc />
        public override string PrintHelpLine(CommandOptionsBase commandOptions) =>
            ComposeSentence(option.LongName, thenRequirement.PrintHelpLine(commandOptions));

        /// <inheritdoc />
        public override IEnumerable<OptionRequirementError> ValidateOptions(
            CommandOptionsBase commandOptions,
            IEnumerable<ParsedOption> parsedOptions)
        {
            if (!TryFindParsedOption(parsedOptions, option, out var parsedOption))
                return [];

            var thenErrors = thenRequirement.ValidateOptions(commandOptions, parsedOptions);

            return thenErrors.Select(thenError =>
                new OptionRequirementError(ComposeSentence(parsedOption!.ParsedName, thenError.Message)));
        }

        // Helpers.
        private static string ComposeSentence(string optName, string thenMessageLine) =>
            $"If {optName} is present then {thenMessageLine}";
    }
}