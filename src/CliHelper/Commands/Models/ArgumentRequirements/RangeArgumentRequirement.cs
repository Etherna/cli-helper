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
    /// Requires the values of an argument, converted to their type, to be in a range, bounds included.
    /// </summary>
    /// <typeparam name="TValue">The number type of the values</typeparam>
    public class RangeArgumentRequirement<TValue> : ArgumentRequirementBase
        where TValue : INumber<TValue>
    {
        // Fields.
        private readonly ICommandArgumentValues<TValue> argument;

        // Constructor.
        /// <summary>
        /// Require the values of an argument, converted to their type, to be in a range, bounds included.
        /// </summary>
        /// <param name="argument">The argument</param>
        /// <param name="minValue">The min value, included</param>
        /// <param name="maxValue">The max value, included</param>
        /// <exception cref="ArgumentException">The min value is not lower than the max value</exception>
        public RangeArgumentRequirement(
            ICommandArgumentValues<TValue> argument,
            TValue minValue,
            TValue maxValue)
            : base([argument?.Argument ?? throw new ArgumentNullException(nameof(argument))])
        {
            if (minValue >= maxValue)
                throw new ArgumentException("Min value must be smaller than max value");

            MaxValue = maxValue;
            MinValue = minValue;
            this.argument = argument;
        }

        // Properties.
        /// <summary>
        /// The max value, included.
        /// </summary>
        public TValue MaxValue { get; }
        /// <summary>
        /// The min value, included.
        /// </summary>
        public TValue MinValue { get; }

        // Methods.
        /// <inheritdoc />
        public override string PrintHelpLine(CommandArgumentsBase commandArguments) =>
            string.Create(
                CultureInfo.InvariantCulture,
                $"{argument.Argument.Name} has value in range [{MinValue}, {MaxValue}].");

        /// <inheritdoc />
        public override IEnumerable<ArgumentRequirementError> ValidateArguments(
            CommandArgumentsBase commandArguments,
            IEnumerable<ParsedArgument> parsedArguments) =>
            argument.Values.All(value => value >= MinValue && value <= MaxValue)
                ? []
                : [new ArgumentRequirementError(PrintHelpLine(commandArguments))];
    }
}
