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
using System.Linq;
using System.Runtime.CompilerServices;

namespace Etherna.CliHelper.Commands.Models
{
    /// <summary>
    /// The definition of an argument of a command, with values of an enum type: one of its names, in any case,
    /// or the number of one of its values. A number the enum doesn't define, or a combination of flags, is a
    /// mistake of the user. The help lists the names of the enum, lowercased, under the description.
    /// </summary>
    /// <typeparam name="TEnum">The enum type of the values</typeparam>
    /// <param name="name">The name, uppercase letters, digits and underscores starting with a letter, like
    /// <c>OUTPUT_DIR</c>. Another name throws <see cref="ArgumentException"/></param>
    /// <param name="description">The description of the argument, in the help</param>
    /// <param name="isOptional">Whether the argument can be omitted. False by default</param>
    /// <param name="isVariadic">Whether the argument takes all the remaining args as its values. False by
    /// default</param>
    /// <param name="defaultValue">The value when the argument is not found in the args</param>
    /// <param name="declarationFilePath">The file declaring the argument, set by the compiler</param>
    /// <param name="declarationLine">The line declaring the argument, set by the compiler</param>
    public sealed class CommandEnumArgument<TEnum>(
        string name,
        string description,
        bool isOptional = false,
        bool isVariadic = false,
        TEnum defaultValue = default,
        [CallerFilePath] string declarationFilePath = "",
        [CallerLineNumber] int declarationLine = 0)
        : CommandArgument(
            name,
            description,
            typeof(TEnum),
            isOptional,
            isVariadic,
            declarationFilePath,
            declarationLine),
            ICommandArgumentValues<TEnum>
        where TEnum : struct, Enum
    {
        // Fields.
        private readonly List<TEnum> values = [];

        // Properties.
        /// <summary>
        /// The value converted, when the argument is found in the args, otherwise the default value. The first
        /// one of a variadic argument.
        /// </summary>
        public TEnum Value => values.Count != 0 ? values[0] : defaultValue;
        /// <summary>
        /// The values converted, in their order: one, or all the remaining args of a variadic argument. None
        /// when the argument is not found in the args.
        /// </summary>
        public IReadOnlyList<TEnum> Values => values;
        CommandArgument ICommandArgumentValues<TEnum>.Argument => this;

        // Internal properties.
        /// <summary>
        /// The names of the enum, lowercased: the parse accepts them in any case.
        /// </summary>
        internal override IReadOnlyList<string> AllowedValues =>
            [.. Enum.GetNames<TEnum>().Select(n => n.ToLowerInvariant())];

        // Protected helpers.
        private protected override void ConvertValue(string value, string commandPathNames)
        {
            if (!ValueConverter.TryConvertEnum<TEnum>(value, out var convertedValue))
                throw NotConvertible(value, commandPathNames);

            values.Add(convertedValue);
        }
    }
}
