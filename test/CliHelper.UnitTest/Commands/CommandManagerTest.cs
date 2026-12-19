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
using System.Collections.Generic;
using System.Drawing;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Etherna.CliHelper.Commands
{
    public class CommandManagerTest
    {
        // Internal classes.
        // The command tree:
        //   tool        -p/--profile string
        //   └── copy    -f/--force, SOURCE string, built with the workspace of the profile
        // The workspace is a service registered after the parse, from the profile the args give.
        private sealed class CapturingIoService : IIoService
        {
            private readonly StringBuilder output = new();

            public event ConsoleCancelEventHandler? CancelKeyPress
            {
                add => throw new NotSupportedException();
                remove => throw new NotSupportedException();
            }

            public string Output => output.ToString();

            public IDisposable BeginPrefix(string prefix) => throw new NotSupportedException();
            public ConsoleKeyInfo ReadKey(string question, CancellationToken cancellationToken = default) => throw new NotSupportedException();
            public string? ReadLine(string question, CancellationToken cancellationToken = default) => null;
            public void Write(string? value) => throw new NotSupportedException();
            public void Write(string? value, bool addTimeStamp) => throw new NotSupportedException();
            public void Write(string? value, Color foregroundColor) => throw new NotSupportedException();
            public void WriteData(string? value) => output.Append(value);
            public void WriteData(string? value, Color foregroundColor) => output.Append(value);
            public void WriteDataLine(string? value = null) => throw new NotSupportedException();
            public void WriteError(string value) => throw new NotSupportedException();
            public void WriteError(string value, bool addTimeStamp) => throw new NotSupportedException();
            public void WriteErrorLine(string value) => throw new NotSupportedException();
            public void WriteErrorLine(string value, bool addTimeStamp) => throw new NotSupportedException();
            public void WriteException(Exception exception) => throw new NotSupportedException();
            public void WriteLine(string? value = null) => output.AppendLine(value);
            public void WriteLine(string? value, bool addTimeStamp) => throw new NotSupportedException();
            public void WriteProgress(string value) => throw new NotSupportedException();
            public void WriteProgress(string value, bool addTimeStamp) => throw new NotSupportedException();
            public void WriteSuccess(string value) => throw new NotSupportedException();
            public void WriteSuccess(string value, bool addTimeStamp) => throw new NotSupportedException();
            public void WriteSuccessLine(string value) => throw new NotSupportedException();
            public void WriteSuccessLine(string value, bool addTimeStamp) => throw new NotSupportedException();
        }

        [CommandDescription("Copy a file")]
        private sealed class CopyCommand : CommandBase<CopyCommandArguments, CopyCommandOptions>
        {
            private readonly ExecutionRecorder recorder;
            private readonly Workspace workspace;

            public CopyCommand(ExecutionRecorder recorder, Workspace workspace)
            {
                this.recorder = recorder;
                this.workspace = workspace;
                recorder.CreatedCommands.Add(typeof(CopyCommand));
            }

            protected override Task ExecuteAsync(string[] commandArgs, CancellationToken cancellationToken)
            {
                recorder.CopyArguments = Arguments;
                recorder.CopyCancellationToken = cancellationToken;
                recorder.CopyOptions = Options;
                recorder.CopyProfile = workspace.Profile;
                return Task.CompletedTask;
            }
        }

        private sealed class CopyCommandArguments : CommandArgumentsBase
        {
            public CommandArgument<string> Source { get; } = new("SOURCE", "File to copy");
        }

        private sealed class CopyCommandOptions : CommandOptionsBase
        {
            public CommandOption Force { get; } = new("-f", "--force", "Overwrite the target");
        }

        private sealed class ExecutionRecorder
        {
            public CopyCommandArguments? CopyArguments { get; set; }
            public CancellationToken CopyCancellationToken { get; set; }
            public CopyCommandOptions? CopyOptions { get; set; }
            public string? CopyProfile { get; set; }
            public List<Type> CreatedCommands { get; } = [];
            public Type[]? CreatedCommandsAtToolExecution { get; set; }
            public CancellationToken ToolCancellationToken { get; set; }
        }

        [CommandDescription("A tool")]
        private sealed class ToolCommand : CommandWithOptionsBase<ToolCommandOptions>
        {
            private readonly ExecutionRecorder recorder;

            public ToolCommand(ExecutionRecorder recorder)
            {
                this.recorder = recorder;
                recorder.CreatedCommands.Add(typeof(ToolCommand));
            }

            protected override async Task ExecuteAsync(string[] commandArgs, CancellationToken cancellationToken)
            {
                recorder.CreatedCommandsAtToolExecution = [.. recorder.CreatedCommands];
                recorder.ToolCancellationToken = cancellationToken;
                await ExecuteSubCommandAsync(commandArgs, cancellationToken);
            }
        }

        private sealed class ToolCommandOptions : CommandOptionsBase
        {
            public CommandOption<string> Profile { get; } = new("-p", "--profile", "Settings profile");
        }

        private sealed record Workspace(string? Profile);

        // Consts.
        private static readonly string CopyHelp = string.Join(
            Environment.NewLine,
            "tool copy",
            "Copy a file",
            "",
            "Usage:  tool copy [OPTIONS] SOURCE",
            "",
            "Arguments:",
            "  SOURCE string    File to copy",
            "",
            "Options:",
            "  -f, --force    Overwrite the target",
            "",
            "Options of tool:",
            "  -p, --profile string    Settings profile",
            "",
            "Run 'tool copy -h' or 'tool copy --help' to print help.",
            "",
            "");

        // Tests.
        [Fact]
        public async Task ExecuteAsyncCreatesEveryCommandWhenThePathReachesIt()
        {
            // Setup.
            var (services, commandLine) = Parse("copy", "a.txt");
            services.AddSingleton(new Workspace(null));
            await using var provider = services.BuildServiceProvider();
            var recorder = provider.GetRequiredService<ExecutionRecorder>();
            var createdCommandsBeforeExecution = recorder.CreatedCommands.ToArray();

            // Action.
            await provider.GetRequiredService<ICommandManager>().ExecuteAsync(commandLine);

            // Assert.
            Assert.Empty(createdCommandsBeforeExecution);
            Assert.Equal([typeof(ToolCommand)], recorder.CreatedCommandsAtToolExecution);
            Assert.Equal([typeof(ToolCommand), typeof(CopyCommand)], recorder.CreatedCommands);
        }

        // The profile is a root option given after the sub command, and the workspace built from it is a
        // dependency of the sub command: the args are parsed before the services are configured, and the
        // commands are created after that.
        [Fact]
        public async Task ExecuteAsyncExecutesThePathWithTheServicesConfiguredFromTheParsedArgs()
        {
            // Setup.
            var (services, commandLine) = Parse("copy", "-f", "-p", "work", "a.txt");
            services.AddSingleton(new Workspace(commandLine.GetOptions<ToolCommandOptions>().Profile.Value));
            await using var provider = services.BuildServiceProvider();

            // Action.
            await provider.GetRequiredService<ICommandManager>().ExecuteAsync(commandLine);

            // Assert.
            var recorder = provider.GetRequiredService<ExecutionRecorder>();
            Assert.Equal("work", recorder.CopyProfile);
            Assert.Same(commandLine.GetArguments<CopyCommandArguments>(), recorder.CopyArguments);
            Assert.Same(commandLine.GetOptions<CopyCommandOptions>(), recorder.CopyOptions);
            Assert.Equal("a.txt", commandLine.GetArguments<CopyCommandArguments>().Source.Value);
            Assert.True(commandLine.GetOptions<CopyCommandOptions>().Force.IsFound);
        }

        [Fact]
        public async Task ExecuteAsyncGivesTheCancellationTokenToEveryCommandOfThePath()
        {
            // Setup.
            using var cancellation = new CancellationTokenSource();
            var (services, commandLine) = Parse("copy", "a.txt");
            services.AddSingleton(new Workspace(null));
            await using var provider = services.BuildServiceProvider();

            // Action.
            await provider.GetRequiredService<ICommandManager>().ExecuteAsync(commandLine, cancellation.Token);

            // Assert.
            var recorder = provider.GetRequiredService<ExecutionRecorder>();
            Assert.Equal(cancellation.Token, recorder.ToolCancellationToken);
            Assert.Equal(cancellation.Token, recorder.CopyCancellationToken);
        }

        // The workspace the copy command asks for is not registered: creating it would fail.
        [Theory]
        [InlineData("copy")]
        [InlineData("copy", "--help")]
        public async Task ExecuteAsyncPrintsTheHelpCreatingNoCommand(params string[] args)
        {
            // Setup.
            var (services, commandLine) = Parse(args);
            await using var provider = services.BuildServiceProvider();
            var commandManager = provider.GetRequiredService<ICommandManager>();

            // Action.
            await commandManager.ExecuteAsync(commandLine);

            // Assert.
            Assert.Equal(CopyHelp, ((CapturingIoService)commandManager.IoService).Output);
            Assert.Empty(provider.GetRequiredService<ExecutionRecorder>().CreatedCommands);
        }

        // Helpers.
        // Registers the command tree, and parses the args before any other service is configured.
        private static (ServiceCollection Services, ParsedCommandLine CommandLine) Parse(params string[] args)
        {
            var services = new ServiceCollection();
            services.AddSingleton<ExecutionRecorder>();
            var commandLine = services.AddCliHelper(new CapturingIoService())
                .AddCommand<ToolCommand>(tool => tool
                    .AddCommand<CopyCommand>())
                .Parse<ToolCommand>(args);

            return (services, commandLine);
        }
    }
}
