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
    /// Requires at most one of the options.
    /// </summary>
    /// <param name="options">The mutually exclusive options</param>
    public class ExclusiveOptionRequirement(params CommandOption[] options)
        : OptionRequirementBase(options)
    {
        // Methods.
        /// <inheritdoc />
        public override string PrintHelpLine(CommandOptionsBase commandOptions) =>
            ComposeSentence(Options.Select(o => o.LongName));

        /// <inheritdoc />
        public override IEnumerable<OptionRequirementError> ValidateOptions(
            CommandOptionsBase commandOptions,
            IEnumerable<ParsedOption> parsedOptions)
        {
            var foundParsedNames = parsedOptions
                .Where(parsedOpt => Options.Contains(parsedOpt.Option))
                .Select(parsedOpt => parsedOpt.ParsedName)
                .ToArray();

            return foundParsedNames.Length >= 2
                ? [new OptionRequirementError(ComposeSentence(foundParsedNames))]
                : [];
        }
        
        // Helpers.
        private static string ComposeSentence(IEnumerable<string> optNames) =>
            $"{string.Join(", ", optNames)} are mutual exclusive.";
    }
}