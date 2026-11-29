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

namespace Etherna.CliHelper.Commands.Models
{
    /// <summary>
    /// Converts the args of an option found in the args to their types, with <see cref="ValueConverter"/>. An arg
    /// that can't be converted is a mistake of the user, reported with the name of the option as found in the
    /// args.
    /// </summary>
    /// <param name="optName">The name of the option, as found in the args</param>
    /// <param name="errorPrefix">The start of the error messages: the commands path and a colon, or empty when
    /// the options are parsed out of a path</param>
    internal sealed class OptionArgConverter(
        string optName,
        string errorPrefix)
    {
        // Methods.
        /// <exception cref="ArgumentException">The arg can't be converted. The message is meant for the
        /// user</exception>
        public TArg Convert<TArg>(string arg)
            where TArg : IParsable<TArg> =>
            ValueConverter.TryConvert<TArg>(arg, out var convertedArg)
                ? convertedArg
                : throw NotConvertible(arg, typeof(TArg));

        /// <exception cref="ArgumentException">The arg can't be converted. The message is meant for the
        /// user</exception>
        public TEnum ConvertEnum<TEnum>(string arg)
            where TEnum : struct, Enum =>
            ValueConverter.TryConvertEnum<TEnum>(arg, out var convertedArg)
                ? convertedArg
                : throw NotConvertible(arg, typeof(TEnum));

        // Helpers.
        private ArgumentException NotConvertible(string arg, Type argType) =>
            new($"{errorPrefix}'{arg}' is not a valid {argType.Name.ToLowerInvariant()} for {optName}.");
    }
}
