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

namespace Etherna.CliHelper.Commands.Models
{
    /// <summary>
    /// A typed arg of an option, which a value requirement references: an option requiring one arg, or one of
    /// the args of an option requiring more, like <c>Range.Arg2</c>.
    /// </summary>
    /// <typeparam name="TArg">The type of the arg</typeparam>
    public interface ICommandOptionArg<TArg>
    {
        // Properties.
        /// <summary>
        /// The option of the arg.
        /// </summary>
        CommandOption CommandOption { get; }
        /// <summary>
        /// The position of the arg among the args of the option, from 1.
        /// </summary>
        int Position { get; }
        /// <summary>
        /// The arg converted, when the option is found in the args, otherwise its default value.
        /// </summary>
        TArg? Value { get; }
    }
}
