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
    /// The definition of an option of a command requiring an arg of an enum type: one of its names, in any
    /// case, or the number of one of its values. A number the enum doesn't define, or a combination of flags, is
    /// a mistake of the user. The help lists the names of the enum, lowercased, under the description.
    /// </summary>
    /// <typeparam name="TEnum">The enum type of the arg</typeparam>
    /// <param name="shortName">The short name, like <c>-n</c>, or null for none</param>
    /// <param name="longName">The long name, like <c>--name</c></param>
    /// <param name="description">The description of the option, in the help</param>
    /// <param name="defaultValue">The value when the option is not found in the args</param>
    /// <param name="declarationFilePath">The file declaring the option, set by the compiler</param>
    /// <param name="declarationLine">The line declaring the option, set by the compiler</param>
    public sealed class CommandEnumOption<TEnum>(
        string? shortName,
        string longName,
        string description,
        TEnum defaultValue = default,
        [CallerFilePath] string declarationFilePath = "",
        [CallerLineNumber] int declarationLine = 0)
        : CommandOption(shortName, longName, description, [typeof(TEnum)], declarationFilePath, declarationLine),
            ICommandOptionArg<TEnum>
        where TEnum : struct, Enum
    {
        // Properties.
        /// <summary>
        /// The arg converted, when the option is found in the args, otherwise the default value.
        /// </summary>
        public TEnum Value { get; private set; } = defaultValue;
        /// <summary>
        /// The name of the value of the option, as the help and the errors show it, and as the help introduces
        /// the names of the enum: <c>--level severity</c>, <c>severity: low, medium, high</c>. It is the name of
        /// the enum type, lowercased, unless the option sets it, as lowercase letters, digits and dashes starting
        /// with a letter.
        /// </summary>
        /// <exception cref="ArgumentException">The name set is not valid</exception>
        public string ValueName
        {
            get => ArgNames[0];
            init => SetArgNames([value]);
        }
        CommandOption ICommandOptionArg<TEnum>.CommandOption => this;
        int ICommandOptionArg<TEnum>.Position => 1;

        // Internal properties.
        /// <summary>
        /// The names of the enum, lowercased: the parse accepts them in any case.
        /// </summary>
        internal override IReadOnlyList<string> AllowedArgValues =>
            [.. Enum.GetNames<TEnum>().Select(n => n.ToLowerInvariant())];

        // Protected helpers.
        private protected override void ConvertArgs(string[] args, OptionArgConverter converter) =>
            Value = converter.ConvertEnum<TEnum>(args[0], ValueName);
    }
}
