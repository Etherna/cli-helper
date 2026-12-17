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

using Etherna.CliHelper.Services;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

namespace Etherna.CliHelper.Commands.Models
{
    /// <summary>
    /// Base class of the commands, and of the ones declaring neither arguments nor options: a command declares
    /// them deriving from <see cref="CommandBase{TArguments, TOptions}"/>,
    /// <see cref="CommandWithArgumentsBase{TArguments}"/> or <see cref="CommandWithOptionsBase{TOptions}"/>.
    /// The name of a command is its type name without "Command", lowercased: <c>ResourceCommand</c> is
    /// <c>resource</c>, and its description is declared with <see cref="CommandDescriptionAttribute"/>. Commands
    /// are registered with <see cref="ICommandManagerConfiguration"/> and created by
    /// <see cref="ICommandManager"/>, each one when a run reaches it.
    /// </summary>
    [SuppressMessage(
        "Design",
        "CA1033:Interface methods should be callable by child types",
        Justification = "What a command declares is set by the base class it derives from, and read by the library alone")]
    public abstract class CommandBase : ICommandDeclaration
    {
        // Fields.
        private ICommandManager _commandManager = null!;
        private ParsedCommandLine? commandLine;
        private int commandLinePathIndex;

        // Properties.
        /// <summary>
        /// The aliases of the command, declared with <see cref="CommandAliasAttribute"/>: other names selecting it
        /// in the args, beside <see cref="Name"/>.
        /// </summary>
        public IEnumerable<string> Aliases => GetCommandAliasesFromType(GetType());
        /// <summary>
        /// The arguments of the command, set from the args when it is executed. Null before that, for a command
        /// declaring none, and when the args select one of its sub commands (<see cref="IsSubCommandSelected"/>):
        /// only the last command of the path takes arguments.
        /// </summary>
        public CommandArgumentsBase? Arguments { get; private set; }
        /// <summary>
        /// The args of the command in its usage help, after the options. "COMMAND" when it has sub commands, its
        /// arguments when it declares some, like <c>SOURCE [OUTPUT_DIR]</c>, the two as alternatives when it has
        /// both, like <c>(COMMAND | NAME)</c>, or empty when it has neither.
        /// </summary>
        public string CommandArgsHelpString => CommandMap.ArgsHelpString;
        /// <summary>
        /// The manager that created the command, through which it navigates the command tree.
        /// </summary>
        public required ICommandManager CommandManager
        {
            get => _commandManager;
            set => _commandManager = value;
        }
        /// <summary>
        /// The names of the commands of the path, from the root to this command, space separated.
        /// </summary>
        public string CommandPathNames => string.Join(' ', CommandPathTypes.Select(GetCommandNameFromType));
        /// <summary>
        /// The types of the commands of the path, from the root to this command.
        /// </summary>
        public IEnumerable<Type> CommandPathTypes => CommandManager.GetCommandPathTypes(GetType());
        /// <summary>
        /// The usage of the command in its help: the path, then "OPTIONS" when a command of the path declares
        /// options ("[OPTIONS]" when none of them is required), then <see cref="CommandArgsHelpString"/>.
        /// </summary>
        public string CommandPathUsageHelpString => CommandMap.PathUsageHelpString;
        /// <summary>
        /// The description of the command in the help, declared with <see cref="CommandDescriptionAttribute"/>.
        /// </summary>
        public string Description => CommandMap.Description;
        /// <summary>
        /// Whether the command declares options.
        /// </summary>
        public bool HasOptions => CommandMap.CreateOptions() is not null;
        /// <summary>
        /// Whether the command requires some of its options, with a
        /// <see cref="OptionRequirements.RequireOneOfOptionRequirement"/>.
        /// </summary>
        public bool HasRequiredOptions => CommandMap.CreateOptions() is { AreRequired: true };
        /// <summary>
        /// Whether the command has sub commands.
        /// </summary>
        public bool HasSubCommands => SubCommandTypes.Any();
        /// <summary>
        /// Whether the command is a root of the command tree. The help of a root with sub commands also explains
        /// how to get the help of a sub command.
        /// </summary>
        public bool IsRootCommand => CommandMap.ParentCommandMap is null;
        /// <summary>
        /// The name of the command: its type name without "Command", lowercased.
        /// </summary>
        public string Name => GetCommandNameFromType(GetType());
        /// <summary>
        /// The options of the command, set from the args when it is executed. Null before that, and for a
        /// command declaring none.
        /// </summary>
        public CommandOptionsBase? Options { get; private set; }
        /// <summary>
        /// The command that dispatched to this one, the one before it in the path of the run. Null before the
        /// command is executed, and for the command the run starts from.
        /// </summary>
        [SuppressMessage(
            "Naming",
            "CA1721:Property names should not match get methods",
            Justification = "The property is the command that dispatched to this one, the method goes up from it to a command of a type")]
        public CommandBase? ParentCommand { get; private set; }
        /// <summary>
        /// Whether the command prints its help when nothing follows it in the args, instead of being executed.
        /// True unless <see cref="CommandDescriptionAttribute.PrintHelpWithNoArgs"/> declares otherwise.
        /// </summary>
        public bool PrintHelpWithNoArgs => CommandMap.PrintHelpWithNoArgs;
        /// <summary>
        /// The types of the sub commands, in their registration order.
        /// </summary>
        public IEnumerable<Type> SubCommandTypes => CommandManager.GetCommandSubTypes(GetType());

        // Protected properties.
        /// <summary>
        /// The io service the command reads and writes through.
        /// </summary>
        protected IIoService IoService => CommandManager.IoService;
        /// <summary>
        /// Whether the args select a sub command of this command, which <see cref="ExecuteSubCommandAsync"/>
        /// executes. A command with sub commands and arguments of its own reads it in <see cref="ExecuteAsync"/>:
        /// when the args select none of its sub commands, they are its arguments. False before the command is
        /// executed.
        /// </summary>
        [MemberNotNullWhen(true, nameof(commandLine))]
        protected bool IsSubCommandSelected =>
            commandLine is not null && commandLinePathIndex + 1 < commandLine.Commands.Count;

        // Internal properties.
        /// <summary>
        /// The map of the command in the tree, set by the registration creating the command.
        /// </summary>
        internal CommandMap CommandMap { get; set; } = null!;

        // Methods.
        static CommandArgumentsBase? ICommandDeclaration.CreateArguments() => null;

        static CommandOptionsBase? ICommandDeclaration.CreateOptions() => null;

        /// <summary>
        /// Run the command: parse the args from it, then print the help they ask for, or execute the path of
        /// commands they select. Args hold the sub commands to run, followed by the command args. The options of
        /// every command of the path can be anywhere after the command defining them, the command args included,
        /// and "--" ends them: every arg after it is a command arg. The options of the whole path, and the
        /// arguments of its last command, are parsed and verified before any command is executed, and every sub
        /// command is created when the one before it dispatches to it. Every command of the path receives the
        /// cancellation token in <see cref="ExecuteAsync"/>.
        /// </summary>
        /// <param name="args">Input args</param>
        /// <param name="cancellationToken">The token cancelling the run, handed to every command of the path. The
        /// application owns its source, and decides what cancels it, like Ctrl+C or a timeout</param>
        /// <returns>The task of the run</returns>
        /// <exception cref="CommandLineException">The args are not valid, like an unknown command or option, or a
        /// missing argument, or they violate option or argument requirements, all of them listed in the message.
        /// The message is meant for the user</exception>
        /// <exception cref="InvalidOperationException">A command of the path defines an option name already
        /// defined by one of its ancestors, or declares an option or an argument returning a new instance on
        /// every read or in an unknown order, or has a requirement referencing an option or an argument not its
        /// own, or the last command of the path defines an argument name twice, a required argument after an
        /// optional one, or a variadic argument before the last one</exception>
        public async Task RunAsync(string[] args, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(args);

            var parsedCommandLine = CommandLineParser.Parse(CommandMap, args);
            if (parsedCommandLine.IsHelpRequested)
            {
                CommandHelpWriter.Write(parsedCommandLine.Commands[^1].CommandMap)
                    .WriteTo(IoService, CommandManager.HelpColors);
                return;
            }

            await ExecutePathAsync(parsedCommandLine, cancellationToken).ConfigureAwait(false);
        }

        // Protected methods.
        /// <summary>
        /// Execute the command, after the args have been parsed. By default it executes the sub command the args
        /// select: an override calls <see cref="ExecuteSubCommandAsync"/> to continue the path, after reading
        /// <see cref="IsSubCommandSelected"/> when the command also declares arguments.
        /// </summary>
        /// <param name="commandArgs">The args following the commands path, and its options</param>
        /// <param name="cancellationToken">The token cancelling the run: the command hands it to what it awaits,
        /// and to <see cref="ExecuteSubCommandAsync"/></param>
        /// <returns>The task of the execution</returns>
        protected virtual async Task ExecuteAsync(string[] commandArgs, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(commandArgs);
            await ExecuteSubCommandAsync(commandArgs, cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Execute the sub command the args select. It is created here, with its constructor dependencies, and
        /// has this command as its <see cref="ParentCommand"/>.
        /// </summary>
        /// <param name="commandArgs">The args following the commands path, and its options</param>
        /// <param name="cancellationToken">The token cancelling the run, handed to the sub command</param>
        /// <returns>The task of the execution</returns>
        /// <exception cref="CommandLineException">The args select no sub command
        /// (<see cref="IsSubCommandSelected"/>): the command args are empty, or they are the arguments of this
        /// command. The message is meant for the user</exception>
        protected async Task ExecuteSubCommandAsync(string[] commandArgs, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(commandArgs);

            if (!IsSubCommandSelected)
                throw new CommandLineException(commandArgs.Length == 0 ?
                    $"{CommandPathNames}: COMMAND is required." :
                    $"{CommandPathNames}: '{commandArgs[0]}' is not a valid command.");

            var subCommandPathIndex = commandLinePathIndex + 1;
            var subCommand = CommandManager.CreateCommand(
                commandLine.Commands[subCommandPathIndex].CommandMap.CommandType);
            subCommand.SetExecution(commandLine, subCommandPathIndex, this);
            await subCommand.ExecuteAsync(commandArgs, cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Get the nearest command of a type among the ones that dispatched to this command, going up from its
        /// <see cref="ParentCommand"/>: a command reads through it what a command above it holds, like its
        /// options.
        /// </summary>
        /// <typeparam name="TCommand">The type of the command to get</typeparam>
        /// <returns>The command</returns>
        /// <exception cref="InvalidOperationException">No command of the type dispatched to this command, or it
        /// is not being executed</exception>
        protected TCommand GetParentCommand<TCommand>()
            where TCommand : CommandBase
        {
            for (var command = ParentCommand; command is not null; command = command.ParentCommand)
                if (command is TCommand parentCommand)
                    return parentCommand;

            throw new InvalidOperationException(
                $"Command '{CommandPathNames}' has no parent command of type {typeof(TCommand).Name} in this run");
        }

        // Protected helpers.
        /// <summary>
        /// Get the name of a command from its type: the type name without "Command", lowercased.
        /// </summary>
        /// <param name="commandType">The command type</param>
        /// <returns>The command name</returns>
        /// <exception cref="ArgumentException">The type is not a command type</exception>
        protected internal static string GetCommandNameFromType(Type commandType)
        {
            ArgumentNullException.ThrowIfNull(commandType);
            
            if (!typeof(CommandBase).IsAssignableFrom(commandType))
                throw new ArgumentException($"{commandType.Name} is not a command type");

            return commandType.Name.Replace("Command", "", StringComparison.InvariantCulture).ToLowerInvariant();
        }

        // Helpers.
        /// <summary>
        /// Execute the path of a parsed command line, as its first command.
        /// </summary>
        internal async Task ExecutePathAsync(ParsedCommandLine parsedCommandLine, CancellationToken cancellationToken)
        {
            SetExecution(parsedCommandLine, 0, null);
            await ExecuteAsync([.. parsedCommandLine.CommandArgs], cancellationToken).ConfigureAwait(false);
        }

        internal static string[] GetCommandAliasesFromType(Type commandType) =>
            [.. commandType.GetCustomAttributes<CommandAliasAttribute>(false).Select(a => a.Alias)];

        /// <summary>
        /// Get the arguments set by the execution, as the type the command declares.
        /// </summary>
        /// <exception cref="InvalidOperationException">The command is not being executed, or the args select one
        /// of its sub commands</exception>
        internal TArguments GetExecutionArguments<TArguments>()
            where TArguments : CommandArgumentsBase =>
            Arguments as TArguments ??
            throw new InvalidOperationException(
                $"The arguments of command '{Name}' are set when it is executed, unless the args select one of its sub commands");

        /// <summary>
        /// Get the options set by the execution, as the type the command declares.
        /// </summary>
        /// <exception cref="InvalidOperationException">The command is not being executed</exception>
        internal TOptions GetExecutionOptions<TOptions>()
            where TOptions : CommandOptionsBase =>
            Options as TOptions ??
            throw new InvalidOperationException($"The options of command '{Name}' are set when it is executed");

        // The command is executed as the one at an index of the path of a parsed command line: it holds the
        // arguments and the options the args set for it, and dispatches to the command after it.
        private void SetExecution(ParsedCommandLine parsedCommandLine, int pathIndex, CommandBase? parentCommand)
        {
            var parsedCommand = parsedCommandLine.Commands[pathIndex];

            Arguments = parsedCommand.Arguments;
            commandLine = parsedCommandLine;
            commandLinePathIndex = pathIndex;
            Options = parsedCommand.Options;
            ParentCommand = parentCommand;
        }
    }

    /// <summary>
    /// Base class of the commands declaring both arguments and options, of the types it is given: the args are
    /// parsed against them with no instance of the command, which receives them when it is executed.
    /// </summary>
    /// <typeparam name="TArguments">The type of the arguments of the command</typeparam>
    /// <typeparam name="TOptions">The type of the options of the command</typeparam>
    [SuppressMessage(
        "Design",
        "CA1033:Interface methods should be callable by child types",
        Justification = "What a command declares is set by the base class it derives from, and read by the library alone")]
    public abstract class CommandBase<TArguments, TOptions> : CommandBase, ICommandDeclaration
        where TArguments : CommandArgumentsBase, new()
        where TOptions : CommandOptionsBase, new()
    {
        // Properties.
        /// <summary>
        /// The arguments of the command, set from the args when it is executed, unless they select one of its sub
        /// commands.
        /// </summary>
        /// <exception cref="InvalidOperationException">The command is not being executed, or the args select one
        /// of its sub commands</exception>
        public new TArguments Arguments => GetExecutionArguments<TArguments>();
        /// <summary>
        /// The options of the command, set from the args when it is executed.
        /// </summary>
        /// <exception cref="InvalidOperationException">The command is not being executed</exception>
        public new TOptions Options => GetExecutionOptions<TOptions>();

        // Methods.
        static CommandArgumentsBase? ICommandDeclaration.CreateArguments() => new TArguments();

        static CommandOptionsBase? ICommandDeclaration.CreateOptions() => new TOptions();
    }
}
