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
    /// Parses the args of a run against the command tree, reading what the command types declare: no command
    /// is created.
    /// </summary>
    internal static class CommandLineParser
    {
        // Methods.
        /// <summary>
        /// Parse the args from a command. Args hold the sub commands to run, followed by the command args. The
        /// options of every command of the path can be anywhere after the command defining them, the command args
        /// included, and "--" ends them: every arg after it is a command arg. The options of the whole path, and
        /// the arguments of its last command, are set on new instances and verified.
        /// </summary>
        /// <param name="startCommandMap">The map of the command the args are parsed from</param>
        /// <param name="args">Input args</param>
        /// <returns>The parsed command line</returns>
        /// <exception cref="CommandLineException">The args are not valid, like an unknown command or option, or a
        /// missing argument, or they violate option or argument requirements, all of them listed in the message.
        /// The message is meant for the user</exception>
        /// <exception cref="InvalidOperationException">A command of the path defines an option name already
        /// defined by one of its ancestors, or declares an option or an argument returning a new instance on
        /// every read or in an unknown order, or has a requirement referencing an option or an argument not its
        /// own, or the last command of the path defines an argument name twice, a required argument after an
        /// optional one, or a variadic argument before the last one</exception>
        public static ParsedCommandLine Parse(CommandMap startCommandMap, string[] args)
        {
            // Resolve the commands path, and parse the options of all its commands.
            var optionsParser = new OptionsParser();
            List<ParsedCommand> commands = [];
            AddCommand(commands, optionsParser, startCommandMap);
            var leafCommandMap = startCommandMap;
            var leafArgsIndex = 0;
            List<string> commandArgs = [];
            var argsIndex = 0;
            while (argsIndex < args.Length)
            {
                var arg = args[argsIndex];

                // End of the options.
                if (arg == "--")
                {
                    commandArgs.AddRange(args[(argsIndex + 1)..]);
                    break;
                }

                // Option, or help request.
                if (OptionsParser.IsOption(arg))
                {
                    if (arg is "-h" or "--help" && !optionsParser.IsDefined(arg))
                        return new ParsedCommandLine([], commands, true);

                    argsIndex = optionsParser.ParseOption(args, argsIndex, leafCommandMap.PathNames);
                    continue;
                }

                // Sub command, until the first command arg.
                var subCommandMap = commandArgs.Count == 0 ?
                    leafCommandMap.SubCommandMaps.FirstOrDefault(m => m.Name == arg || m.Aliases.Contains(arg)) :
                    null;
                if (subCommandMap is not null)
                {
                    AddCommand(commands, optionsParser, subCommandMap);
                    leafCommandMap = subCommandMap;
                    leafArgsIndex = ++argsIndex;
                    continue;
                }

                // Command arg.
                commandArgs.Add(arg);
                argsIndex++;
            }

            // Ask for the help when nothing follows the leaf command.
            if (leafArgsIndex == args.Length && leafCommandMap.PrintHelpWithNoArgs)
                return new ParsedCommandLine([], commands, true);

            // A leaf with sub commands and no arguments runs only through its sub commands: the args must select
            // one, and none of the commands of the path is executed when they don't.
            var leafArguments = leafCommandMap.CreateArguments();
            if (leafCommandMap.SubCommandMaps.Any() && leafArguments is null)
                throw new CommandLineException(commandArgs.Count == 0 ?
                    $"{leafCommandMap.PathNames}: COMMAND is required." :
                    $"{leafCommandMap.PathNames}: '{commandArgs[0]}' is not a valid command.");

            // Verify option requirements of the whole path, and parse the arguments of the leaf command: the
            // commands before it take none.
            optionsParser.ValidateRequirements(leafCommandMap.PathNames);
            if (leafArguments is not null)
            {
                leafArguments.ParseArgs([.. commandArgs], leafCommandMap.PathNames);
                commands[^1] = new ParsedCommand(leafCommandMap, leafArguments, commands[^1].Options);
            }

            return new ParsedCommandLine(commandArgs, commands, false);
        }

        // Helpers.
        private static void AddCommand(
            List<ParsedCommand> commands,
            OptionsParser optionsParser,
            CommandMap commandMap)
        {
            var options = commandMap.CreateOptions();
            if (options is not null)
                optionsParser.AddOptions(options, commandMap.PathNames);

            commands.Add(new(commandMap, null, options));
        }
    }
}
