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
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;

namespace Etherna.CliHelper.Commands
{
    /// <summary>
    /// A command of the tree, with its parent and its sub commands, and what its type declares: its names, its
    /// description and its details, its arguments and its options. It is the configuration of its sub commands.
    /// </summary>
    public sealed class CommandMap : ICommandManagerConfiguration
    {
        // Fields.
        private static readonly Regex aliasRegex = new("^[a-z0-9][a-z0-9-]*$");
        private readonly Func<CommandArgumentsBase?> createArguments;
        private readonly Func<CommandOptionsBase?> createOptions;
        private readonly List<CommandMap> _subCommandMaps = [];

        // Constructor.
        private CommandMap(
            [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] Type commandType,
            CommandMap? parentCommandMap,
            Func<CommandArgumentsBase?> createArguments,
            Func<CommandOptionsBase?> createOptions)
        {
            this.createArguments = createArguments;
            this.createOptions = createOptions;

            Aliases = CommandBase.GetCommandAliasesFromType(commandType);
            CommandType = commandType;
            Name = CommandBase.GetCommandNameFromType(commandType);
            ParentCommandMap = parentCommandMap;
            PathNames = parentCommandMap is null ? Name : $"{parentCommandMap.PathNames} {Name}";

            var description = commandType.GetCustomAttribute<CommandDescriptionAttribute>(false) ??
                throw new InvalidOperationException(
                    $"Command '{PathNames}' declares no description: add [CommandDescription(\"...\")] to {commandType.Name}");
            if (description.Description.Contains('\n', StringComparison.Ordinal))
                throw new InvalidOperationException(
                    $"Command '{PathNames}' declares a description of more than one line: keep one, and move the rest to [CommandDescription(\"...\", Details = \"...\")] on {commandType.Name}");
            Description = description.Description;
            Details = description.Details;
            PrintHelpWithNoArgs = description.PrintHelpWithNoArgs;
        }

        // Properties.
        /// <summary>
        /// The command type.
        /// </summary>
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)]
        public Type CommandType { get; }
        /// <summary>
        /// The map of the parent command, or null for a root command.
        /// </summary>
        public CommandMap? ParentCommandMap { get; }
        /// <summary>
        /// The maps of the sub commands, in their registration order.
        /// </summary>
        public IEnumerable<CommandMap> SubCommandMaps => _subCommandMaps;

        // Internal properties.
        /// <summary>
        /// The aliases of the command, declared with <see cref="CommandAliasAttribute"/>.
        /// </summary>
        internal string[] Aliases { get; }
        /// <summary>
        /// The args of the command in its usage help, after the options: "COMMAND" when it has sub commands, the
        /// usage of its arguments when it declares some, the two as alternatives when it has both, like
        /// "(COMMAND | NAME)", or empty when it has neither.
        /// </summary>
        internal string ArgsHelpString
        {
            get
            {
                var arguments = createArguments();
                var argumentsHelpString = "";
                if (arguments is not null)
                {
                    arguments.GetVerifiedDefinitions(PathNames);
                    argumentsHelpString = arguments.UsageHelpString;
                }

                if (_subCommandMaps.Count == 0)
                    return argumentsHelpString;
                return argumentsHelpString.Length == 0 ? "COMMAND" : $"(COMMAND | {argumentsHelpString})";
            }
        }
        /// <summary>
        /// The description of the command, declared with <see cref="CommandDescriptionAttribute"/>.
        /// </summary>
        internal string Description { get; }
        /// <summary>
        /// The details of the command, declared with <see cref="CommandDescriptionAttribute"/>, or null when it
        /// declares none.
        /// </summary>
        internal string? Details { get; }
        /// <summary>
        /// The name of the command: its type name without "Command", lowercased.
        /// </summary>
        internal string Name { get; }
        /// <summary>
        /// The names of the commands of the path, from the root to this command, space separated.
        /// </summary>
        internal string PathNames { get; }
        /// <summary>
        /// The usage of the command in its help: the path, then "OPTIONS" when a command of the path declares
        /// options ("[OPTIONS]" when none of them is required), then <see cref="ArgsHelpString"/>.
        /// </summary>
        internal string PathUsageHelpString
        {
            get
            {
                var pathOptions = GetPathMaps()
                    .Select(m => m.CreateOptions())
                    .OfType<CommandOptionsBase>()
                    .ToArray();
                var argsHelpString = ArgsHelpString;

                List<string> usageParts = [PathNames];
                if (pathOptions.Length != 0)
                    usageParts.Add(pathOptions.Any(o => o.AreRequired) ? "OPTIONS" : "[OPTIONS]");
                if (argsHelpString.Length != 0)
                    usageParts.Add(argsHelpString);
                return string.Join(' ', usageParts);
            }
        }
        /// <summary>
        /// Whether the command prints its help when nothing follows it in the args, declared with
        /// <see cref="CommandDescriptionAttribute"/>.
        /// </summary>
        internal bool PrintHelpWithNoArgs { get; }

        // Methods.
        /// <summary>
        /// Add a sub command of this command, with its sub commands.
        /// </summary>
        /// <typeparam name="TCommand">The command type</typeparam>
        /// <param name="configSubCommands">Adds the sub commands of the command, on its own configuration</param>
        /// <returns>This command map, to add more sub commands of the same command</returns>
        /// <exception cref="InvalidOperationException">The command declares no description, or one of more than
        /// one line, or an alias of the command is not valid, or its name or an alias is already used by another
        /// sub command of this command</exception>
        public ICommandManagerConfiguration AddCommand<
            [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TCommand>(
            Action<ICommandManagerConfiguration>? configSubCommands = null)
            where TCommand : CommandBase, ICommandDeclaration
        {
            var subCommandMap = Create<TCommand>(this);
            subCommandMap.VerifyNames(_subCommandMaps);
            configSubCommands?.Invoke(subCommandMap);
            _subCommandMaps.Add(subCommandMap);

            return this;
        }

        /// <summary>
        /// Parse the args from this command, or from one of the commands below it, with no command created.
        /// </summary>
        /// <typeparam name="TCommand">The type of the command the args are parsed from</typeparam>
        /// <param name="args">Input args</param>
        /// <returns>The parsed command line</returns>
        /// <exception cref="CommandLineException">The args are not valid, or they violate option or argument
        /// requirements, all of them listed in the message. The message is meant for the user</exception>
        /// <exception cref="InvalidOperationException">The command type is neither this command nor one below
        /// it, or a command of the path declares options or arguments not valid</exception>
        public ParsedCommandLine Parse<TCommand>(string[] args)
            where TCommand : CommandBase
        {
            ArgumentNullException.ThrowIfNull(args);

            var commandMap = FindCommandMap(typeof(TCommand)) ??
                throw new InvalidOperationException(
                    $"Command type {typeof(TCommand).Name} is neither command '{PathNames}' nor one of the commands below it");
            return CommandLineParser.Parse(commandMap, args);
        }

        // Helpers.
        /// <summary>
        /// Create the map of a command, reading from its type what it declares.
        /// </summary>
        /// <exception cref="InvalidOperationException">The command declares no description, or one of more than
        /// one line</exception>
        internal static CommandMap Create<
            [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TCommand>(
            CommandMap? parentCommandMap)
            where TCommand : CommandBase, ICommandDeclaration =>
            new(typeof(TCommand), parentCommandMap, () => TCommand.CreateArguments(), () => TCommand.CreateOptions());

        /// <summary>
        /// Create a new instance of the arguments the command declares, or null when it declares none.
        /// </summary>
        internal CommandArgumentsBase? CreateArguments() => createArguments();

        /// <summary>
        /// Create a new instance of the options the command declares, or null when it declares none.
        /// </summary>
        internal CommandOptionsBase? CreateOptions() => createOptions();

        private CommandMap? FindCommandMap(Type commandType) =>
            CommandType == commandType ?
                this :
                _subCommandMaps.Select(m => m.FindCommandMap(commandType)).FirstOrDefault(m => m is not null);

        private string[] GetNames() => [Name, .. Aliases];

        /// <summary>
        /// Get the maps of the commands of the path, from the root to this command.
        /// </summary>
        internal IEnumerable<CommandMap> GetPathMaps() =>
            ParentCommandMap is null ? [this] : [.. ParentCommandMap.GetPathMaps(), this];

        /// <summary>
        /// Verify the aliases of the command, and that its name and aliases select it alone among its siblings.
        /// </summary>
        /// <param name="siblingMaps">The maps of the commands at the same level of the tree</param>
        /// <exception cref="InvalidOperationException">An alias is not valid, or a name is used twice</exception>
        internal void VerifyNames(IEnumerable<CommandMap> siblingMaps)
        {
            var invalidAlias = Aliases.FirstOrDefault(a => !aliasRegex.IsMatch(a));
            if (invalidAlias is not null)
                throw new InvalidOperationException(
                    $"Alias '{invalidAlias}' of command '{PathNames}' is not valid: use lowercase letters, digits and dashes, not starting with a dash");

            var names = GetNames();
            var repeatedName = names.GroupBy(n => n).FirstOrDefault(g => g.Count() > 1)?.Key;
            if (repeatedName is not null)
                throw new InvalidOperationException(
                    $"Command '{PathNames}' declares '{repeatedName}' more than once, as its name or an alias");

            foreach (var siblingMap in siblingMaps)
            {
                var sharedName = names.Intersect(siblingMap.GetNames()).FirstOrDefault();
                if (sharedName is not null)
                    throw new InvalidOperationException(
                        $"Name or alias '{sharedName}' of command '{PathNames}' is already used by command '{siblingMap.PathNames}'");
            }
        }
    }
}
