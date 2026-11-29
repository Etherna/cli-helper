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

namespace Etherna.CliHelper.Commands.Models.ArgumentRequirements
{
    /// <summary>
    /// Requires the values of an argument to be numbers in a range, bounds included.
    /// </summary>
    public class RangeArgumentRequirement : ArgumentRequirementBase
    {
        // Constructor.
        /// <summary>
        /// Require the values of an argument to be numbers in a range, bounds included.
        /// </summary>
        /// <param name="argumentName">The name of the argument</param>
        /// <param name="minValue">The min value, included</param>
        /// <param name="maxValue">The max value, included</param>
        /// <exception cref="ArgumentException">The min value is not lower than the max value</exception>
        public RangeArgumentRequirement(
            string argumentName,
            double minValue,
            double maxValue) : base([argumentName])
        {
            if (minValue >= maxValue)
                throw new ArgumentException("Min value must be smaller than max value");

            MaxValue = maxValue;
            MinValue = minValue;
        }

        // Properties.
        /// <summary>
        /// The max value, included.
        /// </summary>
        public double MaxValue { get; }
        /// <summary>
        /// The min value, included.
        /// </summary>
        public double MinValue { get; }

        // Methods.
        /// <inheritdoc />
        public override string PrintHelpLine(CommandArgumentsBase commandArguments) =>
            string.Create(
                CultureInfo.InvariantCulture,
                $"{ArgumentsNames.First()} has value in range [{MinValue}, {MaxValue}].");

        /// <inheritdoc />
        public override IEnumerable<ArgumentRequirementError> ValidateArguments(
            CommandArgumentsBase commandArguments,
            IEnumerable<ParsedArgument> parsedArguments)
        {
            if (!TryFindParsedArgument(parsedArguments, ArgumentsNames.First(), out var parsedArgument))
                return [];

            foreach (var value in parsedArgument!.ParsedValues)
            {
                if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var doubleValue))
                    return [new ArgumentRequirementError(
                        $"Invalid argument value: {parsedArgument.Argument.Name} {value}")];

                if (doubleValue < MinValue || doubleValue > MaxValue)
                    return [new ArgumentRequirementError(PrintHelpLine(commandArguments))];
            }

            return [];
        }
    }
}
