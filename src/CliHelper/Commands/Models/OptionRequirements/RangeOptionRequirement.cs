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

namespace Etherna.CliHelper.Commands.Models.OptionRequirements
{
    /// <summary>
    /// Requires the arg of an option to be a number in a range, bounds included.
    /// </summary>
    public class RangeOptionRequirement : OptionRequirementBase
    {
        // Constructor.
        /// <summary>
        /// Require the arg of an option to be a number in a range, bounds included.
        /// </summary>
        /// <param name="optionsName">The name of the option, short or long</param>
        /// <param name="minValue">The min value, included</param>
        /// <param name="maxValue">The max value, included</param>
        /// <exception cref="ArgumentException">The min value is not lower than the max value</exception>
        public RangeOptionRequirement(string optionsName,
            double minValue,
            double maxValue) : base([optionsName])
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
        public override string PrintHelpLine(CommandOptionsBase commandOptions)
        {
            ArgumentNullException.ThrowIfNull(commandOptions);
            
            return ComposeSentence(commandOptions.FindOptionByName(OptionsNames.First()).LongName);
        }

        /// <inheritdoc />
        public override IEnumerable<OptionRequirementError> ValidateOptions(
            CommandOptionsBase commandOptions,
            IEnumerable<ParsedOption> parsedOptions)
        {
            var optName = OptionsNames.First();
            
            if (!TryFindParsedOption(parsedOptions, optName, out var parsedOption))
                return [];

            if (!double.TryParse(parsedOption!.ParsedArgs.First(), NumberStyles.Float, CultureInfo.InvariantCulture, out var doubleArg))
                return [new OptionRequirementError(
                    $"Invalid argument value: {parsedOption.ParsedName} {parsedOption.ParsedArgs.First()}")];

            return doubleArg >= MinValue && doubleArg <= MaxValue
                ? []
                : [new OptionRequirementError(ComposeSentence(parsedOption.ParsedName))];
        }

        // Helpers.
        private string ComposeSentence(string optName) =>
            string.Create(CultureInfo.InvariantCulture, $"{optName} has value in range [{MinValue}, {MaxValue}].");
    }
}