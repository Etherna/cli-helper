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
using System.Linq;
using System.Numerics;

namespace Etherna.CliHelper.Commands.Models.ArgumentRequirements
{
    /// <summary>
    /// Requires the values of an argument, converted to their type, not to be greater than a max value.
    /// </summary>
    /// <typeparam name="TValue">The number type of the values</typeparam>
    /// <param name="argument">The argument</param>
    /// <param name="maxValue">The max value, included</param>
    public class MaxValueArgumentRequirement<TValue>(
        ICommandArgumentValues<TValue> argument,
        TValue maxValue)
        : ArgumentRequirementBase([argument?.Argument ?? throw new ArgumentNullException(nameof(argument))])
        where TValue : INumber<TValue>
    {
        // Methods.
        /// <inheritdoc />
        public override string PrintHelpLine(CommandArgumentsBase commandArguments) =>
            string.Create(CultureInfo.InvariantCulture, $"{argument.Argument.Name} has max value {maxValue}.");

        /// <inheritdoc />
        public override IEnumerable<ArgumentRequirementError> ValidateArguments(
            CommandArgumentsBase commandArguments,
            IEnumerable<ParsedArgument> parsedArguments) =>
            argument.Values.All(value => value <= maxValue)
                ? []
                : [new ArgumentRequirementError(PrintHelpLine(commandArguments))];
    }
}
