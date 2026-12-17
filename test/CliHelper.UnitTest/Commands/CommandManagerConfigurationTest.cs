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
using Etherna.CliHelper.Services;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using Xunit;

namespace Etherna.CliHelper.Commands
{
    public class CommandManagerConfigurationTest
    {
        // Internal classes.
        // The command tree:
        //   tool          -p/--profile string, --retries int32 (min 1)
        //   ├── copy      -f/--force, SOURCE string, [TARGET string]
        //   ├── status    runs with no args
        //   └── remote    NAME string, its own argument beside its sub command
        //       └── add   runs with no args
        // The service collection it is registered on is never built into a container: the parse reads the
        // command types, and creates no command.
        [CommandDescription("Add a remote", PrintHelpWithNoArgs = false)]
        private sealed class AddCommand : CommandBase;

        [CommandDescription("Copy a file")]
        private sealed class CopyCommand : CommandBase<CopyCommandArguments, CopyCommandOptions>;

        private sealed class CopyCommandArguments : CommandArgumentsBase
        {
            public CommandArgument<string> Source { get; } = new("SOURCE", "File to copy");
            public CommandArgument<string> Target { get; } = new("TARGET", "Where to copy it", isOptional: true);
        }

        private sealed class CopyCommandOptions : CommandOptionsBase
        {
            public CommandOption Force { get; } = new("-f", "--force", "Overwrite the target");
        }

        [CommandDescription("Not a command of the tree")]
        private sealed class OrphanCommand : CommandBase;

        [CommandDescription("Show a remote")]
        private sealed class RemoteCommand : CommandWithArgumentsBase<RemoteCommandArguments>;

        private sealed class RemoteCommandArguments : CommandArgumentsBase
        {
            public CommandArgument<string> Name { get; } = new("NAME", "Remote to show");
        }

        [CommandDescription("Print the status", PrintHelpWithNoArgs = false)]
        private sealed class StatusCommand : CommandBase;

        [CommandDescription("A tool")]
        private sealed class ToolCommand : CommandWithOptionsBase<ToolCommandOptions>;

        private sealed class ToolCommandOptions : CommandOptionsBase
        {
            public CommandOption<string> Profile { get; } = new("-p", "--profile", "Settings profile");
            public CommandOption<int> Retries { get; } = new(null, "--retries", "Retries", defaultValue: 1);

            public override IEnumerable<OptionRequirementBase> Requirements =>
            [
                new MinValueOptionRequirement<int>(Retries, 1)
            ];
        }

        // Tests.
        // Like a run, which prints the help of the command reached so far: the args following the request are
        // not read, nothing is verified, and no arguments are set.
        [Theory]
        [InlineData("copy")]                             //nothing follows a command printing its help with no args
        [InlineData("copy", "-h")]                       //without its required argument
        [InlineData("--retries", "0", "copy", "--help")] //with a violated requirement
        public void ParseAsksForTheHelpInsteadOfVerifyingTheArgs(params string[] args)
        {
            // Action.
            var commandLine = BuildConfiguration().Parse<ToolCommand>(args);

            // Assert.
            Assert.True(commandLine.IsHelpRequested);
            Assert.Equal([typeof(ToolCommand), typeof(CopyCommand)], commandLine.CommandPathTypes);
            Assert.Empty(commandLine.CommandArgs);
            Assert.Throws<InvalidOperationException>(commandLine.GetArguments<CopyCommandArguments>);
        }

        [Fact]
        public void ParseCreatesNewOptionsAndArgumentsAtEveryParse()
        {
            // Setup.
            var configuration = BuildConfiguration();
            var first = configuration.Parse<ToolCommand>(["-p", "work", "copy", "a.txt"]);

            // Action.
            var second = configuration.Parse<ToolCommand>(["copy", "-f", "b.txt"]);

            // Assert.
            Assert.Equal("work", first.GetOptions<ToolCommandOptions>().Profile.Value);
            Assert.False(first.GetOptions<CopyCommandOptions>().Force.IsFound);
            Assert.Equal("a.txt", first.GetArguments<CopyCommandArguments>().Source.Value);
            Assert.Null(second.GetOptions<ToolCommandOptions>().Profile.Value);
            Assert.True(second.GetOptions<CopyCommandOptions>().Force.IsFound);
            Assert.Equal("b.txt", second.GetArguments<CopyCommandArguments>().Source.Value);
        }

        // A command with sub commands and arguments of its own takes the args selecting none of them.
        [Fact]
        public void ParseGivesTheArgsSelectingNoSubCommandToTheArgumentsOfTheCommand()
        {
            // Action.
            var commandLine = BuildConfiguration().Parse<ToolCommand>(["remote", "origin"]);

            // Assert.
            Assert.Equal([typeof(ToolCommand), typeof(RemoteCommand)], commandLine.CommandPathTypes);
            Assert.Equal("origin", commandLine.GetArguments<RemoteCommandArguments>().Name.Value);
        }

        // The options of a command are accepted anywhere after it, like in a run: a root option following a sub
        // command is read too.
        [Theory]
        [InlineData("-p", "work", "copy", "-f", "a.txt", "b.txt")]
        [InlineData("copy", "-f", "-p", "work", "a.txt", "b.txt")]
        [InlineData("copy", "-fpwork", "a.txt", "b.txt")]
        public void ParseReadsTheOptionsOfThePathAndTheArgumentsOfItsLastCommand(params string[] args)
        {
            // Action.
            var commandLine = BuildConfiguration().Parse<ToolCommand>(args);

            // Assert.
            Assert.False(commandLine.IsHelpRequested);
            Assert.Equal([typeof(ToolCommand), typeof(CopyCommand)], commandLine.CommandPathTypes);
            Assert.Equal(["a.txt", "b.txt"], commandLine.CommandArgs);
            Assert.Equal("work", commandLine.GetOptions<ToolCommandOptions>().Profile.Value);
            Assert.True(commandLine.GetOptions<CopyCommandOptions>().Force.IsFound);
            Assert.Equal("a.txt", commandLine.GetArguments<CopyCommandArguments>().Source.Value);
            Assert.Equal("b.txt", commandLine.GetArguments<CopyCommandArguments>().Target.Value);
        }

        [Fact]
        public void ParseRejectsACommandTypeOutOfTheTree()
        {
            // Setup.
            var configuration = BuildConfiguration();

            // Action and assert.
            var exception = Assert.Throws<InvalidOperationException>(
                () => configuration.Parse<OrphanCommand>([]));
            Assert.Equal("Unregistered command type OrphanCommand", exception.Message);
        }

        [Theory]
        [InlineData(new[] { "copy", "-x", "a.txt" }, "tool copy: '-x' is not a valid option.")]
        [InlineData(new[] { "copy", "-f" }, "tool copy: SOURCE is required.")]
        [InlineData(new[] { "copy", "a.txt", "b.txt", "c.txt" }, "tool copy: unexpected argument 'c.txt'.")]
        [InlineData(new[] { "--retries", "x", "status" }, "tool: 'x' is not valid for --retries int32.")]
        [InlineData(new[] { "vimeo" }, "tool: 'vimeo' is not a valid command.")]
        [InlineData(new[] { "-p", "work" }, "tool: COMMAND is required.")] //only options follow the command
        public void ParseRejectsInvalidArgs(string[] args, string expectedMessage)
        {
            // Setup.
            var configuration = BuildConfiguration();

            // Action and assert.
            var exception = Assert.Throws<CommandLineException>(
                () => configuration.Parse<ToolCommand>(args));
            Assert.Equal(expectedMessage, exception.Message);
        }

        [Fact]
        public void ParseListsTheViolatedRequirementsInTheException()
        {
            // Setup.
            var configuration = BuildConfiguration();

            // Action and assert.
            var exception = Assert.Throws<CommandLineException>(
                () => configuration.Parse<ToolCommand>(["status", "--retries", "0"]));
            Assert.Equal(
                $"tool status: invalid options:{Environment.NewLine}  --retries has min value 1.",
                exception.Message);
        }

        // A command with arguments of its own takes none when the args select one of its sub commands.
        [Fact]
        public void ParseSetsTheArgumentsOfTheLastCommandOfThePathOnly()
        {
            // Action.
            var commandLine = BuildConfiguration().Parse<ToolCommand>(["remote", "add"]);

            // Assert.
            Assert.Equal([typeof(ToolCommand), typeof(RemoteCommand), typeof(AddCommand)], commandLine.CommandPathTypes);
            var exception = Assert.Throws<InvalidOperationException>(commandLine.GetArguments<RemoteCommandArguments>);
            Assert.Equal(
                "The args of 'tool remote add' set no arguments RemoteCommandArguments: they set the ones of the last command of the path, unless they ask for its help",
                exception.Message);
        }

        // The path starts from the command the args are parsed from: the options of the commands above it are
        // not part of it.
        [Fact]
        public void ParseStartsThePathFromTheCommandItIsGiven()
        {
            // Setup.
            var configuration = BuildConfiguration();

            // Action.
            var commandLine = configuration.Parse<CopyCommand>(["-f", "a.txt"]);

            // Assert.
            Assert.Equal([typeof(CopyCommand)], commandLine.CommandPathTypes);
            Assert.True(commandLine.GetOptions<CopyCommandOptions>().Force.IsFound);
            var exception = Assert.Throws<CommandLineException>(
                () => configuration.Parse<CopyCommand>(["-p", "work", "a.txt"]));
            Assert.Equal("tool copy: '-p' is not a valid option.", exception.Message);
        }

        // Helpers.
        private static ICommandManagerConfiguration BuildConfiguration() =>
            new ServiceCollection().AddCliHelper(new ConsoleIoService())
                .AddCommand<ToolCommand>(tool => tool
                    .AddCommand<CopyCommand>()
                    .AddCommand<StatusCommand>()
                    .AddCommand<RemoteCommand>(remote => remote
                        .AddCommand<AddCommand>()));
    }
}
