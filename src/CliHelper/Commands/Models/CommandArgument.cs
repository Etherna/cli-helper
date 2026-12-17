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
using System.Text.RegularExpressions;

namespace Etherna.CliHelper.Commands.Models
{
    /// <summary>
    /// The definition of an argument of a command: its name, the type of its values, how many values it takes,
    /// and the values found in the args. The arguments follow the commands path and its options in the args, in
    /// the order they are declared. An argument is defined as a <see cref="CommandArgument{TValue}"/>, a
    /// <see cref="CommandEnumArgument{TEnum}"/> with values of an enum type, or a
    /// <see cref="CommandConvertedArgument{TValue}"/> with values the application converts, declared as a
    /// property of its <see cref="CommandArgumentsBase"/>, holding a single instance.
    /// The help and the errors name the values of an argument by their type, unless the argument names them with
    /// <see cref="ValueName"/>, like
    /// <c>new("RESOURCE_REF", "Reference of the resource") { ValueName = "reference" }</c>.
    /// </summary>
    public abstract class CommandArgument
    {
        // Fields.
        private readonly string _valueName;
        private static readonly Regex nameRegex = new("^[A-Z][A-Z0-9_]*$");
        private static readonly Regex valueNameRegex = new("^[a-z][a-z0-9-]*$");

        // Constructor.
        private protected CommandArgument(
            string name,
            string description,
            Type valueType,
            bool isOptional,
            bool isVariadic,
            string declarationFilePath,
            int declarationLine)
        {
            if (!nameRegex.IsMatch(name))
                throw new ArgumentException("Invalid argument name");

            _valueName = valueType.Name.ToLowerInvariant();
            DeclarationFilePath = declarationFilePath;
            DeclarationLine = declarationLine;
            Description = description;
            IsOptional = isOptional;
            IsVariadic = isVariadic;
            Name = name;
            ValueType = valueType;
        }

        // Properties.
        /// <summary>
        /// The description of the argument, in the help.
        /// </summary>
        public string Description { get; }
        /// <summary>
        /// Whether the argument is found in the args, with at least one value.
        /// </summary>
        public bool IsFound { get; private set; }
        /// <summary>
        /// Whether the argument can be omitted: only optional arguments can follow it.
        /// </summary>
        public bool IsOptional { get; }
        /// <summary>
        /// Whether the argument takes all the remaining args as its values, at least one when it is not
        /// optional: it can only be the last argument.
        /// </summary>
        public bool IsVariadic { get; }
        /// <summary>
        /// The name of the argument, like <c>OUTPUT_DIR</c>.
        /// </summary>
        public string Name { get; }
        /// <summary>
        /// The name of the values of the argument, as the help and the errors show them:
        /// <c>RESOURCE_REF reference</c>, <c>'x' is not valid for RESOURCE_REF reference.</c> It is the name of
        /// their type, lowercased, unless the argument sets it, as lowercase letters, digits and dashes starting
        /// with a letter.
        /// </summary>
        /// <exception cref="ArgumentException">The name set is not valid</exception>
        public string ValueName
        {
            get => _valueName;
            init
            {
                ArgumentNullException.ThrowIfNull(value);
                if (!valueNameRegex.IsMatch(value))
                    throw new ArgumentException("Invalid value name");

                _valueName = value;
            }
        }
        /// <summary>
        /// The type of the values of the argument.
        /// </summary>
        public Type ValueType { get; }

        // Internal properties.
        /// <summary>
        /// The values the argument can take, as the help lists them, or null when it can take any value of its
        /// type. Only an argument with values of an enum type lists them: the names of the enum.
        /// </summary>
        internal virtual IReadOnlyList<string>? AllowedValues => null;
        /// <summary>
        /// The file declaring the argument.
        /// </summary>
        internal string DeclarationFilePath { get; }
        /// <summary>
        /// The line declaring the argument, giving its position among the arguments.
        /// </summary>
        internal int DeclarationLine { get; }

        // Protected helpers.
        /// <summary>
        /// Convert a value of the argument found in the args, and keep it.
        /// </summary>
        /// <exception cref="CommandLineException">The value can't be converted. The message is meant for the
        /// user</exception>
        private protected abstract void ConvertValue(string value, string commandPathNames);

        /// <summary>
        /// The error for a value of the argument that can't be converted, a mistake of the user.
        /// </summary>
        private protected CommandLineException NotConvertible(string value, string commandPathNames) =>
            new($"{commandPathNames}: '{value}' is not valid for {Name} {ValueName}.");

        // Helpers.
        /// <summary>
        /// Convert a value of the argument found in the args, and keep it.
        /// </summary>
        /// <exception cref="CommandLineException">The value can't be converted. The message is meant for the
        /// user</exception>
        internal void ParseValue(string value, string commandPathNames)
        {
            ConvertValue(value, commandPathNames);
            IsFound = true;
        }
    }

    /// <summary>
    /// The definition of an argument of a command, with values of type <typeparamref name="TValue"/>. The values
    /// are converted by their <see cref="IParsable{TSelf}"/> implementation, with the invariant culture, and
    /// numbers without group separators: <c>1,5</c> is not a valid <see cref="double"/>, rather than 15, like it
    /// is not a valid <see cref="int"/>. A value that can't be converted is a mistake of the user.
    /// </summary>
    /// <typeparam name="TValue">The type of the values</typeparam>
    /// <param name="name">The name, uppercase letters, digits and underscores starting with a letter, like
    /// <c>OUTPUT_DIR</c>. Another name throws <see cref="ArgumentException"/></param>
    /// <param name="description">The description of the argument, in the help</param>
    /// <param name="isOptional">Whether the argument can be omitted. False by default</param>
    /// <param name="isVariadic">Whether the argument takes all the remaining args as its values. False by
    /// default</param>
    /// <param name="defaultValue">The value when the argument is not found in the args</param>
    /// <param name="declarationFilePath">The file declaring the argument, set by the compiler</param>
    /// <param name="declarationLine">The line declaring the argument, set by the compiler: the arguments take
    /// the args in the order of their lines</param>
    public sealed class CommandArgument<TValue>(
        string name,
        string description,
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
        where TValue : IParsable<TValue>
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
            if (!ValueConverter.TryConvert<TValue>(value, out var convertedValue))
                throw NotConvertible(value, commandPathNames);

            values.Add(convertedValue);
        }
    }
}
