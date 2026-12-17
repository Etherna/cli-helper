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
    /// Converts the args of an option found in the args to their types, with <see cref="ValueConverter"/> or with
    /// a conversion of the application. An arg that can't be converted is a mistake of the user, reported after
    /// the commands path.
    /// </summary>
    /// <param name="optName">The name of the option, as found in the args</param>
    /// <param name="errorPrefix">The start of the error messages: the commands path and a colon, or empty when
    /// the options are parsed out of a path</param>
    internal sealed class OptionArgConverter(
        string optName,
        string errorPrefix)
    {
        // Methods.
        /// <param name="arg">The arg to convert</param>
        /// <param name="argName">The name of the arg, as the help shows it</param>
        /// <exception cref="CommandLineException">The arg can't be converted. The message is meant for the
        /// user</exception>
        public TArg Convert<TArg>(string arg, string argName)
            where TArg : IParsable<TArg> =>
            ValueConverter.TryConvert<TArg>(arg, out var convertedArg)
                ? convertedArg
                : throw NotConvertible(arg, argName);

        /// <param name="arg">The arg to convert</param>
        /// <param name="argName">The name of the arg, as the help shows it</param>
        /// <exception cref="CommandLineException">The arg can't be converted. The message is meant for the
        /// user</exception>
        public TEnum ConvertEnum<TEnum>(string arg, string argName)
            where TEnum : struct, Enum =>
            ValueConverter.TryConvertEnum<TEnum>(arg, out var convertedArg)
                ? convertedArg
                : throw NotConvertible(arg, argName);

        /// <summary>
        /// Convert an arg with a conversion of the application, which reports the arg it can't convert.
        /// </summary>
        /// <exception cref="CommandLineException">The arg can't be converted. The message is the one of the
        /// conversion, after the commands path</exception>
        public TArg ConvertWith<TArg>(string arg, Func<string, TArg> convert)
        {
            try
            {
                return convert(arg);
            }
            catch (ArgumentException e)
            {
                throw new CommandLineException(errorPrefix + e.Message, e);
            }
        }

        // Helpers.
        private CommandLineException NotConvertible(string arg, string argName) =>
            new($"{errorPrefix}'{arg}' is not valid for {optName} {argName}.");
    }
}
