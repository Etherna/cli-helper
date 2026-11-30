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
using System.Globalization;
using System.Numerics;

namespace Etherna.CliHelper.Commands.Models.OptionRequirements
{
    /// <summary>
    /// Requires an arg of an option, converted to its type, not to be greater than a max value.
    /// </summary>
    /// <typeparam name="TValue">The number type of the arg</typeparam>
    /// <param name="arg">The arg: an option requiring one arg, like <c>Times</c>, or one of the args of an
    /// option requiring more, like <c>Range.Arg2</c></param>
    /// <param name="maxValue">The max value, included</param>
    public class MaxValueOptionRequirement<TValue>(
        ICommandOptionArg<TValue> arg,
        TValue maxValue)
        : OptionRequirementBase([arg?.CommandOption ?? throw new ArgumentNullException(nameof(arg))])
        where TValue : INumber<TValue>
    {
        // Methods.
        /// <inheritdoc />
        public override string PrintHelpLine(CommandOptionsBase commandOptions) =>
            ComposeSentence(arg.CommandOption.LongName);

        /// <inheritdoc />
        public override IEnumerable<OptionRequirementError> ValidateOptions(
            CommandOptionsBase commandOptions,
            IEnumerable<ParsedOption> parsedOptions)
        {
            if (!TryFindParsedOption(parsedOptions, arg.CommandOption, out var parsedOption))
                return [];

            return arg.Value! <= maxValue
                ? []
                : [new OptionRequirementError(ComposeSentence(parsedOption!.ParsedName))];
        }

        // Helpers.
        private string ComposeSentence(string optName) =>
            string.Create(CultureInfo.InvariantCulture, $"{NameArg(arg, optName)} has max value {maxValue}.");
    }
}