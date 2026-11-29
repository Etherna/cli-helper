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
using Etherna.CliHelper.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Etherna.CliHelper.Commands.Models
{
    /// <summary>
    /// Base class of the arguments of a command: their definitions, and the requirements they have to satisfy.
    /// The arguments take the args following the commands path and its options, converted, before any command
    /// of the path is executed.
    /// </summary>
    public abstract class CommandArgumentsBase
    {
        // Properties.
        /// <summary>
        /// The definitions of the arguments, in the order they take the args. Only optional arguments can follow
        /// an optional argument, and only the last argument can be variadic.
        /// </summary>
        public abstract IEnumerable<CommandArgument> Definitions { get; }
        /// <summary>
        /// The requirements the arguments have to satisfy, verified after the args are parsed. None by default.
        /// </summary>
        public virtual IEnumerable<ArgumentRequirementBase> Requirements => [];

        // Helpers.
        /// <summary>
        /// Get the definitions, after verifying their names and their order.
        /// </summary>
        /// <exception cref="InvalidOperationException">A name is defined more than once, a required argument
        /// follows an optional one, or a variadic argument is not the last one</exception>
        internal CommandArgument[] GetVerifiedDefinitions(string commandPathNames)
        {
            var definitions = Definitions.ToArray();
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
            return definitions;
        }

        /// <summary>
        /// Parse the args against the arguments, then verify the requirements, reporting all the violated ones.
        /// </summary>
        /// <exception cref="ArgumentException">An arg is missing, unexpected or not valid, or it violates a
        /// requirement. The message is meant for the user</exception>
        internal void ParseArgs(string[] args, string commandPathNames, IIoService ioService)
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
                    throw new ArgumentException($"{commandPathNames}: {argument.Name} is required.");
                }

                foreach (var value in values)
                    argument.ParseValue(value, commandPathNames);
                parsedArguments.Add(new(argument, values));
                argsIndex += values.Length;
            }

            if (argsIndex < args.Length)
                throw new ArgumentException($"{commandPathNames}: unexpected argument '{args[argsIndex]}'.");

            // Verify argument requirements.
            var argumentErrors = Requirements.SelectMany(r => r.ValidateArguments(this, parsedArguments)).ToArray();
            if (argumentErrors.Length == 0)
                return;

            var errorStrBuilder = new StringBuilder();
            errorStrBuilder.AppendLine("Invalid arguments:");
            foreach (var error in argumentErrors)
                errorStrBuilder.AppendLine("  " + error.Message);

            ioService.WriteError(errorStrBuilder.ToString());

            throw new ArgumentException("Errors with command arguments");
        }
    }
}
