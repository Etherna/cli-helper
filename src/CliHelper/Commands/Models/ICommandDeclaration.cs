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
    /// The arguments and the options a command type declares, created from the type alone: the args are parsed,
    /// and the help is written, with no instance of the command. Every command implements it through its base
    /// class, which <see cref="CommandBase{TArguments, TOptions}"/>,
    /// <see cref="CommandWithArgumentsBase{TArguments}"/> and <see cref="CommandWithOptionsBase{TOptions}"/>
    /// implement again with the types they are given.
    /// </summary>
    public interface ICommandDeclaration
    {
        // Methods.
        /// <summary>
        /// Create the arguments of the command type.
        /// </summary>
        /// <returns>A new instance of its arguments, or null when it declares none</returns>
        static abstract CommandArgumentsBase? CreateArguments();

        /// <summary>
        /// Create the options of the command type.
        /// </summary>
        /// <returns>A new instance of its options, or null when it declares none</returns>
        static abstract CommandOptionsBase? CreateOptions();
    }
}
