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

using Etherna.CliHelper.Commands.Models.ArgumentRequirements;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;

namespace Etherna.CliHelper.Commands.Models
{
    /// <summary>
    /// Base class of the arguments of a command: their definitions, and the requirements they have to satisfy.
    /// Every argument is a public property holding its <see cref="CommandArgument"/>, like
    /// <c>public CommandArgument&lt;int&gt; Hours { get; } = new("HOURS", "Hours from now");</c>, declared in the
    /// order the arguments take the args, which is read from the line declaring them. The arguments take the
    /// args following the commands path and its options, converted, before any command of the path is
    /// executed.
    /// </summary>
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)]
    public abstract class CommandArgumentsBase
    {
        // Properties.
        /// <summary>
        /// The definitions of the arguments, in the order they take the args: the public properties holding a
        /// <see cref="CommandArgument"/>, in the order they are declared, the ones of a base class first. Only
        /// optional arguments can follow an optional argument, and only the last argument can be variadic.
        /// </summary>
        /// <exception cref="InvalidOperationException">The arguments are not declared as such, or a requirement
        /// references another argument</exception>
        public IEnumerable<CommandArgument> Definitions => GetVerifiedDefinitions(GetType().Name);
        /// <summary>
        /// The requirements the arguments have to satisfy, verified after the args are parsed. None by default.
        /// </summary>
        public virtual IEnumerable<ArgumentRequirementBase> Requirements => [];

        // Protected properties.
        /// <summary>
        /// The arguments in the usage line of the help of their command, like <c>SOURCE [OUTPUT_DIR]</c>.
        /// </summary>
        protected internal virtual string UsageHelpString =>
            string.Join(' ', Definitions.Select(a => (a.IsOptional, a.IsVariadic) switch
            {
                (false, false) => a.Name,
                (false, true) => $"{a.Name} [{a.Name} ...]",
                (true, false) => $"[{a.Name}]",
                (true, true) => $"[{a.Name} ...]"
            }));

        // Protected methods.
        /// <summary>
        /// Append the help of the arguments to the help of their command, after its sub commands and before its
        /// options: every argument with the name of its values (<see cref="CommandArgument.ValueName"/>) and its
        /// description, followed for values of an enum type by a line listing them.
        /// </summary>
        /// <param name="help">The builder of the help</param>
        protected internal virtual void AppendHelp(HelpBuilder help)
        {
            ArgumentNullException.ThrowIfNull(help);

            var arguments = Definitions.ToArray();
            if (arguments.Length == 0)
                return;

            var argumentLabels = arguments
                .Select(a => $"{a.Name} {a.ValueName}")
                .ToArray();

            help.AppendHeader("Arguments:").AppendLine();
            var descriptionShift = argumentLabels.Max(l => l.Length) + 4;
            for (var i = 0; i < arguments.Length; i++)
            {
                help.Append("  " + argumentLabels[i]);
                help.Append(new string(' ', descriptionShift - argumentLabels[i].Length));
                help.AppendLine(arguments[i].Description);

                //the values of an enum argument, on a line of their own, in the column of the descriptions
                if (arguments[i].AllowedValues is { } allowedValues)
                    help.Append(new string(' ', 2 + descriptionShift))
                        .AppendLine($"{arguments[i].ValueName}: {string.Join(", ", allowedValues)}");
            }
            help.AppendLine();
        }

        // Helpers.
        /// <summary>
        /// Get the definitions, after verifying how they are declared, their names and their order, and that
        /// the requirements reference only them.
        /// </summary>
        /// <exception cref="InvalidOperationException">A property holds no argument, or returns a new one on
        /// every read, or two arguments are declared on the same line or in different files, or a name is
        /// defined more than once, or a required argument follows an optional one, or a variadic argument is not
        /// the last one, or a requirement references another argument</exception>
        internal CommandArgument[] GetVerifiedDefinitions(string commandPathNames)
        {
            var definitions = DefinitionsReader.Read<CommandArgument>(
                this,
                GetType(),
                commandPathNames,
                "Argument",
                a => a.Name,
                a => (a.DeclarationFilePath, a.DeclarationLine));
            for (var i = 0; i < definitions.Length; i++)
            {
                var argument = definitions[i];
                if (definitions[..i].Any(a => a.Name == argument.Name))
                    throw new InvalidOperationException(
                        $"Argument {argument.Name} of command '{commandPathNames}' is defined more than once");
                if (!argument.IsOptional && definitions[..i].Any(a => a.IsOptional))
                    throw new InvalidOperationException(
                        $"Argument {argument.Name} of command '{commandPathNames}' is required, but follows an optional argument");
                if (argument.IsVariadic && i < definitions.Length - 1)
                    throw new InvalidOperationException(
                        $"Argument {argument.Name} of command '{commandPathNames}' is variadic, but is not the last argument");
            }

            var foreignArgument = Requirements.SelectMany(r => r.Arguments).FirstOrDefault(a => !definitions.Contains(a));
            if (foreignArgument is not null)
                throw new InvalidOperationException(
                    $"A requirement of command '{commandPathNames}' references argument {foreignArgument.Name}, which is not one of its arguments");

            return definitions;
        }

        /// <summary>
        /// Parse the args against the arguments, then verify the requirements.
        /// </summary>
        /// <exception cref="CommandLineException">An arg is missing, unexpected or not valid, or the values violate
        /// requirements, all of them listed in the message, a line each. The message is meant for the
        /// user</exception>
        internal void ParseArgs(string[] args, string commandPathNames)
        {
            // Parse args, in the order of the definitions.
            List<ParsedArgument> parsedArguments = [];
            var argsIndex = 0;
            foreach (var argument in GetVerifiedDefinitions(commandPathNames))
            {
                var values = argument.IsVariadic ?
                    args[argsIndex..] :
                    args[argsIndex..Math.Min(argsIndex + 1, args.Length)];
                if (values.Length == 0)
                {
                    if (argument.IsOptional)
                        break; //only optional arguments follow
                    throw new CommandLineException($"{commandPathNames}: {argument.Name} is required.");
                }

                foreach (var value in values)
                    argument.ParseValue(value, commandPathNames);
                parsedArguments.Add(new(argument, values));
                argsIndex += values.Length;
            }

            if (argsIndex < args.Length)
                throw new CommandLineException($"{commandPathNames}: unexpected argument '{args[argsIndex]}'.");

            // Verify argument requirements.
            var argumentErrors = Requirements.SelectMany(r => r.ValidateArguments(this, parsedArguments)).ToArray();
            if (argumentErrors.Length == 0)
                return;

            throw new CommandLineException(string.Join(
                Environment.NewLine,
                [$"{commandPathNames}: invalid arguments:", .. argumentErrors.Select(e => "  " + e.Message)]));
        }
    }
}
