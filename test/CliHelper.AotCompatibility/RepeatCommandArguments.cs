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
using Etherna.CliHelper.Commands.Models.ArgumentRequirements;
using System.Collections.Generic;

namespace Etherna.CliHelper.AotCompatibility
{
    internal sealed class RepeatCommandArguments : CommandArgumentsBase
    {
        // Fields.
        private readonly List<string> words = [];

        // Properties.
        public override IEnumerable<CommandArgument> Definitions =>
        [
            new CommandArgument<int>("TIMES", "How many times to repeat", v => Times = v),
            new CommandArgument<string>("WORD", "Words to repeat", words.Add, isVariadic: true)
        ];
        public override IEnumerable<ArgumentRequirementBase> Requirements =>
        [
            new MinValueArgumentRequirement("TIMES", 1)
        ];
        public int Times { get; private set; }
        public IReadOnlyList<string> Words => words;
    }
}
