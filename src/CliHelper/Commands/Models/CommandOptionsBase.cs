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
using Etherna.CliHelper.Services;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq;
using System.Text;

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
        /// Parse the options at the start of args, against these options alone.
        /// Short options compose POSIX style: "-ab" is "-a -b", and an option requiring args ends the group,
        /// taking the rest of it as its first arg ("-nvalue", "-anvalue"), or the following args when nothing
        /// is left ("-an value").
        /// </summary>
        /// <param name="args">Input args</param>
        /// <param name="ioService">Where to report the violated requirements</param>
        /// <returns>Found option args counter</returns>
        /// <exception cref="ArgumentException">The args are not valid options, or they violate a requirement.
        /// The message is meant for the user, and names no commands path: these options are parsed out of
        /// one</exception>
        /// <exception cref="InvalidOperationException">The options are not declared as such, or a requirement
        /// references another option</exception>
        public int ParseArgs(
            string[] args,
            IIoService ioService)
        {
            ArgumentNullException.ThrowIfNull(args);
            ArgumentNullException.ThrowIfNull(ioService);

            var optionsParser = new OptionsParser();
            optionsParser.AddOptions(this, GetType().Name);

            // Parse options.
            var parsedArgsCount = 0;
            while (parsedArgsCount < args.Length && args[parsedArgsCount].StartsWith('-'))
                parsedArgsCount = optionsParser.ParseOption(args, parsedArgsCount, null);

            // Verify option requirements.
            optionsParser.ValidateRequirements(ioService);

            return parsedArgsCount;
        }

        // Protected methods.
        /// <summary>
        /// Append the help of the options to the help of a command, the one declaring them or one below it: a
        /// header, then every option with its names, the types of the args it requires and its description.
        /// </summary>
        /// <param name="strBuilder">The builder of the help</param>
        /// <param name="header">The line introducing the options, naming their command in the help of a
        /// command below it</param>
        protected internal virtual void AppendHelp(StringBuilder strBuilder, string header)
        {
            ArgumentNullException.ThrowIfNull(strBuilder);

            var options = Definitions.ToArray();
            if (options.Length == 0)
                return;

            strBuilder.AppendLine(header);
            var descriptionShift = options.Max(o => o.LongName.Length + o.RequiredArgTypes.Sum(t => t.Name.Length + 1)) + 4;
            foreach (var option in options)
            {
                strBuilder.Append("  ");
                strBuilder.Append(option.ShortName is null ? "    " : option.ShortName + ", ");
                strBuilder.Append(option.LongName);
                var strLen = option.LongName.Length;
                foreach (var reqArgType in option.RequiredArgTypes)
                {
                    strBuilder.Append(' ');
                    strBuilder.Append(reqArgType.Name.ToLower(CultureInfo.InvariantCulture));
                    strLen += reqArgType.Name.Length + 1;
                }
                strBuilder.Append(' ', descriptionShift - strLen);
                strBuilder.AppendLine(option.Description);
            }
            strBuilder.AppendLine();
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