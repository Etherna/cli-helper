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
using System.Runtime.CompilerServices;

namespace Etherna.CliHelper.Commands.Models
{
    /// <summary>
    /// The definition of an option of a command requiring an arg the application converts, to a type with no
    /// <see cref="IParsable{TSelf}"/> implementation or with a conversion of its own. The conversion runs while
    /// the args are parsed, before any command is executed: an <see cref="ArgumentException"/> it throws for an
    /// arg it can't convert reaches the user as a <see cref="CommandLineException"/>, like the errors of the
    /// library, after the commands path.
    /// </summary>
    /// <typeparam name="TValue">The type of the converted arg</typeparam>
    /// <param name="shortName">The short name, like <c>-n</c>, or null for none</param>
    /// <param name="longName">The long name, like <c>--name</c></param>
    /// <param name="description">The description of the option, in the help</param>
    /// <param name="convert">Converts the arg, throwing <see cref="ArgumentException"/> with a message meant for
    /// the user when it can't</param>
    /// <param name="defaultValue">The value when the option is not found in the args</param>
    /// <param name="declarationFilePath">The file declaring the option, set by the compiler</param>
    /// <param name="declarationLine">The line declaring the option, set by the compiler</param>
    public sealed class CommandConvertedOption<TValue>(
        string? shortName,
        string longName,
        string description,
        Func<string, TValue> convert,
        TValue? defaultValue = default,
        [CallerFilePath] string declarationFilePath = "",
        [CallerLineNumber] int declarationLine = 0)
        : CommandOption(shortName, longName, description, [typeof(TValue)], declarationFilePath, declarationLine),
            ICommandOptionArg<TValue>
    {
        // Properties.
        /// <summary>
        /// The arg converted, when the option is found in the args, otherwise the default value.
        /// </summary>
        public TValue? Value { get; private set; } = defaultValue;
        /// <summary>
        /// The name of the value of the option, as the help shows it, <c>--ttl days</c>, and the error for a
        /// missing arg. It is the name of its type, lowercased, unless the option sets it, as lowercase letters,
        /// digits and dashes starting with a letter.
        /// </summary>
        /// <exception cref="ArgumentException">The name set is not valid</exception>
        public string ValueName
        {
            get => ArgNames[0];
            init => SetArgNames([value]);
        }
        CommandOption ICommandOptionArg<TValue>.CommandOption => this;
        int ICommandOptionArg<TValue>.Position => 1;

        // Protected helpers.
        private protected override void ConvertArgs(string[] args, OptionArgConverter converter) =>
            Value = converter.ConvertWith(args[0], convert);
    }
}
