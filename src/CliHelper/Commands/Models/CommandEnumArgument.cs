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
    /// The definition of an argument of a command, with values of an enum type: one of its names, in any case,
    /// or the number of one of its values. A number the enum doesn't define, or a combination of flags, is a
    /// mistake of the user.
    /// </summary>
    /// <typeparam name="TEnum">The enum type of the values</typeparam>
    /// <param name="name">The name, uppercase letters, digits and underscores starting with a letter, like
    /// <c>OUTPUT_DIR</c>. Another name throws <see cref="ArgumentException"/></param>
    /// <param name="description">The description of the argument, in the help</param>
    /// <param name="onFound">Invoked with each value of the argument found in the args, converted</param>
    /// <param name="isOptional">Whether the argument can be omitted. False by default</param>
    /// <param name="isVariadic">Whether the argument takes all the remaining args as its values. False by
    /// default</param>
    public sealed class CommandEnumArgument<TEnum>(
        string name,
        string description,
        Action<TEnum> onFound,
        bool isOptional = false,
        bool isVariadic = false)
        : CommandArgument(name, description, typeof(TEnum), isOptional, isVariadic)
        where TEnum : struct, Enum
    {
        // Helpers.
        internal override void ParseValue(string value, string commandPathNames)
        {
            if (!ValueConverter.TryConvertEnum<TEnum>(value, out var parsedValue))
                throw NotConvertible(value, commandPathNames);

            onFound(parsedValue);
        }
    }
}
