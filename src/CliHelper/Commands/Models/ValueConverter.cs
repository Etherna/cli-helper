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
using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace Etherna.CliHelper.Commands.Models
{
    /// <summary>
    /// Converts the values found in the args, of the options and of the arguments, to their types: by their
    /// <see cref="IParsable{TSelf}"/> implementation, with the invariant culture, or by their names and numbers
    /// for the enums.
    /// </summary>
    internal static class ValueConverter
    {
        // Methods.
        /// <summary>
        /// Try to convert a value. The floating point numbers refuse group separators: by default they convert
        /// the one of the invariant culture, so "1,5" would become 15, while the integers refuse it already.
        /// </summary>
        public static bool TryConvert<TValue>(string value, [MaybeNullWhen(false)] out TValue convertedValue)
            where TValue : IParsable<TValue>
        {
            var isFloatingPoint =
                typeof(TValue) == typeof(decimal) ||
                typeof(TValue) == typeof(double) ||
                typeof(TValue) == typeof(float) ||
                typeof(TValue) == typeof(Half);
            if (isFloatingPoint &&
                value.Contains(CultureInfo.InvariantCulture.NumberFormat.NumberGroupSeparator, StringComparison.Ordinal))
            {
                convertedValue = default;
                return false;
            }

            return TValue.TryParse(value, CultureInfo.InvariantCulture, out convertedValue);
        }

        /// <summary>
        /// Try to convert a value to an enum: one of its names, in any case, or the number of one of its
        /// values. A number the enum doesn't define is not valid, and neither is a combination of flags.
        /// </summary>
        public static bool TryConvertEnum<TEnum>(string value, out TEnum convertedValue)
            where TEnum : struct, Enum =>
            Enum.TryParse(value, ignoreCase: true, out convertedValue) && Enum.IsDefined(convertedValue);
    }
}
