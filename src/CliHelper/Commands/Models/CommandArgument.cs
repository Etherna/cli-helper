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
using System.Globalization;
using System.Text.RegularExpressions;

namespace Etherna.CliHelper.Commands.Models
{
    /// <summary>
    /// The definition of an argument of a command: its name, the type of its values, and how many values it
    /// takes. The arguments follow the commands path and its options in the args, in the order they are defined.
    /// An argument is defined as a <see cref="CommandArgument{TValue}"/>.
    /// </summary>
    public abstract class CommandArgument
    {
        // Fields.
        private static readonly Regex nameRegex = new("^[A-Z][A-Z0-9_]*$");

        // Constructor.
        private protected CommandArgument(
            string name,
            string description,
            Type valueType,
            bool isOptional,
            bool isVariadic)
        {
            if (!nameRegex.IsMatch(name))
                throw new ArgumentException("Invalid argument name");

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
        /// The type of the values of the argument, in the help.
        /// </summary>
        public Type ValueType { get; }

        // Helpers.
        /// <summary>
        /// Convert a value of the argument found in the args, and pass it on.
        /// </summary>
        /// <exception cref="ArgumentException">The value can't be converted. The message is meant for the
        /// user</exception>
        internal abstract void ParseValue(string value, string commandPathNames);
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
    /// <param name="onFound">Invoked with each value of the argument found in the args, converted</param>
    /// <param name="isOptional">Whether the argument can be omitted. False by default</param>
    /// <param name="isVariadic">Whether the argument takes all the remaining args as its values. False by
    /// default</param>
    public sealed class CommandArgument<TValue>(
        string name,
        string description,
        Action<TValue> onFound,
        bool isOptional = false,
        bool isVariadic = false)
        : CommandArgument(name, description, typeof(TValue), isOptional, isVariadic)
        where TValue : IParsable<TValue>
    {
        // Fields.
        // The floating point numbers convert the group separator of the invariant culture by default: "1,5" would
        // become 15. The integers refuse it already.
        private static readonly bool isFloatingPoint =
            typeof(TValue) == typeof(decimal) ||
            typeof(TValue) == typeof(double) ||
            typeof(TValue) == typeof(float) ||
            typeof(TValue) == typeof(Half);

        // Properties.
        /// <summary>
        /// Invoked with each value of the argument found in the args, converted.
        /// </summary>
        public Action<TValue> OnFound { get; } = onFound;

        // Helpers.
        internal override void ParseValue(string value, string commandPathNames)
        {
            var groupSeparator = CultureInfo.InvariantCulture.NumberFormat.NumberGroupSeparator;
            if ((isFloatingPoint && value.Contains(groupSeparator, StringComparison.Ordinal)) ||
                !TValue.TryParse(value, CultureInfo.InvariantCulture, out var parsedValue))
                throw new ArgumentException(
                    $"{commandPathNames}: '{value}' is not a valid {ValueType.Name.ToLowerInvariant()} for {Name}.");

            OnFound(parsedValue);
        }
    }
}
