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
using Etherna.CliHelper.Services;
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
        /// options of every command of the path can be anywhere after the command defining them, and before the
        /// command args. The options of the whole path, and the arguments of its last command, are set on new
        /// instances and verified.
        /// </summary>
        /// <param name="startCommandMap">The map of the command the args are parsed from</param>
        /// <param name="args">Input args</param>
        /// <param name="ioService">Where to report the violated requirements</param>
        /// <returns>The parsed command line</returns>
        /// <exception cref="ArgumentException">The args are not valid, like an unknown option or a missing
        /// argument, or they violate an option or argument requirement. The message is meant for the
        /// user</exception>
        /// <exception cref="InvalidOperationException">A command of the path defines an option name already
        /// defined by one of its ancestors, or declares an option or an argument returning a new instance on
        /// every read or in an unknown order, or has a requirement referencing an option or an argument not its
        /// own, or the last command of the path defines an argument name twice, a required argument after an
        /// optional one, or a variadic argument before the last one</exception>
        public static ParsedCommandLine Parse(CommandMap startCommandMap, string[] args, IIoService ioService)
        {
            // Resolve the commands path, and parse the options of all its commands.
            var optionsParser = new OptionsParser();
            List<ParsedCommand> commands = [];
            AddCommand(commands, optionsParser, startCommandMap);
            var leafCommandMap = startCommandMap;
            var leafArgsIndex = 0;
            var argsIndex = 0;
            while (argsIndex < args.Length)
            {
                var arg = args[argsIndex];

                // Option, or help request.
                if (arg.StartsWith('-'))
                {
                    if (arg is "-h" or "--help" && !optionsParser.IsDefined(arg))
                        return new ParsedCommandLine([], commands, true);

                    argsIndex = optionsParser.ParseOption(args, argsIndex, leafCommandMap.PathNames);
                    continue;
                }

                // Sub command, or begin of command args.
                var subCommandMap = leafCommandMap.SubCommandMaps.FirstOrDefault(m =>
                    m.Name == arg || m.Aliases.Contains(arg));
                if (subCommandMap is null)
                    break;

                AddCommand(commands, optionsParser, subCommandMap);
                leafCommandMap = subCommandMap;
                leafArgsIndex = ++argsIndex;
            }

            // Ask for the help when nothing follows the leaf command.
            if (leafArgsIndex == args.Length && leafCommandMap.PrintHelpWithNoArgs)
                return new ParsedCommandLine([], commands, true);

            // Verify option requirements of the whole path, and parse the arguments of the leaf command.
            var commandArgs = args[argsIndex..];
            optionsParser.ValidateRequirements(ioService);
            commands[^1].Arguments?.ParseArgs(commandArgs, leafCommandMap.PathNames, ioService);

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

            commands.Add(new(commandMap, commandMap.CreateArguments(), options));
        }
    }
}
