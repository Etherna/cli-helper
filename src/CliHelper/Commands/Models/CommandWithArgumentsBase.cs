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
using System.Diagnostics.CodeAnalysis;

namespace Etherna.CliHelper.Commands.Models
{
    /// <summary>
    /// Base class of the commands declaring arguments, of the type it is given, and no options: the args are
    /// parsed against them with no instance of the command, which receives them when it is executed.
    /// </summary>
    /// <typeparam name="TArguments">The type of the arguments of the command</typeparam>
    [SuppressMessage(
        "Design",
        "CA1033:Interface methods should be callable by child types",
        Justification = "What a command declares is set by the base class it derives from, and read by the library alone")]
    public abstract class CommandWithArgumentsBase<TArguments> : CommandBase, ICommandDeclaration
        where TArguments : CommandArgumentsBase, new()
    {
        // Properties.
        /// <summary>
        /// The arguments of the command, set from the args when it is executed, unless they select one of its sub
        /// commands.
        /// </summary>
        /// <exception cref="InvalidOperationException">The command is not being executed, or the args select one
        /// of its sub commands</exception>
        public new TArguments Arguments => GetExecutionArguments<TArguments>();

        // Methods.
        static CommandArgumentsBase? ICommandDeclaration.CreateArguments() => new TArguments();
    }
}
