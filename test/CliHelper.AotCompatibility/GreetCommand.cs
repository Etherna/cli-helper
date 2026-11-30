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
using System.Threading.Tasks;

namespace Etherna.CliHelper.AotCompatibility
{
    internal sealed class GreetCommand : CommandBase
    {
        // Properties.
        public override string Description => "Greet someone";
        public override GreetCommandOptions Options { get; } = new();

        // Protected methods.
        protected override Task ExecuteAsync(string[] commandArgs)
        {
            var greeting = $"Hello {Options.Name.Value}{Options.Mark.Value}";
            for (var i = 0; i < Options.Times.Value; i++)
                IoService.WriteLine(Options.Style.Value == GreetStyle.Loud ? greeting.ToUpperInvariant() : greeting);
            return Task.CompletedTask;
        }
    }
}
