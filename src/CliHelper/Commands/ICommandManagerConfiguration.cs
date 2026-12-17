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
using System.Diagnostics.CodeAnalysis;

namespace Etherna.CliHelper.Commands
{
    /// <summary>
    /// Configures a level of the command tree. Every command added is registered on the service collection,
    /// with its sub commands.
    /// </summary>
    public interface ICommandManagerConfiguration
    {
        // Methods.
        /// <summary>
        /// Add a command at this level of the tree, with its sub commands.
        /// </summary>
        /// <typeparam name="TCommand">The command type</typeparam>
        /// <param name="configSubCommands">Adds the sub commands of the command, on its own configuration</param>
        /// <returns>This configuration, to add more commands at the same level</returns>
        /// <exception cref="InvalidOperationException">The command declares no description, or one of more than
        /// one line, or an alias of the command is not valid, or its name or an alias is already used by another
        /// sub command of the same command</exception>
        ICommandManagerConfiguration AddCommand<
            [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TCommand>(
            Action<ICommandManagerConfiguration>? configSubCommands = null)
            where TCommand : CommandBase, ICommandDeclaration;

        /// <summary>
        /// Parse the args from a command of the tree, with no command created and no container needed: the
        /// result gives the options and the arguments the args set, to configure the services the commands
        /// depend on, and is then executed with <see cref="ICommandManager.ExecuteAsync"/>. Args hold the sub
        /// commands to run, followed by the command args. The options of every command of the path can be
        /// anywhere after the command defining them, the command args included, and "--" ends them: every arg
        /// after it is a command arg.
        /// </summary>
        /// <typeparam name="TCommand">The type of the command the args are parsed from, like the root
        /// command</typeparam>
        /// <param name="args">Input args</param>
        /// <returns>The parsed command line</returns>
        /// <exception cref="CommandLineException">The args are not valid, like an unknown command or option, or a
        /// missing argument, or they violate option or argument requirements, all of them listed in the message.
        /// The message is meant for the user</exception>
        /// <exception cref="InvalidOperationException">The command type is not registered, or a command of the
        /// path defines an option name already defined by one of its ancestors, or declares an option or an
        /// argument returning a new instance on every read or in an unknown order, or has a requirement
        /// referencing an option or an argument not its own, or the last command of the path defines an
        /// argument name twice, a required argument after an optional one, or a variadic argument before the
        /// last one</exception>
        ParsedCommandLine Parse<TCommand>(string[] args)
            where TCommand : CommandBase;
    }
}