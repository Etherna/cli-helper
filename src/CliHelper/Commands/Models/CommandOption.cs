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
using System.Text.RegularExpressions;

namespace Etherna.CliHelper.Commands.Models
{
    /// <summary>
    /// The definition of an option of a command: its names, and the args it requires. An option requiring no
    /// args, a flag, is a <see cref="CommandOption"/>. An option requiring args is a
    /// <see cref="CommandOption{T1}"/>, up to <see cref="CommandOption{T1, T2, T3, T4, T5}"/>, with the types of
    /// its args, or a <see cref="CommandEnumOption{TEnum}"/> requiring an arg of an enum type. The args are
    /// converted like the command arguments: by their <see cref="IParsable{TSelf}"/> implementation, with the
    /// invariant culture, and numbers without group separators. An arg that can't be converted is a mistake of
    /// the user.
    /// </summary>
    public class CommandOption
    {
        // Fields.
        private static readonly Regex longNameRegex = new("^--[A-Za-z0-9-]+$");
        private static readonly Regex shortNameRegex = new("^-[A-Za-z0-9]$");
        private readonly Action<string[], OptionArgConverter> invoke;

        // Constructors.
        /// <summary>
        /// Define an option requiring no args, a flag.
        /// </summary>
        /// <param name="shortName">The short name, a dash and a letter or digit like <c>-n</c>, or null for
        /// none</param>
        /// <param name="longName">The long name, two dashes and letters, digits or dashes like <c>--name</c></param>
        /// <param name="description">The description of the option, in the help</param>
        /// <param name="onFound">Invoked when the option is found in the args</param>
        /// <exception cref="ArgumentException">A name is not valid</exception>
        public CommandOption(
            string? shortName,
            string longName,
            string description,
            Action onFound)
            : this(shortName, longName, description, [], (_, _) => onFound())
        { }

        private protected CommandOption(
            string? shortName,
            string longName,
            string description,
            Type[] requiredArgTypes,
            Action<string[], OptionArgConverter> invoke)
        {
            if (shortName is not null && !shortNameRegex.IsMatch(shortName))
                throw new ArgumentException("Invalid short option name");

            if (!longNameRegex.IsMatch(longName))
                throw new ArgumentException("Invalid long option name");

            Description = description;
            LongName = longName;
            RequiredArgTypes = requiredArgTypes;
            ShortName = shortName;
            this.invoke = invoke;
        }

        // Properties.
        /// <summary>
        /// The description of the option, in the help.
        /// </summary>
        public string Description { get; }
        /// <summary>
        /// The long name of the option, like <c>--name</c>.
        /// </summary>
        public string LongName { get; }
        /// <summary>
        /// The types of the args the option requires, one per arg, in their order.
        /// </summary>
        public IEnumerable<Type> RequiredArgTypes { get; }
        /// <summary>
        /// The short name of the option, like <c>-n</c>, or null for none.
        /// </summary>
        public string? ShortName { get; }

        // Helpers.
        /// <summary>
        /// Invoke the option with its args, converted to their types.
        /// </summary>
        /// <param name="args">The args of the option, one per required type</param>
        /// <param name="converter">The converter of the args, reporting the ones that can't be converted</param>
        /// <exception cref="ArgumentException">An arg can't be converted. The message is meant for the
        /// user</exception>
        internal void Invoke(string[] args, OptionArgConverter converter) => invoke(args, converter);
    }

    /// <summary>
    /// The definition of an option of a command requiring one arg.
    /// </summary>
    /// <typeparam name="T1">The type of the arg</typeparam>
    /// <param name="shortName">The short name, like <c>-n</c>, or null for none</param>
    /// <param name="longName">The long name, like <c>--name</c></param>
    /// <param name="description">The description of the option, in the help</param>
    /// <param name="onFound">Invoked with the arg converted, when the option is found in the args</param>
    public sealed class CommandOption<T1>(
        string? shortName,
        string longName,
        string description,
        Action<T1> onFound)
        : CommandOption(
            shortName,
            longName,
            description,
            [typeof(T1)],
            (args, converter) => onFound(converter.Convert<T1>(args[0])))
        where T1 : IParsable<T1>;

    /// <summary>
    /// The definition of an option of a command requiring two args.
    /// </summary>
    /// <typeparam name="T1">The type of the first arg</typeparam>
    /// <typeparam name="T2">The type of the second arg</typeparam>
    /// <param name="shortName">The short name, like <c>-n</c>, or null for none</param>
    /// <param name="longName">The long name, like <c>--name</c></param>
    /// <param name="description">The description of the option, in the help</param>
    /// <param name="onFound">Invoked with the args converted, when the option is found in the args</param>
    public sealed class CommandOption<T1, T2>(
        string? shortName,
        string longName,
        string description,
        Action<T1, T2> onFound)
        : CommandOption(
            shortName,
            longName,
            description,
            [typeof(T1), typeof(T2)],
            (args, converter) => onFound(
                converter.Convert<T1>(args[0]),
                converter.Convert<T2>(args[1])))
        where T1 : IParsable<T1>
        where T2 : IParsable<T2>;

    /// <summary>
    /// The definition of an option of a command requiring three args.
    /// </summary>
    /// <typeparam name="T1">The type of the first arg</typeparam>
    /// <typeparam name="T2">The type of the second arg</typeparam>
    /// <typeparam name="T3">The type of the third arg</typeparam>
    /// <param name="shortName">The short name, like <c>-n</c>, or null for none</param>
    /// <param name="longName">The long name, like <c>--name</c></param>
    /// <param name="description">The description of the option, in the help</param>
    /// <param name="onFound">Invoked with the args converted, when the option is found in the args</param>
    public sealed class CommandOption<T1, T2, T3>(
        string? shortName,
        string longName,
        string description,
        Action<T1, T2, T3> onFound)
        : CommandOption(
            shortName,
            longName,
            description,
            [typeof(T1), typeof(T2), typeof(T3)],
            (args, converter) => onFound(
                converter.Convert<T1>(args[0]),
                converter.Convert<T2>(args[1]),
                converter.Convert<T3>(args[2])))
        where T1 : IParsable<T1>
        where T2 : IParsable<T2>
        where T3 : IParsable<T3>;

    /// <summary>
    /// The definition of an option of a command requiring four args.
    /// </summary>
    /// <typeparam name="T1">The type of the first arg</typeparam>
    /// <typeparam name="T2">The type of the second arg</typeparam>
    /// <typeparam name="T3">The type of the third arg</typeparam>
    /// <typeparam name="T4">The type of the fourth arg</typeparam>
    /// <param name="shortName">The short name, like <c>-n</c>, or null for none</param>
    /// <param name="longName">The long name, like <c>--name</c></param>
    /// <param name="description">The description of the option, in the help</param>
    /// <param name="onFound">Invoked with the args converted, when the option is found in the args</param>
    public sealed class CommandOption<T1, T2, T3, T4>(
        string? shortName,
        string longName,
        string description,
        Action<T1, T2, T3, T4> onFound)
        : CommandOption(
            shortName,
            longName,
            description,
            [typeof(T1), typeof(T2), typeof(T3), typeof(T4)],
            (args, converter) => onFound(
                converter.Convert<T1>(args[0]),
                converter.Convert<T2>(args[1]),
                converter.Convert<T3>(args[2]),
                converter.Convert<T4>(args[3])))
        where T1 : IParsable<T1>
        where T2 : IParsable<T2>
        where T3 : IParsable<T3>
        where T4 : IParsable<T4>;

    /// <summary>
    /// The definition of an option of a command requiring five args.
    /// </summary>
    /// <typeparam name="T1">The type of the first arg</typeparam>
    /// <typeparam name="T2">The type of the second arg</typeparam>
    /// <typeparam name="T3">The type of the third arg</typeparam>
    /// <typeparam name="T4">The type of the fourth arg</typeparam>
    /// <typeparam name="T5">The type of the fifth arg</typeparam>
    /// <param name="shortName">The short name, like <c>-n</c>, or null for none</param>
    /// <param name="longName">The long name, like <c>--name</c></param>
    /// <param name="description">The description of the option, in the help</param>
    /// <param name="onFound">Invoked with the args converted, when the option is found in the args</param>
    public sealed class CommandOption<T1, T2, T3, T4, T5>(
        string? shortName,
        string longName,
        string description,
        Action<T1, T2, T3, T4, T5> onFound)
        : CommandOption(
            shortName,
            longName,
            description,
            [typeof(T1), typeof(T2), typeof(T3), typeof(T4), typeof(T5)],
            (args, converter) => onFound(
                converter.Convert<T1>(args[0]),
                converter.Convert<T2>(args[1]),
                converter.Convert<T3>(args[2]),
                converter.Convert<T4>(args[3]),
                converter.Convert<T5>(args[4])))
        where T1 : IParsable<T1>
        where T2 : IParsable<T2>
        where T3 : IParsable<T3>
        where T4 : IParsable<T4>
        where T5 : IParsable<T5>;
}
