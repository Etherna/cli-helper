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
using System.Threading;
using System.Threading.Tasks;

namespace Etherna.CliHelper.AotCompatibility
{
    // Built with a service configured from the args, and reading the options of the command above it.
    [CommandDescription("Print a stamped text", Details = "The mark of the ink comes first, the one of stamp last.")]
    internal sealed class PrintCommand(StampInk ink) : CommandWithArgumentsBase<PrintCommandArguments>
    {
        // Protected methods.
        protected override Task ExecuteAsync(string[] commandArgs, CancellationToken cancellationToken)
        {
            var parentMark = GetParentCommand<StampCommand>().Options.Mark.Value;
            IoService.WriteLine($"{ink.Mark} {Arguments.Text.Value} {parentMark}");
            return Task.CompletedTask;
        }
    }
}
