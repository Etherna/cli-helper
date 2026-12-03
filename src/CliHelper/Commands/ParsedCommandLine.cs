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

using Etherna.CliHelper.Commands.Models;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Etherna.CliHelper.Commands
{
    /// <summary>
    /// The args of a run, parsed: the path of commands they select, the options of every command of the path
    /// and the arguments of the last one, set and verified. It is obtained with no command created, so an
    /// application reads it to configure the services its commands depend on, and then executes it with
    /// <see cref="ICommandManager.ExecuteAsync"/>. Every parse creates its own options and arguments.
    /// </summary>
    public sealed class ParsedCommandLine
    {
        // Constructor.
        internal ParsedCommandLine(
            IReadOnlyList<string> commandArgs,
            IReadOnlyList<ParsedCommand> commands,
            bool isHelpRequested)
        {
            CommandArgs = commandArgs;
            Commands = commands;
            IsHelpRequested = isHelpRequested;
        }

        // Properties.
        /// <summary>
        /// The args following the commands path and its options, which every command of the path receives.
        /// Empty when the args ask for a help.
        /// </summary>
        public IReadOnlyList<string> CommandArgs { get; }
        /// <summary>
        /// The types of the commands of the path, from the command the parse started from to the last one the
        /// args select.
        /// </summary>
        public IEnumerable<Type> CommandPathTypes => Commands.Select(c => c.CommandMap.CommandType);
        /// <summary>
        /// Whether the args ask for the help of the last command of the path, with "-h" or "--help", or with
        /// nothing following a command that prints its help with no args. The options are then the ones found
        /// before the request, not verified against their requirements, and the arguments are not set: executing
        /// the command line prints the help.
        /// </summary>
        public bool IsHelpRequested { get; }

        // Internal properties.
        /// <summary>
        /// The commands of the path, from the command the parse started from to the last one the args select.
        /// </summary>
        internal IReadOnlyList<ParsedCommand> Commands { get; }

        // Methods.
        /// <summary>
        /// Get the arguments of the last command of the path, as the args set them: the commands before it take
        /// none.
        /// </summary>
        /// <typeparam name="TArguments">The type of the arguments</typeparam>
        /// <returns>The arguments</returns>
        /// <exception cref="InvalidOperationException">These are not the arguments of the last command of the
        /// path, or the args ask for its help</exception>
        public TArguments GetArguments<TArguments>()
            where TArguments : CommandArgumentsBase =>
            Commands[^1].Arguments as TArguments ??
            throw new InvalidOperationException(
                $"The args of '{Commands[^1].CommandMap.PathNames}' set no arguments {typeof(TArguments).Name}: they set the ones of the last command of the path, unless they ask for its help");

        /// <summary>
        /// Get the options of the command of the path declaring them, as the args set them.
        /// </summary>
        /// <typeparam name="TOptions">The type of the options</typeparam>
        /// <returns>The options</returns>
        /// <exception cref="InvalidOperationException">No command of the path declares these options</exception>
        public TOptions GetOptions<TOptions>()
            where TOptions : CommandOptionsBase =>
            Commands.Select(c => c.Options).OfType<TOptions>().FirstOrDefault() ??
            throw new InvalidOperationException(
                $"No command of '{Commands[^1].CommandMap.PathNames}' declares the options {typeof(TOptions).Name}");
    }
}
