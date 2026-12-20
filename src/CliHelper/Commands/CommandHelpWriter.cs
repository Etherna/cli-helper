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
using System.Linq;

namespace Etherna.CliHelper.Commands
{
    /// <summary>
    /// Writes the help of a command from what the command types of the tree declare: no command is created.
    /// </summary>
    [SuppressMessage("Globalization", "CA1305:Specify IFormatProvider")]
    internal static class CommandHelpWriter
    {
        // Methods.
        /// <summary>
        /// Write the help of a command: its description, its usage, its aliases, its sub commands, its
        /// arguments, its options and the ones of its ancestors, their requirements, and its details.
        /// </summary>
        /// <param name="commandMap">The map of the command</param>
        /// <returns>The help, with its title, headers and names to color</returns>
        /// <exception cref="InvalidOperationException">The command, or one of its ancestors, declares an option
        /// or an argument returning a new instance on every read or in an unknown order, or has a requirement
        /// referencing an option or an argument not its own, or the command defines an argument name twice, a
        /// required argument after an optional one, or a variadic argument before the last one</exception>
        public static HelpBuilder Write(CommandMap commandMap)
        {
            var help = new HelpBuilder();

            // Add title and description.
            help.AppendTitle(commandMap.PathNames).AppendLine();
            help.AppendLine(commandMap.Description);
            help.AppendLine();

            // Add usage.
            help.AppendHeader("Usage:").AppendLine($"  {commandMap.PathUsageHelpString}");
            help.AppendLine();

            // Add aliases.
            if (commandMap.Aliases.Length != 0)
            {
                help.AppendHeader("Aliases:").Append("  ");
                for (var i = 0; i < commandMap.Aliases.Length; i++)
                {
                    if (i != 0)
                        help.Append(", ");
                    help.AppendName(commandMap.Aliases[i]);
                }
                help.AppendLine();
                help.AppendLine();
            }

            // Add sub commands.
            var subCommandMaps = commandMap.SubCommandMaps.ToArray();
            if (subCommandMaps.Length != 0)
            {
                help.AppendHeader("Commands:").AppendLine();
                var descriptionShift = subCommandMaps.Max(m => m.Name.Length) + 4;
                foreach (var subCommandMap in subCommandMaps)
                {
                    help.Append("  ");
                    help.AppendName(subCommandMap.Name);
                    help.Append(new string(' ', descriptionShift - subCommandMap.Name.Length));
                    help.AppendLine(subCommandMap.Description);
                }
                help.AppendLine();
            }

            // Add arguments.
            var arguments = commandMap.CreateArguments();
            if (arguments is not null)
            {
                arguments.GetVerifiedDefinitions(commandMap.PathNames);
                arguments.AppendHelp(help);
            }

            // Add options, own first, then inherited from the nearest ancestor.
            var pathOptions = commandMap.GetPathMaps()
                .Reverse()
                .Select(m => (CommandMap: m, Options: m.CreateOptions()))
                .Where(o => o.Options is not null)
                .Select(o => (o.CommandMap, Options: o.Options!))
                .ToArray();
            foreach (var (optionsCommandMap, options) in pathOptions)
            {
                options.GetVerifiedDefinitions(optionsCommandMap.PathNames);
                options.AppendHelp(
                    help,
                    optionsCommandMap == commandMap ? "Options:" : $"Options of {optionsCommandMap.PathNames}:");
            }

            // Add argument requirements.
            string[] argumentRequirementHelpLines = arguments is null ?
                [] :
                [.. arguments.Requirements.Select(r => r.PrintHelpLine(arguments))];
            if (argumentRequirementHelpLines.Length != 0)
            {
                help.AppendHeader("Argument requirements:").AppendLine();
                foreach (var requirementHelpLine in argumentRequirementHelpLines)
                    help.AppendLine("  " + requirementHelpLine);
                help.AppendLine();
            }

            // Add option requirements.
            var requirementHelpLines = pathOptions
                .SelectMany(o => o.Options.Requirements.Select(r => r.PrintHelpLine(o.Options)))
                .ToArray();
            if (requirementHelpLines.Length != 0)
            {
                help.AppendHeader("Option requirements:").AppendLine();
                foreach (var requirementHelpLine in requirementHelpLines)
                    help.AppendLine("  " + requirementHelpLine);
                help.AppendLine();
            }

            // Add details.
            if (commandMap.Details is not null)
            {
                help.AppendLine(commandMap.Details);
                help.AppendLine();
            }

            // Add print help.
            help.AppendLine($"Run '{commandMap.PathNames} -h' or '{commandMap.PathNames} --help' to print help.");
            if (commandMap.ParentCommandMap is null && subCommandMaps.Length != 0)
                help.AppendLine($"Run '{commandMap.PathNames} COMMAND -h' or '{commandMap.PathNames} COMMAND --help' for more information on a command.");
            help.AppendLine();

            return help;
        }
    }
}
