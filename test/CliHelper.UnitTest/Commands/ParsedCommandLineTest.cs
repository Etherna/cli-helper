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
using Microsoft.Extensions.DependencyInjection;
using System;
using Xunit;

namespace Etherna.CliHelper.Commands
{
    public class ParsedCommandLineTest
    {
        // Internal classes.
        // The command tree:
        //   tool        -p/--profile string
        //   ├── copy    SOURCE string
        //   └── move    -f/--force, SOURCE string
        [CommandDescription("Copy a file")]
        private sealed class CopyCommand : CommandWithArgumentsBase<CopyCommandArguments>;

        private sealed class CopyCommandArguments : CommandArgumentsBase
        {
            public CommandArgument<string> Source { get; } = new("SOURCE", "File to copy");
        }

        [CommandDescription("Move a file")]
        private sealed class MoveCommand : CommandBase<MoveCommandArguments, MoveCommandOptions>;

        private sealed class MoveCommandArguments : CommandArgumentsBase
        {
            public CommandArgument<string> Source { get; } = new("SOURCE", "File to move");
        }

        private sealed class MoveCommandOptions : CommandOptionsBase
        {
            public CommandOption Force { get; } = new("-f", "--force", "Overwrite the target");
        }

        [CommandDescription("A tool")]
        private sealed class ToolCommand : CommandWithOptionsBase<ToolCommandOptions>;

        private sealed class ToolCommandOptions : CommandOptionsBase
        {
            public CommandOption<string> Profile { get; } = new("-p", "--profile", "Settings profile");
        }

        // Tests.
        [Fact]
        public void GetArgumentsRejectsArgumentsTheArgsDontSet()
        {
            // Setup.
            var commandLine = Parse("copy", "a.txt");

            // Action and assert.
            var exception = Assert.Throws<InvalidOperationException>(commandLine.GetArguments<MoveCommandArguments>);
            Assert.Equal(
                "The args of 'tool copy' set no arguments MoveCommandArguments: they set the ones of the last command of the path, unless they ask for its help",
                exception.Message);
        }

        [Fact]
        public void GetOptionsRejectsOptionsNoCommandOfThePathDeclares()
        {
            // Setup.
            var commandLine = Parse("copy", "a.txt");

            // Action and assert.
            var exception = Assert.Throws<InvalidOperationException>(commandLine.GetOptions<MoveCommandOptions>);
            Assert.Equal("No command of 'tool copy' declares the options MoveCommandOptions", exception.Message);
        }

        // Helpers.
        private static ParsedCommandLine Parse(params string[] args) =>
            new ServiceCollection().AddCliHelper(new ConsoleIoService())
                .AddCommand<ToolCommand>(tool => tool
                    .AddCommand<CopyCommand>()
                    .AddCommand<MoveCommand>())
                .Parse<ToolCommand>(args);
    }
}
