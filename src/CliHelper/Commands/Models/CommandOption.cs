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
using System.Text.RegularExpressions;

namespace Etherna.CliHelper.Commands.Models
{
    /// <summary>
    /// The definition of an option of a command: its names, the args it requires, and whether it is found in the
    /// args. An option requiring no args, a flag, is a <see cref="CommandOption"/>. An option requiring args is a
    /// <see cref="CommandOption{T1}"/>, up to <see cref="CommandOption{T1, T2, T3, T4, T5}"/>, with the types of
    /// its args, a <see cref="CommandEnumOption{TEnum}"/> requiring an arg of an enum type, or a
    /// <see cref="CommandConvertedOption{TValue}"/> requiring an arg the application converts. The args are
    /// converted like the command arguments: by their <see cref="IParsable{TSelf}"/> implementation, with the
    /// invariant culture, and numbers without group separators. An arg that can't be converted is a mistake of
    /// the user. An option is declared as a property of its <see cref="CommandOptionsBase"/>, holding a single
    /// instance, like <c>public CommandOption Shout { get; } = new("-s", "--shout", "Greet in uppercase");</c>
    /// The help and the errors name the args of an option by their types, unless the option names them with
    /// <see cref="ArgNames"/>, like <c>new(null, "--times", "Times to greet") { ArgNames = ["count"] }</c>.
    /// </summary>
    public class CommandOption
    {
        // Fields.
        private readonly string[] _argNames;
        private static readonly Regex argNameRegex = new("^[a-z][a-z0-9-]*$");
        private static readonly Regex longNameRegex = new("^--[A-Za-z0-9-]+$");
        // A dash followed by a digit is a value, like the negative number "-3": no short name is a digit.
        private static readonly Regex shortNameRegex = new("^-[A-Za-z]$");

        // Constructors.
        /// <summary>
        /// Define an option requiring no args, a flag.
        /// </summary>
        /// <param name="shortName">The short name, a dash and a letter like <c>-n</c>, or null for none. Not a
        /// digit: a dash followed by a digit is a value, like the negative number <c>-3</c></param>
        /// <param name="longName">The long name, two dashes and letters, digits or dashes like <c>--name</c></param>
        /// <param name="description">The description of the option, in the help</param>
        /// <param name="declarationFilePath">The file declaring the option, set by the compiler</param>
        /// <param name="declarationLine">The line declaring the option, set by the compiler: the options are in
        /// the order of their lines</param>
        /// <exception cref="ArgumentException">A name is not valid</exception>
        public CommandOption(
            string? shortName,
            string longName,
            string description,
            [CallerFilePath] string declarationFilePath = "",
            [CallerLineNumber] int declarationLine = 0)
            : this(shortName, longName, description, [], declarationFilePath, declarationLine)
        { }

        private protected CommandOption(
            string? shortName,
            string longName,
            string description,
            Type[] requiredArgTypes,
            string declarationFilePath,
            int declarationLine)
        {
            if (shortName is not null && !shortNameRegex.IsMatch(shortName))
                throw new ArgumentException("Invalid short option name");

            if (!longNameRegex.IsMatch(longName))
                throw new ArgumentException("Invalid long option name");

            _argNames = [.. requiredArgTypes.Select(t => t.Name.ToLowerInvariant())];
            DeclarationFilePath = declarationFilePath;
            DeclarationLine = declarationLine;
            Description = description;
            LongName = longName;
            RequiredArgTypes = requiredArgTypes;
            ShortName = shortName;
        }

        // Properties.
        /// <summary>
        /// The names of the args the option requires, one per arg, in their order, as the help and the errors
        /// show them: <c>--times count</c>, <c>'two' is not valid for --times count.</c> They are the names of
        /// the types of the args, lowercased, unless the option sets them, as lowercase letters, digits and dashes
        /// starting with a letter.
        /// </summary>
        /// <exception cref="ArgumentException">The names set are not one per arg, or a name is not
        /// valid</exception>
        public IReadOnlyList<string> ArgNames
        {
            get => _argNames;
            init
            {
                ArgumentNullException.ThrowIfNull(value);
                if (value.Count != _argNames.Length)
                    throw new ArgumentException(
                        $"Option {LongName} requires {_argNames.Length} args, not {value.Count} arg names");
                if (!value.All(argNameRegex.IsMatch))
                    throw new ArgumentException("Invalid arg name");

                _argNames = [.. value];
            }
        }
        /// <summary>
        /// The description of the option, in the help.
        /// </summary>
        public string Description { get; }
        /// <summary>
        /// Whether the option is found in the args.
        /// </summary>
        public bool IsFound { get; private set; }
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

        // Internal properties.
        /// <summary>
        /// The values the arg of the option can take, as the help lists them, or null when it can take any value
        /// of its type. Only an option requiring an arg of an enum type lists them: the names of the enum.
        /// </summary>
        internal virtual IReadOnlyList<string>? AllowedArgValues => null;
        /// <summary>
        /// The file declaring the option.
        /// </summary>
        internal string DeclarationFilePath { get; }
        /// <summary>
        /// The line declaring the option, giving its order among the options.
        /// </summary>
        internal int DeclarationLine { get; }

        // Protected helpers.
        /// <summary>
        /// Convert the args of the option found in the args, and keep them. A flag has none. The converter names
        /// each arg as <see cref="ArgNames"/> does.
        /// </summary>
        /// <exception cref="ArgumentException">An arg can't be converted. The message is meant for the
        /// user</exception>
        private protected virtual void ConvertArgs(string[] args, OptionArgConverter converter) { }

        // Helpers.
        /// <summary>
        /// Set the option as found in the args, with its args converted to their types.
        /// </summary>
        /// <param name="args">The args of the option, one per required type</param>
        /// <param name="converter">The converter of the args, reporting the ones that can't be converted</param>
        /// <exception cref="ArgumentException">An arg can't be converted. The message is meant for the
        /// user</exception>
        internal void SetFound(string[] args, OptionArgConverter converter)
        {
            ConvertArgs(args, converter);
            IsFound = true;
        }
    }

    /// <summary>
    /// The definition of an option of a command requiring one arg. A value requirement references the option
    /// itself, like <c>new MinValueOptionRequirement&lt;int&gt;(Times, 1)</c>.
    /// </summary>
    /// <typeparam name="T1">The type of the arg</typeparam>
    /// <param name="shortName">The short name, like <c>-n</c>, or null for none</param>
    /// <param name="longName">The long name, like <c>--name</c></param>
    /// <param name="description">The description of the option, in the help</param>
    /// <param name="defaultValue">The value when the option is not found in the args</param>
    /// <param name="declarationFilePath">The file declaring the option, set by the compiler</param>
    /// <param name="declarationLine">The line declaring the option, set by the compiler</param>
    public sealed class CommandOption<T1>(
        string? shortName,
        string longName,
        string description,
        T1? defaultValue = default,
        [CallerFilePath] string declarationFilePath = "",
        [CallerLineNumber] int declarationLine = 0)
        : CommandOption(shortName, longName, description, [typeof(T1)], declarationFilePath, declarationLine),
            ICommandOptionArg<T1>
        where T1 : IParsable<T1>
    {
        // Properties.
        /// <summary>
        /// The arg converted, when the option is found in the args, otherwise the default value.
        /// </summary>
        public T1? Value { get; private set; } = defaultValue;
        CommandOption ICommandOptionArg<T1>.CommandOption => this;
        int ICommandOptionArg<T1>.Position => 1;

        // Protected helpers.
        private protected override void ConvertArgs(string[] args, OptionArgConverter converter) =>
            Value = converter.Convert<T1>(args[0], ArgNames[0]);
    }

    /// <summary>
    /// The definition of an option of a command requiring two args. A value requirement references one of
    /// them, like <c>new MaxValueOptionRequirement&lt;int&gt;(Range.Arg2, 10)</c>.
    /// </summary>
    /// <typeparam name="T1">The type of the first arg</typeparam>
    /// <typeparam name="T2">The type of the second arg</typeparam>
    /// <param name="shortName">The short name, like <c>-n</c>, or null for none</param>
    /// <param name="longName">The long name, like <c>--name</c></param>
    /// <param name="description">The description of the option, in the help</param>
    /// <param name="defaultValue">The args when the option is not found in the args</param>
    /// <param name="declarationFilePath">The file declaring the option, set by the compiler</param>
    /// <param name="declarationLine">The line declaring the option, set by the compiler</param>
    public sealed class CommandOption<T1, T2>(
        string? shortName,
        string longName,
        string description,
        (T1?, T2?) defaultValue = default,
        [CallerFilePath] string declarationFilePath = "",
        [CallerLineNumber] int declarationLine = 0)
        : CommandOption(
            shortName,
            longName,
            description,
            [typeof(T1), typeof(T2)],
            declarationFilePath,
            declarationLine)
        where T1 : IParsable<T1>
        where T2 : IParsable<T2>
    {
        // Properties.
        /// <summary>
        /// The first arg, for a requirement.
        /// </summary>
        public CommandOptionArg<T1> Arg1 => new(this, 1, () => Value.Item1);
        /// <summary>
        /// The second arg, for a requirement.
        /// </summary>
        public CommandOptionArg<T2> Arg2 => new(this, 2, () => Value.Item2);
        /// <summary>
        /// The args converted, when the option is found in the args, otherwise the default value.
        /// </summary>
        public (T1?, T2?) Value { get; private set; } = defaultValue;

        // Protected helpers.
        private protected override void ConvertArgs(string[] args, OptionArgConverter converter) =>
            Value = (
                converter.Convert<T1>(args[0], ArgNames[0]),
                converter.Convert<T2>(args[1], ArgNames[1]));
    }

    /// <summary>
    /// The definition of an option of a command requiring three args. A value requirement references one of
    /// them, like <c>new MaxValueOptionRequirement&lt;int&gt;(Range.Arg2, 10)</c>.
    /// </summary>
    /// <typeparam name="T1">The type of the first arg</typeparam>
    /// <typeparam name="T2">The type of the second arg</typeparam>
    /// <typeparam name="T3">The type of the third arg</typeparam>
    /// <param name="shortName">The short name, like <c>-n</c>, or null for none</param>
    /// <param name="longName">The long name, like <c>--name</c></param>
    /// <param name="description">The description of the option, in the help</param>
    /// <param name="defaultValue">The args when the option is not found in the args</param>
    /// <param name="declarationFilePath">The file declaring the option, set by the compiler</param>
    /// <param name="declarationLine">The line declaring the option, set by the compiler</param>
    public sealed class CommandOption<T1, T2, T3>(
        string? shortName,
        string longName,
        string description,
        (T1?, T2?, T3?) defaultValue = default,
        [CallerFilePath] string declarationFilePath = "",
        [CallerLineNumber] int declarationLine = 0)
        : CommandOption(
            shortName,
            longName,
            description,
            [typeof(T1), typeof(T2), typeof(T3)],
            declarationFilePath,
            declarationLine)
        where T1 : IParsable<T1>
        where T2 : IParsable<T2>
        where T3 : IParsable<T3>
    {
        // Properties.
        /// <summary>
        /// The first arg, for a requirement.
        /// </summary>
        public CommandOptionArg<T1> Arg1 => new(this, 1, () => Value.Item1);
        /// <summary>
        /// The second arg, for a requirement.
        /// </summary>
        public CommandOptionArg<T2> Arg2 => new(this, 2, () => Value.Item2);
        /// <summary>
        /// The third arg, for a requirement.
        /// </summary>
        public CommandOptionArg<T3> Arg3 => new(this, 3, () => Value.Item3);
        /// <summary>
        /// The args converted, when the option is found in the args, otherwise the default value.
        /// </summary>
        public (T1?, T2?, T3?) Value { get; private set; } = defaultValue;

        // Protected helpers.
        private protected override void ConvertArgs(string[] args, OptionArgConverter converter) =>
            Value = (
                converter.Convert<T1>(args[0], ArgNames[0]),
                converter.Convert<T2>(args[1], ArgNames[1]),
                converter.Convert<T3>(args[2], ArgNames[2]));
    }

    /// <summary>
    /// The definition of an option of a command requiring four args. A value requirement references one of
    /// them, like <c>new MaxValueOptionRequirement&lt;int&gt;(Range.Arg2, 10)</c>.
    /// </summary>
    /// <typeparam name="T1">The type of the first arg</typeparam>
    /// <typeparam name="T2">The type of the second arg</typeparam>
    /// <typeparam name="T3">The type of the third arg</typeparam>
    /// <typeparam name="T4">The type of the fourth arg</typeparam>
    /// <param name="shortName">The short name, like <c>-n</c>, or null for none</param>
    /// <param name="longName">The long name, like <c>--name</c></param>
    /// <param name="description">The description of the option, in the help</param>
    /// <param name="defaultValue">The args when the option is not found in the args</param>
    /// <param name="declarationFilePath">The file declaring the option, set by the compiler</param>
    /// <param name="declarationLine">The line declaring the option, set by the compiler</param>
    public sealed class CommandOption<T1, T2, T3, T4>(
        string? shortName,
        string longName,
        string description,
        (T1?, T2?, T3?, T4?) defaultValue = default,
        [CallerFilePath] string declarationFilePath = "",
        [CallerLineNumber] int declarationLine = 0)
        : CommandOption(
            shortName,
            longName,
            description,
            [typeof(T1), typeof(T2), typeof(T3), typeof(T4)],
            declarationFilePath,
            declarationLine)
        where T1 : IParsable<T1>
        where T2 : IParsable<T2>
        where T3 : IParsable<T3>
        where T4 : IParsable<T4>
    {
        // Properties.
        /// <summary>
        /// The first arg, for a requirement.
        /// </summary>
        public CommandOptionArg<T1> Arg1 => new(this, 1, () => Value.Item1);
        /// <summary>
        /// The second arg, for a requirement.
        /// </summary>
        public CommandOptionArg<T2> Arg2 => new(this, 2, () => Value.Item2);
        /// <summary>
        /// The third arg, for a requirement.
        /// </summary>
        public CommandOptionArg<T3> Arg3 => new(this, 3, () => Value.Item3);
        /// <summary>
        /// The fourth arg, for a requirement.
        /// </summary>
        public CommandOptionArg<T4> Arg4 => new(this, 4, () => Value.Item4);
        /// <summary>
        /// The args converted, when the option is found in the args, otherwise the default value.
        /// </summary>
        public (T1?, T2?, T3?, T4?) Value { get; private set; } = defaultValue;

        // Protected helpers.
        private protected override void ConvertArgs(string[] args, OptionArgConverter converter) =>
            Value = (
                converter.Convert<T1>(args[0], ArgNames[0]),
                converter.Convert<T2>(args[1], ArgNames[1]),
                converter.Convert<T3>(args[2], ArgNames[2]),
                converter.Convert<T4>(args[3], ArgNames[3]));
    }

    /// <summary>
    /// The definition of an option of a command requiring five args. A value requirement references one of
    /// them, like <c>new MaxValueOptionRequirement&lt;int&gt;(Range.Arg2, 10)</c>.
    /// </summary>
    /// <typeparam name="T1">The type of the first arg</typeparam>
    /// <typeparam name="T2">The type of the second arg</typeparam>
    /// <typeparam name="T3">The type of the third arg</typeparam>
    /// <typeparam name="T4">The type of the fourth arg</typeparam>
    /// <typeparam name="T5">The type of the fifth arg</typeparam>
    /// <param name="shortName">The short name, like <c>-n</c>, or null for none</param>
    /// <param name="longName">The long name, like <c>--name</c></param>
    /// <param name="description">The description of the option, in the help</param>
    /// <param name="defaultValue">The args when the option is not found in the args</param>
    /// <param name="declarationFilePath">The file declaring the option, set by the compiler</param>
    /// <param name="declarationLine">The line declaring the option, set by the compiler</param>
    public sealed class CommandOption<T1, T2, T3, T4, T5>(
        string? shortName,
        string longName,
        string description,
        (T1?, T2?, T3?, T4?, T5?) defaultValue = default,
        [CallerFilePath] string declarationFilePath = "",
        [CallerLineNumber] int declarationLine = 0)
        : CommandOption(
            shortName,
            longName,
            description,
            [typeof(T1), typeof(T2), typeof(T3), typeof(T4), typeof(T5)],
            declarationFilePath,
            declarationLine)
        where T1 : IParsable<T1>
        where T2 : IParsable<T2>
        where T3 : IParsable<T3>
        where T4 : IParsable<T4>
        where T5 : IParsable<T5>
    {
        // Properties.
        /// <summary>
        /// The first arg, for a requirement.
        /// </summary>
        public CommandOptionArg<T1> Arg1 => new(this, 1, () => Value.Item1);
        /// <summary>
        /// The second arg, for a requirement.
        /// </summary>
        public CommandOptionArg<T2> Arg2 => new(this, 2, () => Value.Item2);
        /// <summary>
        /// The third arg, for a requirement.
        /// </summary>
        public CommandOptionArg<T3> Arg3 => new(this, 3, () => Value.Item3);
        /// <summary>
        /// The fourth arg, for a requirement.
        /// </summary>
        public CommandOptionArg<T4> Arg4 => new(this, 4, () => Value.Item4);
        /// <summary>
        /// The fifth arg, for a requirement.
        /// </summary>
        public CommandOptionArg<T5> Arg5 => new(this, 5, () => Value.Item5);
        /// <summary>
        /// The args converted, when the option is found in the args, otherwise the default value.
        /// </summary>
        public (T1?, T2?, T3?, T4?, T5?) Value { get; private set; } = defaultValue;

        // Protected helpers.
        private protected override void ConvertArgs(string[] args, OptionArgConverter converter) =>
            Value = (
                converter.Convert<T1>(args[0], ArgNames[0]),
                converter.Convert<T2>(args[1], ArgNames[1]),
                converter.Convert<T3>(args[2], ArgNames[2]),
                converter.Convert<T4>(args[3], ArgNames[3]),
                converter.Convert<T5>(args[4], ArgNames[4]));
    }
}
