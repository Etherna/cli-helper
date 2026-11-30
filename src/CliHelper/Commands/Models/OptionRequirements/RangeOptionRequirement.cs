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
    /// Requires an arg of an option, converted to its type, to be in a range, bounds included.
    /// </summary>
    /// <typeparam name="TValue">The number type of the arg</typeparam>
    public class RangeOptionRequirement<TValue> : OptionRequirementBase
        where TValue : INumber<TValue>
    {
        // Fields.
        private readonly ICommandOptionArg<TValue> arg;

        // Constructor.
        /// <summary>
        /// Require an arg of an option, converted to its type, to be in a range, bounds included.
        /// </summary>
        /// <param name="arg">The arg: an option requiring one arg, like <c>Times</c>, or one of the args of an
        /// option requiring more, like <c>Range.Arg2</c></param>
        /// <param name="minValue">The min value, included</param>
        /// <param name="maxValue">The max value, included</param>
        /// <exception cref="ArgumentException">The min value is not lower than the max value</exception>
        public RangeOptionRequirement(
            ICommandOptionArg<TValue> arg,
            TValue minValue,
            TValue maxValue)
            : base([arg?.CommandOption ?? throw new ArgumentNullException(nameof(arg))])
        {
            if (minValue >= maxValue)
                throw new ArgumentException("Min value must be smaller than max value");

            MaxValue = maxValue;
            MinValue = minValue;
            this.arg = arg;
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
        public override string PrintHelpLine(CommandOptionsBase commandOptions) =>
            ComposeSentence(arg.CommandOption.LongName);

        /// <inheritdoc />
        public override IEnumerable<OptionRequirementError> ValidateOptions(
            CommandOptionsBase commandOptions,
            IEnumerable<ParsedOption> parsedOptions)
        {
            if (!TryFindParsedOption(parsedOptions, arg.CommandOption, out var parsedOption))
                return [];

            return arg.Value! >= MinValue && arg.Value! <= MaxValue
                ? []
                : [new OptionRequirementError(ComposeSentence(parsedOption!.ParsedName))];
        }

        // Helpers.
        private string ComposeSentence(string optName) =>
            string.Create(CultureInfo.InvariantCulture, $"{NameArg(arg, optName)} has value in range [{MinValue}, {MaxValue}].");
    }
}