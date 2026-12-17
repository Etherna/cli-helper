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

using Etherna.CliHelper.Commands.Models.OptionRequirements;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;

namespace Etherna.CliHelper.Commands.Models
{
    /// <summary>
    /// Base class of the options of a command: their definitions, and the requirements they have to satisfy.
    /// Every option is a public property holding its <see cref="CommandOption"/>, like
    /// <c>public CommandOption&lt;int&gt; Times { get; } = new(null, "--times", "How many times");</c>, declared in
    /// the order of the help, which reads it from the line declaring it.
    /// </summary>
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)]
    public abstract class CommandOptionsBase
    {
        // Properties.
        /// <summary>
        /// Whether some of the options are required, with a <see cref="RequireOneOfOptionRequirement"/>.
        /// </summary>
        public bool AreRequired => Requirements.OfType<RequireOneOfOptionRequirement>().Any();
        /// <summary>
        /// The definitions of the options: the public properties holding a <see cref="CommandOption"/>, in the
        /// order they are declared, the ones of a base class first.
        /// </summary>
        /// <exception cref="InvalidOperationException">The options are not declared as such, or a requirement
        /// references another option</exception>
        public IEnumerable<CommandOption> Definitions => GetVerifiedDefinitions(GetType().Name);
        /// <summary>
        /// The requirements the options have to satisfy, verified after the args are parsed. None by default.
        /// </summary>
        public virtual IEnumerable<OptionRequirementBase> Requirements => [];

        // Methods.
        /// <summary>
        /// Parse the options at the start of args, against these options alone, up to the first arg that is not
        /// an option: a dash alone and a dash followed by a digit, like "-3", are not. A "--" ends the options,
        /// and is counted with them.
        /// Short options compose POSIX style: "-ab" is "-a -b", and an option requiring args ends the group,
        /// taking the rest of it as its first arg ("-nvalue", "-anvalue"), or the following args when nothing
        /// is left ("-an value").
        /// </summary>
        /// <param name="args">Input args</param>
        /// <returns>Found option args counter, the "--" ending them included</returns>
        /// <exception cref="CommandLineException">The args are not valid options, or they violate requirements,
        /// all of them listed in the message. The message is meant for the user, and names no commands path:
        /// these options are parsed out of one</exception>
        /// <exception cref="InvalidOperationException">The options are not declared as such, or a requirement
        /// references another option</exception>
        public int ParseArgs(string[] args)
        {
            ArgumentNullException.ThrowIfNull(args);

            var optionsParser = new OptionsParser();
            optionsParser.AddOptions(this, GetType().Name);

            // Parse options.
            var parsedArgsCount = 0;
            while (parsedArgsCount < args.Length && OptionsParser.IsOption(args[parsedArgsCount]))
                parsedArgsCount = optionsParser.ParseOption(args, parsedArgsCount, null);
            if (parsedArgsCount < args.Length && args[parsedArgsCount] == "--")
                parsedArgsCount++;

            // Verify option requirements.
            optionsParser.ValidateRequirements(null);

            return parsedArgsCount;
        }

        // Protected methods.
        /// <summary>
        /// Append the help of the options to the help of a command, the one declaring them or one below it: a
        /// header, then every option with its names, the names of its values
        /// (<see cref="CommandOption{T1}.ValueName"/>, <see cref="CommandOption{T1, T2}.ValueNames"/>) and its
        /// description, followed for an arg of an enum type by a line listing its values.
        /// </summary>
        /// <param name="help">The builder of the help</param>
        /// <param name="header">The header introducing the options, naming their command in the help of a
        /// command below it</param>
        protected internal virtual void AppendHelp(HelpBuilder help, string header)
        {
            ArgumentNullException.ThrowIfNull(help);
            ArgumentNullException.ThrowIfNull(header);

            var options = Definitions.ToArray();
            if (options.Length == 0)
                return;

            help.AppendHeader(header).AppendLine();
            var descriptionShift = options.Max(o => o.LongName.Length + o.ArgNames.Sum(n => n.Length + 1)) + 4;
            foreach (var option in options)
            {
                help.Append("  ");
                if (option.ShortName is null)
                    help.Append("    ");
                else
                    help.AppendName(option.ShortName).Append(", ");
                help.AppendName(option.LongName);
                var strLen = option.LongName.Length;
                foreach (var argName in option.ArgNames)
                {
                    help.Append(" " + argName);
                    strLen += argName.Length + 1;
                }
                help.Append(new string(' ', descriptionShift - strLen));
                help.AppendLine(option.Description);

                //the values of an enum arg, on a line of their own, in the column of the descriptions
                if (option.AllowedArgValues is { } allowedArgValues)
                    help.Append(new string(' ', 6 + descriptionShift))
                        .AppendLine($"{option.ArgNames[0]}: {string.Join(", ", allowedArgValues)}");
            }
            help.AppendLine();
        }

        // Helpers.
        /// <summary>
        /// Get the definitions, after verifying how they are declared, and that the requirements reference only
        /// them.
        /// </summary>
        /// <param name="ownerName">The commands path of the options, naming them in the errors</param>
        /// <exception cref="InvalidOperationException">A property holds no option, or returns a new one on every
        /// read, or two options are declared on the same line or in different files, or a requirement
        /// references another option</exception>
        internal CommandOption[] GetVerifiedDefinitions(string ownerName)
        {
            var definitions = DefinitionsReader.Read<CommandOption>(
                this,
                GetType(),
                ownerName,
                "Option",
                o => o.LongName,
                o => (o.DeclarationFilePath, o.DeclarationLine));

            var foreignOption = Requirements.SelectMany(r => r.Options).FirstOrDefault(o => !definitions.Contains(o));
            if (foreignOption is not null)
                throw new InvalidOperationException(
                    $"A requirement of command '{ownerName}' references option {foreignOption.LongName}, which is not one of its options");

            return definitions;
        }
    }
}