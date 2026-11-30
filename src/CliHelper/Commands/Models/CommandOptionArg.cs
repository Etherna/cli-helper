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
    /// One of the args of an option requiring more than one, like <c>Range.Arg2</c>: what a value requirement
    /// references to constrain it.
    /// </summary>
    /// <typeparam name="TArg">The type of the arg</typeparam>
    public sealed class CommandOptionArg<TArg> : ICommandOptionArg<TArg>
    {
        // Fields.
        private readonly Func<TArg?> getValue;

        // Constructor.
        internal CommandOptionArg(CommandOption option, int position, Func<TArg?> getValue)
        {
            CommandOption = option;
            Position = position;
            this.getValue = getValue;
        }

        // Properties.
        /// <inheritdoc />
        public CommandOption CommandOption { get; }
        /// <inheritdoc />
        public int Position { get; }
        /// <inheritdoc />
        public TArg? Value => getValue();
    }
}
