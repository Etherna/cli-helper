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
using System.Runtime.CompilerServices;

namespace Etherna.CliHelper.Commands.Models
{
    /// <summary>
    /// The definition of an argument of a command, with values the application converts, to a type with no
    /// <see cref="IParsable{TSelf}"/> implementation or with a conversion of its own. The conversion runs while
    /// the args are parsed, before any command is executed: an <see cref="ArgumentException"/> it throws for a
    /// value it can't convert reaches the user as a <see cref="CommandLineException"/>, like the errors of the
    /// library, after the commands path.
    /// </summary>
    /// <typeparam name="TValue">The type of the converted values</typeparam>
    /// <param name="name">The name, uppercase letters, digits and underscores starting with a letter, like
    /// <c>OUTPUT_DIR</c>. Another name throws <see cref="ArgumentException"/></param>
    /// <param name="description">The description of the argument, in the help</param>
    /// <param name="convert">Converts a value, throwing <see cref="ArgumentException"/> with a message meant for
    /// the user when it can't</param>
    /// <param name="isOptional">Whether the argument can be omitted. False by default</param>
    /// <param name="isVariadic">Whether the argument takes all the remaining args as its values. False by
    /// default</param>
    /// <param name="defaultValue">The value when the argument is not found in the args</param>
    /// <param name="declarationFilePath">The file declaring the argument, set by the compiler</param>
    /// <param name="declarationLine">The line declaring the argument, set by the compiler</param>
    public sealed class CommandConvertedArgument<TValue>(
        string name,
        string description,
        Func<string, TValue> convert,
        bool isOptional = false,
        bool isVariadic = false,
        TValue? defaultValue = default,
        [CallerFilePath] string declarationFilePath = "",
        [CallerLineNumber] int declarationLine = 0)
        : CommandArgument(
            name,
            description,
            typeof(TValue),
            isOptional,
            isVariadic,
            declarationFilePath,
            declarationLine),
            ICommandArgumentValues<TValue>
    {
        // Fields.
        private readonly List<TValue> values = [];

        // Properties.
        /// <summary>
        /// The value converted, when the argument is found in the args, otherwise the default value. The first
        /// one of a variadic argument.
        /// </summary>
        public TValue? Value => values.Count != 0 ? values[0] : defaultValue;
        /// <summary>
        /// The values converted, in their order: one, or all the remaining args of a variadic argument. None
        /// when the argument is not found in the args.
        /// </summary>
        public IReadOnlyList<TValue> Values => values;
        CommandArgument ICommandArgumentValues<TValue>.Argument => this;

        // Protected helpers.
        private protected override void ConvertValue(string value, string commandPathNames)
        {
            try
            {
                values.Add(convert(value));
            }
            catch (ArgumentException e)
            {
                throw new CommandLineException($"{commandPathNames}: {e.Message}", e);
            }
        }
    }
}
