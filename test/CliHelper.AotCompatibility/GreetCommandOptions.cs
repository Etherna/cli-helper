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
using Etherna.CliHelper.Commands.Models.OptionRequirements;
using System;
using System.Collections.Generic;

namespace Etherna.CliHelper.AotCompatibility
{
    internal sealed class GreetCommandOptions : CommandOptionsBase
    {
        // Properties.
        //options, in the order of the help
        public CommandOption<string> Name { get; } = new("-n", "--name", "Name to greet");
        public CommandOption<int> Times { get; } = new(null, "--times", "How many times to greet", defaultValue: 1);
        public CommandEnumOption<GreetStyle> Style { get; } = new(null, "--style", "How to greet");
        public CommandConvertedOption<char> Mark { get; } =
            new(null, "--mark", "Punctuation closing the greeting", ParseMark, defaultValue: '!');

        public override IEnumerable<OptionRequirementBase> Requirements =>
        [
            new RequireOneOfOptionRequirement(Name),
            new MinValueOptionRequirement<int>(Times, 1)
        ];

        // Helpers.
        private static char ParseMark(string arg) =>
            arg is "!" or "." or "?" ? arg[0] : throw new ArgumentException($"'{arg}' is not a punctuation mark.");
    }
}
