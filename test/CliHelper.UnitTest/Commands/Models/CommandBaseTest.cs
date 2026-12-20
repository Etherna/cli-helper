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
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Etherna.CliHelper.Commands.Models
{
    public class CommandBaseTest
    {
        // Internal classes.
        // The command tree:
        //   root      -k/--api-key string converted by the application, -i/--ignore-update, --retries int (min 1)
        //   ├── resource    aliases res, r
        //   │   ├── fund    -p/--pin, -t/--traffic (one required), taking the command args as they are
        //   │   ├── list    alias ls, -a/--all, -h/--hidden
        //   │   └── key     runs with no args, reading the api key of the root from its parent commands
        //   ├── echo        runs with no args
        //   ├── stale       -s/--stale, an option returning a new instance on every read
        //   ├── index       -i/--index-filename string, conflicting with the root short name
        //   └── tag         -x/--api-key, conflicting with the root long name
        private sealed class CapturingIoService : IIoService
        {
            private readonly StringBuilder error = new();
            private readonly StringBuilder output = new();

            public event ConsoleCancelEventHandler? CancelKeyPress
            {
                add => throw new NotSupportedException();
                remove => throw new NotSupportedException();
            }

            public List<(string? Value, Color Color)> ColoredWrites { get; } = [];
            public string Error => error.ToString();
            public string Output => output.ToString();

            public IDisposable BeginPrefix(string prefix) => throw new NotSupportedException();
            public ConsoleKeyInfo ReadKey(string question, CancellationToken cancellationToken = default) => throw new NotSupportedException();
            public string? ReadLine(string question, CancellationToken cancellationToken = default) => null;
            public void Write(string? value) => throw new NotSupportedException();
            public void Write(string? value, bool addTimeStamp) => throw new NotSupportedException();
            public void Write(string? value, Color foregroundColor) => throw new NotSupportedException();
            public void WriteData(string? value) => output.Append(value);
            public void WriteData(string? value, Color foregroundColor)
            {
                ColoredWrites.Add((value, foregroundColor));
                output.Append(value);
            }
            public void WriteDataLine(string? value = null) => throw new NotSupportedException();
            public void WriteError(string value) => error.Append(value);
            public void WriteError(string value, bool addTimeStamp) => throw new NotSupportedException();
            public void WriteErrorLine(string value) => error.AppendLine(value);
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

        [CommandDescription("Echo args", PrintHelpWithNoArgs = false)]
        private sealed class EchoCommand(ExecutionRecorder recorder) : CommandBase
        {
            protected override Task ExecuteAsync(string[] commandArgs, CancellationToken cancellationToken)
            {
                recorder.EchoArgs = commandArgs;
                return Task.CompletedTask;
            }
        }

        private sealed class ExecutionRecorder
        {
            public List<Type> CreatedCommands { get; } = [];
            public Type[]? CreatedCommandsAtRootExecution { get; set; }
            public string[]? EchoArgs { get; set; }
            public string[]? FundArgs { get; set; }
            public CancellationToken FundCancellationToken { get; set; }
            public bool FundPin { get; set; }
            public bool FundTraffic { get; set; }
            public string? KeyApiKey { get; set; }
            public List<Type> KeyParentCommands { get; } = [];
            public bool ListAll { get; set; }
            public bool ListExecuted { get; set; }
            public bool ListHidden { get; set; }
            public string? RootApiKey { get; set; }
            public string[]? RootArgs { get; set; }
            public CancellationToken RootCancellationToken { get; set; }
            public bool RootExecuted { get; set; }
            public bool RootIgnoreUpdate { get; set; }
        }

        [CommandDescription("Fund a resource", Details = """
            Pinning keeps the resource on the nodes.
            Traffic pays for its downloads.
            """)]
        private sealed class FundCommand : CommandWithOptionsBase<FundCommandOptions>
        {
            private readonly ExecutionRecorder recorder;

            public FundCommand(ExecutionRecorder recorder)
            {
                this.recorder = recorder;
                recorder.CreatedCommands.Add(typeof(FundCommand));
            }

            protected override Task ExecuteAsync(string[] commandArgs, CancellationToken cancellationToken)
            {
                recorder.FundArgs = commandArgs;
                recorder.FundCancellationToken = cancellationToken;
                recorder.FundPin = Options.Pin.IsFound;
                recorder.FundTraffic = Options.Traffic.IsFound;
                return Task.CompletedTask;
            }
        }

        private sealed class FundCommandOptions : CommandOptionsBase
        {
            public CommandOption Pin { get; } = new("-p", "--pin", "Fund pinning");
            public CommandOption Traffic { get; } = new("-t", "--traffic", "Fund traffic");

            public override IEnumerable<OptionRequirementBase> Requirements =>
            [
                new RequireOneOfOptionRequirement(Pin, Traffic)
            ];
        }

        [CommandDescription("Index things")]
        private sealed class IndexCommand : CommandWithOptionsBase<IndexCommandOptions>
        {
            protected override Task ExecuteAsync(string[] commandArgs, CancellationToken cancellationToken) => Task.CompletedTask;
        }

        private sealed class IndexCommandOptions : CommandOptionsBase
        {
            public CommandOption<string> IndexFilename { get; } = new("-i", "--index-filename", "Index file name");
        }

        // Reads what the root holds going up through the commands that dispatched to it.
        [CommandDescription("Read the api key of the root", PrintHelpWithNoArgs = false)]
        private sealed class KeyCommand(ExecutionRecorder recorder) : CommandBase
        {
            protected override Task ExecuteAsync(string[] commandArgs, CancellationToken cancellationToken)
            {
                recorder.KeyApiKey = GetParentCommand<RootCommand>().Options.ApiKey.Value;
                for (var command = ParentCommand; command is not null; command = command.ParentCommand)
                    recorder.KeyParentCommands.Add(command.GetType());
                return Task.CompletedTask;
            }
        }

        [CommandAlias("ls")]
        [CommandDescription("List resources")]
        private sealed class ListCommand(ExecutionRecorder recorder) : CommandWithOptionsBase<ListCommandOptions>
        {
            protected override Task ExecuteAsync(string[] commandArgs, CancellationToken cancellationToken)
            {
                recorder.ListExecuted = true;
                recorder.ListAll = Options.All.IsFound;
                recorder.ListHidden = Options.Hidden.IsFound;
                return Task.CompletedTask;
            }
        }

        private sealed class ListCommandOptions : CommandOptionsBase
        {
            public CommandOption All { get; } = new("-a", "--all", "List all");
            public CommandOption Hidden { get; } = new("-h", "--hidden", "List hidden");
        }

        [CommandAlias("res")]
        [CommandAlias("r")]
        [CommandDescription("Manage resources")]
        private sealed class ResourceCommand : CommandBase
        {
            public ResourceCommand(ExecutionRecorder recorder) =>
                recorder.CreatedCommands.Add(typeof(ResourceCommand));
        }

        [CommandDescription("Root command")]
        private sealed class RootCommand : CommandWithOptionsBase<RootCommandOptions>
        {
            private readonly ExecutionRecorder recorder;

            public RootCommand(ExecutionRecorder recorder)
            {
                this.recorder = recorder;
                recorder.CreatedCommands.Add(typeof(RootCommand));
            }

            // Reads its options before dispatching, like a root checking for updates.
            protected override async Task ExecuteAsync(string[] commandArgs, CancellationToken cancellationToken)
            {
                recorder.CreatedCommandsAtRootExecution = [.. recorder.CreatedCommands];
                recorder.RootArgs = commandArgs;
                recorder.RootCancellationToken = cancellationToken;
                recorder.RootExecuted = true;
                recorder.RootApiKey = Options.ApiKey.Value;
                recorder.RootIgnoreUpdate = Options.IgnoreUpdate.IsFound;
                await ExecuteSubCommandAsync(commandArgs, cancellationToken);
            }
        }

        private sealed class RootCommandOptions : CommandOptionsBase
        {
            public CommandConvertedOption<string> ApiKey { get; } = new("-k", "--api-key", "Api key", ParseApiKey);
            public CommandOption IgnoreUpdate { get; } = new("-i", "--ignore-update", "Ignore updates");
            public CommandOption<int> Retries { get; } = new(null, "--retries", "Retries", defaultValue: 1);

            public override IEnumerable<OptionRequirementBase> Requirements =>
            [
                new MinValueOptionRequirement<int>(Retries, 1)
            ];

            private static string ParseApiKey(string arg) =>
                arg.Length != 0 && !arg.Any(char.IsWhiteSpace)
                    ? arg
                    : throw new ArgumentException($"'{arg}' is not an api key.");
        }

        private sealed record RunResult(
            ExecutionRecorder Recorder,
            CapturingIoService Io,
            Exception? Exception);

        [CommandDescription("Return a new option on every read")]
        private sealed class StaleCommand : CommandWithOptionsBase<StaleCommandOptions>;

        private sealed class StaleCommandOptions : CommandOptionsBase
        {
            public CommandOption Stale => new("-s", "--stale", "Stale flag");
        }

        [CommandDescription("Tag things")]
        private sealed class TagCommand : CommandWithOptionsBase<TagCommandOptions>
        {
            protected override Task ExecuteAsync(string[] commandArgs, CancellationToken cancellationToken) => Task.CompletedTask;
        }

        private sealed class TagCommandOptions : CommandOptionsBase
        {
            public CommandOption<string> ApiKey { get; } = new("-x", "--api-key", "Tag api key");
        }

        // Consts.
        private static readonly string FundHelp = JoinLines(
            "root resource fund",
            "Fund a resource",
            "",
            "Usage:  root resource fund OPTIONS",
            "",
            "Options:",
            "  -p, --pin        Fund pinning",
            "  -t, --traffic    Fund traffic",
            "",
            "Options of root:",
            "  -k, --api-key string    Api key",
            "  -i, --ignore-update     Ignore updates",
            "      --retries int32     Retries",
            "",
            "Option requirements:",
            "  --pin, --traffic at least one is required.",
            "  --retries has min value 1.",
            "",
            "Pinning keeps the resource on the nodes.",
            "Traffic pays for its downloads.",
            "",
            "Run 'root resource fund -h' or 'root resource fund --help' to print help.",
            "");

        private static readonly string ResourceHelp = JoinLines(
            "root resource",
            "Manage resources",
            "",
            "Usage:  root resource [OPTIONS] COMMAND",
            "",
            "Aliases:  res, r",
            "",
            "Commands:",
            "  fund    Fund a resource",
            "  list    List resources",
            "  key     Read the api key of the root",
            "",
            "Options of root:",
            "  -k, --api-key string    Api key",
            "  -i, --ignore-update     Ignore updates",
            "      --retries int32     Retries",
            "",
            "Option requirements:",
            "  --retries has min value 1.",
            "",
            "Run 'root resource -h' or 'root resource --help' to print help.",
            "");

        private static readonly string RootHelp = JoinLines(
            "root",
            "Root command",
            "",
            "Usage:  root [OPTIONS] COMMAND",
            "",
            "Commands:",
            "  resource    Manage resources",
            "  echo        Echo args",
            "  stale       Return a new option on every read",
            "  index       Index things",
            "  tag         Tag things",
            "",
            "Options:",
            "  -k, --api-key string    Api key",
            "  -i, --ignore-update     Ignore updates",
            "      --retries int32     Retries",
            "",
            "Option requirements:",
            "  --retries has min value 1.",
            "",
            "Run 'root -h' or 'root --help' to print help.",
            "Run 'root COMMAND -h' or 'root COMMAND --help' for more information on a command.",
            "");

        // Data.
        public static TheoryData<string[], string> HelpArgs => new()
        {
            { [], RootHelp },                                     //nothing follows the root
            { ["-h"], RootHelp },
            { ["--help"], RootHelp },
            { ["-k", "KEY", "-h"], RootHelp },                    //after options
            { ["resource"], ResourceHelp },                       //nothing follows an intermediate command
            { ["res"], ResourceHelp },                            //reached by an alias, named by its name
            { ["-i", "resource"], ResourceHelp },
            { ["resource", "-h"], ResourceHelp },
            { ["resource", "fund"], FundHelp },                   //nothing follows the leaf
            { ["resource", "fund", "--help"], FundHelp },
            { ["resource", "fund", "-p", "-h"], FundHelp },       //after options
            { ["resource", "-h", "fund", "-p"], ResourceHelp },   //help of the command reached so far
            { ["resource", "fund", "-p", "RES_ID", "-h"], FundHelp } //among the command args
        };

        // The title, the headers and the names the user types are colored, the rest of the help is not.
        public static TheoryData<HelpColors, (string?, Color)[]> HelpColorsAndColoredWrites
        {
            get
            {
                (string?, Color)[] headersAndNames =
                [
                    ("Usage:", Color.Orange),
                    ("Aliases:", Color.Orange),
                    ("res", Color.Teal),
                    ("r", Color.Teal),
                    ("Commands:", Color.Orange),
                    ("fund", Color.Teal),
                    ("list", Color.Teal),
                    ("key", Color.Teal),
                    ("Options of root:", Color.Orange),
                    ("-k", Color.Teal),
                    ("--api-key", Color.Teal),
                    ("-i", Color.Teal),
                    ("--ignore-update", Color.Teal),
                    ("--retries", Color.Teal),
                    ("Option requirements:", Color.Orange)
                ];

                return new()
                {
                    {
                        new HelpColors { Header = Color.Orange, Name = Color.Teal }, //the title follows the headers
                        [("root resource", Color.Orange), .. headersAndNames]
                    },
                    {
                        new HelpColors { Header = Color.Orange, Name = Color.Teal, Title = Color.Purple },
                        [("root resource", Color.Purple), .. headersAndNames]
                    },
                    {
                        new HelpColors { Header = Color.Orange, Name = Color.Teal, Title = null },
                        headersAndNames
                    },
                    { HelpColors.None, [] }
                };
            }
        }

        public static TheoryData<string[]> PathOptionsArgs => new()
        {
            { ["-k", "KEY", "-i", "resource", "fund", "-p", "RES_ID"] }, //each one right after its command
            { ["resource", "fund", "-p", "-k", "KEY", "-i", "RES_ID"] }, //all after the last command
            { ["resource", "-i", "fund", "-k", "KEY", "-p", "RES_ID"] }, //mixed
            { ["resource", "fund", "-pi", "-kKEY", "RES_ID"] },          //composed across commands
            { ["resource", "fund", "--api-key", "KEY", "--ignore-update", "--pin", "RES_ID"] }, //long names
            { ["resource", "fund", "RES_ID", "-p", "-k", "KEY", "-i"] }, //all after the command args
            { ["-i", "resource", "fund", "RES_ID", "-pk", "KEY"] }       //composed, after the command args
        };

        public static TheoryData<string[], string> RequirementErrorArgs => new()
        {
            { ["-i", "resource", "fund", "RES_ID"], string.Join(
                Environment.NewLine,
                "root resource fund: invalid options:",
                "  --pin, --traffic at least one is required.") },             //leaf requirement
            { ["--retries", "0", "resource", "fund", "-p", "RES_ID"], string.Join(
                Environment.NewLine,
                "root resource fund: invalid options:",
                "  --retries has min value 1.") },                             //ancestor requirement
            { ["resource", "fund", "--retries", "0", "RES_ID"], string.Join(
                Environment.NewLine,
                "root resource fund: invalid options:",
                "  --retries has min value 1.",
                "  --pin, --traffic at least one is required.") }              //both, root first
        };

        // Tests.
        // What the help shows is read from the type of the command, so an instance that is not run has it too.
        [Fact]
        public void DescriptionAndUsageAreReadFromWhatTheCommandTypeDeclares()
        {
            // Setup.
            using var provider = BuildProvider();

            // Action.
            var command = provider.GetRequiredService<ICommandManager>().CreateCommand<FundCommand>();

            // Assert.
            Assert.Equal("Fund a resource", command.Description);
            Assert.Equal("root resource fund OPTIONS", command.CommandPathUsageHelpString);
            Assert.True(command.PrintHelpWithNoArgs);
        }

        [Fact]
        public async Task GetParentCommandRejectsACommandTypeThatDidNotDispatch()
        {
            // Action.
            var result = await RunAsync<ResourceCommand>("key");

            // Assert.
            Assert.IsType<InvalidOperationException>(result.Exception);
            Assert.Equal(
                "Command 'root resource key' has no parent command of type RootCommand in this run",
                result.Exception.Message);
        }

        [Fact]
        public void OptionsRejectsAReadBeforeTheExecution()
        {
            // Setup.
            using var provider = BuildProvider();
            var command = provider.GetRequiredService<ICommandManager>().CreateCommand<FundCommand>();

            // Action and assert.
            var exception = Assert.Throws<InvalidOperationException>(() => command.Options);
            Assert.Equal("The options of command 'fund' are set when it is executed", exception.Message);
        }

        [Fact]
        public async Task RunAsyncConsumesOptionArgsBeforeResolvingCommands()
        {
            // Action.
            var result = await RunAsync("-k", "resource", "resource", "fund", "-p", "RES_ID");

            // Assert.
            Assert.Null(result.Exception);
            Assert.Equal("resource", result.Recorder.RootApiKey);
            Assert.True(result.Recorder.FundPin);
            Assert.Equal(new[] { "RES_ID" }, result.Recorder.FundArgs);
        }

        [Fact]
        public async Task RunAsyncCreatesEverySubCommandWhenItsParentDispatchesToIt()
        {
            // Action.
            var result = await RunAsync("resource", "fund", "-p", "RES_ID");

            // Assert.
            Assert.Null(result.Exception);
            Assert.Equal([typeof(RootCommand)], result.Recorder.CreatedCommandsAtRootExecution);
            Assert.Equal(
                [typeof(RootCommand), typeof(ResourceCommand), typeof(FundCommand)],
                result.Recorder.CreatedCommands);
        }

        [Fact]
        public async Task RunAsyncDoesNotParseOptionsOfCommandsOutOfThePath()
        {
            // Action.
            var result = await RunAsync<ResourceCommand>("fund", "-k", "KEY", "-p", "RES_ID");

            // Assert.
            Assert.IsType<CommandLineException>(result.Exception);
            Assert.Equal("root resource fund: '-k' is not a valid option.", result.Exception.Message);
        }

        [Fact]
        public async Task RunAsyncExecutesALeafGivenOnlyOptions()
        {
            // Action.
            var result = await RunAsync("resource", "list", "-a");

            // Assert.
            Assert.Null(result.Exception);
            Assert.True(result.Recorder.ListExecuted);
            Assert.True(result.Recorder.ListAll);
            Assert.Equal("", result.Io.Output);
        }

        [Theory]
        [InlineData(new[] { "echo" }, new string[0])]
        [InlineData(new[] { "-i", "echo", "a", "--", "-b" }, new[] { "a", "-b" })]
        public async Task RunAsyncExecutesALeafNotPrintingHelpWithNoArgs(string[] args, string[] expectedArgs)
        {
            // Action.
            var result = await RunAsync(args);

            // Assert.
            Assert.Null(result.Exception);
            Assert.Equal(expectedArgs, result.Recorder.EchoArgs);
            Assert.Equal("", result.Io.Output);
        }

        [Fact]
        public async Task RunAsyncGivesEveryCommandTheCommandsThatDispatchedToIt()
        {
            // Action.
            var result = await RunAsync("resource", "key", "-k", "KEY");

            // Assert.
            Assert.Null(result.Exception);
            Assert.Equal([typeof(ResourceCommand), typeof(RootCommand)], result.Recorder.KeyParentCommands);
            Assert.Equal("KEY", result.Recorder.KeyApiKey);
        }

        // The resource command in the middle executes with the default ExecuteAsync: it hands the token on too.
        [Fact]
        public async Task RunAsyncGivesTheCancellationTokenToEveryCommandOfThePath()
        {
            // Setup.
            using var cancellation = new CancellationTokenSource();
            await using var provider = BuildProvider();
            var command = provider.GetRequiredService<ICommandManager>().CreateCommand<RootCommand>();

            // Action.
            await command.RunAsync(["resource", "fund", "-p", "RES_ID"], cancellation.Token);

            // Assert.
            var recorder = provider.GetRequiredService<ExecutionRecorder>();
            Assert.Equal(cancellation.Token, recorder.RootCancellationToken);
            Assert.Equal(cancellation.Token, recorder.FundCancellationToken);
        }

        [Fact]
        public async Task RunAsyncParsesHelpNamesDefinedAsOptions()
        {
            // Action.
            var result = await RunAsync("resource", "list", "-h");

            // Assert.
            Assert.Null(result.Exception);
            Assert.True(result.Recorder.ListExecuted);
            Assert.True(result.Recorder.ListHidden);
            Assert.Equal("", result.Io.Output);
        }

        [Theory]
        [MemberData(nameof(PathOptionsArgs))]
        public async Task RunAsyncParsesOptionsOfThePathAnywhereAfterTheirCommand(string[] args)
        {
            // Action.
            var result = await RunAsync(args);

            // Assert.
            Assert.Null(result.Exception);
            Assert.True(result.Recorder.RootExecuted);
            Assert.Equal("KEY", result.Recorder.RootApiKey);
            Assert.True(result.Recorder.RootIgnoreUpdate);
            Assert.True(result.Recorder.FundPin);
            Assert.False(result.Recorder.FundTraffic);
            Assert.Equal(new[] { "RES_ID" }, result.Recorder.FundArgs);
            Assert.Equal(new[] { "RES_ID" }, result.Recorder.RootArgs); //every command of the path gets the command args
            Assert.Equal("", result.Io.Output);
        }

        [Fact]
        public async Task RunAsyncPrintsHelpOfALeafDefiningHelpNamesAsOptions()
        {
            // Action.
            var result = await RunAsync("resource", "list", "--help");

            // Assert.
            Assert.Null(result.Exception);
            Assert.False(result.Recorder.ListExecuted);
            Assert.StartsWith(JoinLines("root resource list", "List resources"), result.Io.Output, StringComparison.Ordinal);
        }

        [Theory]
        [MemberData(nameof(HelpColorsAndColoredWrites))]
        public async Task RunAsyncPrintsHelpInTheColorsGivenToAddCliHelper(
            HelpColors helpColors,
            (string?, Color)[] expectedColoredWrites)
        {
            // Setup.
            await using var provider = BuildProvider(helpColors);
            var commandManager = provider.GetRequiredService<ICommandManager>();
            var io = (CapturingIoService)commandManager.IoService;

            // Action.
            await commandManager.CreateCommand<RootCommand>().RunAsync(["resource", "-h"]);

            // Assert.
            Assert.Equal(expectedColoredWrites, io.ColoredWrites);
            Assert.Equal(ResourceHelp, io.Output); //the same text, colored or not
        }

        // The hint on the help of the sub commands is for a root that has some.
        [Fact]
        public async Task RunAsyncPrintsHelpOfARootWithoutSubCommands()
        {
            // Setup.
            var services = new ServiceCollection();
            services.AddSingleton<ExecutionRecorder>();
            services.AddCliHelper(new CapturingIoService())
                .AddCommand<EchoCommand>();
            await using var provider = services.BuildServiceProvider();
            var commandManager = provider.GetRequiredService<ICommandManager>();

            // Action.
            await commandManager.CreateCommand<EchoCommand>().RunAsync(["--help"]);

            // Assert.
            Assert.Equal(
                JoinLines(
                    "echo",
                    "Echo args",
                    "",
                    "Usage:  echo",
                    "",
                    "Run 'echo -h' or 'echo --help' to print help.",
                    ""),
                ((CapturingIoService)commandManager.IoService).Output);
        }

        [Theory]
        [MemberData(nameof(HelpArgs))]
        public async Task RunAsyncPrintsHelpOfTheCommandReached(string[] args, string expectedHelp)
        {
            // Action.
            var result = await RunAsync(args);

            // Assert.
            Assert.Null(result.Exception);
            Assert.False(result.Recorder.RootExecuted);
            Assert.Equal(expectedHelp, result.Io.Output);
            Assert.Equal([typeof(RootCommand)], result.Recorder.CreatedCommands); //only the command the run started from
        }

        [Theory]
        [InlineData(new[] { "index", "-i", "file" }, "Option -i of command 'root index' is already defined by command 'root'")]
        [InlineData(new[] { "tag" }, "Option --api-key of command 'root tag' is already defined by command 'root'")]
        public async Task RunAsyncRejectsConflictingOptionsOnThePath(string[] args, string expectedMessage)
        {
            // Action.
            var result = await RunAsync(args);

            // Assert.
            Assert.IsType<InvalidOperationException>(result.Exception);
            Assert.Equal(expectedMessage, result.Exception.Message);
            Assert.False(result.Recorder.RootExecuted);
        }

        [Theory]
        [InlineData(new[] { "-p", "resource", "fund", "RES_ID" }, "root: '-p' is not a valid option.")] //before its command
        [InlineData(new[] { "resource", "fund", "-x", "RES_ID" }, "root resource fund: '-x' is not a valid option.")]
        [InlineData(new[] { "resource", "fund", "-p", "-k" }, "root resource fund: -k requires 1 arg: string.")]
        [InlineData(new[] { "-i", "resource", "fund", "-i", "-p", "RES_ID" }, "root resource fund: option -i is duplicate.")]
        [InlineData(new[] { "-i", "resource", "fund", "--ignore-update", "-p", "RES_ID" }, "root resource fund: option --ignore-update is duplicate.")]
        [InlineData(new[] { "--retries", "x", "resource", "fund", "-p", "RES_ID" }, "root: 'x' is not valid for --retries int32.")]
        [InlineData(new[] { "resource", "fund", "-k", "my key", "-p", "RES_ID" }, "root resource fund: 'my key' is not an api key.")] //by the conversion of the application
        public async Task RunAsyncRejectsInvalidOptionsBeforeExecutingAnyCommand(string[] args, string expectedMessage)
        {
            // Action.
            var result = await RunAsync(args);

            // Assert.
            Assert.IsType<CommandLineException>(result.Exception);
            Assert.Equal(expectedMessage, result.Exception.Message);
            Assert.False(result.Recorder.RootExecuted);
        }

        // A command with sub commands and no arguments runs only through its sub commands: the args must select
        // one, before any command of the path is executed.
        [Theory]
        [InlineData(new[] { "-k", "KEY" }, "root: COMMAND is required.")]
        [InlineData(new[] { "unknown" }, "root: 'unknown' is not a valid command.")]
        [InlineData(new[] { "resource", "unknown" }, "root resource: 'unknown' is not a valid command.")]
        [InlineData(new[] { "r", "unknown" }, "root resource: 'unknown' is not a valid command.")]
        [InlineData(new[] { "unknown", "echo" }, "root: 'unknown' is not a valid command.")] //a command name after a command arg is an arg
        public async Task RunAsyncRejectsInvalidSubCommandsBeforeExecutingAnyCommand(string[] args, string expectedMessage)
        {
            // Action.
            var result = await RunAsync(args);

            // Assert.
            Assert.IsType<CommandLineException>(result.Exception);
            Assert.Equal(expectedMessage, result.Exception.Message);
            Assert.False(result.Recorder.RootExecuted);
        }

        [Theory]
        [InlineData("-s")]
        [InlineData("--help")]
        public async Task RunAsyncRejectsOptionDefinitionsReturningANewInstanceOnEveryRead(string arg)
        {
            // Action.
            var result = await RunAsync("stale", arg);

            // Assert.
            Assert.IsType<InvalidOperationException>(result.Exception);
            Assert.Equal(
                "Option --stale of command 'root stale' must return the same instance on every read, like { get; } = new(...)",
                result.Exception.Message);
            Assert.False(result.Recorder.RootExecuted);
        }

        [Theory]
        [InlineData("res", "ls")]
        [InlineData("r", "list")]
        [InlineData("resource", "ls")]
        public async Task RunAsyncResolvesSubCommandsByAlias(string resourceArg, string listArg)
        {
            // Action.
            var result = await RunAsync(resourceArg, listArg, "-a");

            // Assert.
            Assert.Null(result.Exception);
            Assert.True(result.Recorder.ListExecuted);
            Assert.True(result.Recorder.ListAll);
        }

        [Fact]
        public async Task RunAsyncResolvesThePathFromTheCommandItRunsOn()
        {
            // Action.
            var result = await RunAsync<ResourceCommand>("fund", "-p", "RES_ID");

            // Assert.
            Assert.Null(result.Exception);
            Assert.False(result.Recorder.RootExecuted);
            Assert.True(result.Recorder.FundPin);
            Assert.Equal(new[] { "RES_ID" }, result.Recorder.FundArgs);
        }

        [Theory]
        [InlineData(new[] { "resource", "fund", "-p", "RES_ID", "--", "-k", "KEY" }, new[] { "RES_ID", "-k", "KEY" }, null)] //after the end of the options
        [InlineData(new[] { "resource", "fund", "-p", "--", "--" }, new[] { "--" }, null)]                                   //a second end of the options
        [InlineData(new[] { "resource", "fund", "-p", "-", "-3", "-0.5", "-k", "KEY" }, new[] { "-", "-3", "-0.5" }, "KEY")] //a dash alone, and negative numbers
        public async Task RunAsyncTakesAsCommandArgsTheDashedArgsThatAreNotOptions(
            string[] args,
            string[] expectedFundArgs,
            string? expectedApiKey)
        {
            // Action.
            var result = await RunAsync(args);

            // Assert.
            Assert.Null(result.Exception);
            Assert.Equal(expectedFundArgs, result.Recorder.FundArgs);
            Assert.Equal(expectedApiKey, result.Recorder.RootApiKey);
        }

        [Theory]
        [MemberData(nameof(RequirementErrorArgs))]
        public async Task RunAsyncVerifiesRequirementsOfThePathBeforeExecutingAnyCommand(string[] args, string expectedMessage)
        {
            // Action.
            var result = await RunAsync(args);

            // Assert.
            Assert.IsType<CommandLineException>(result.Exception);
            Assert.Equal(expectedMessage, result.Exception.Message);
            Assert.Equal("", result.Io.Error); //reported once, by the exception
            Assert.False(result.Recorder.RootExecuted);
        }

        // Helpers.
        private static ServiceProvider BuildProvider(HelpColors? helpColors = null)
        {
            var services = new ServiceCollection();
            services.AddSingleton<ExecutionRecorder>();
            services.AddCliHelper(new CapturingIoService(), helpColors)
                .AddCommand<RootCommand>(root => root
                    .AddCommand<ResourceCommand>(resource => resource
                        .AddCommand<FundCommand>()
                        .AddCommand<ListCommand>()
                        .AddCommand<KeyCommand>())
                    .AddCommand<EchoCommand>()
                    .AddCommand<StaleCommand>()
                    .AddCommand<IndexCommand>()
                    .AddCommand<TagCommand>());

            return services.BuildServiceProvider();
        }

        private static string JoinLines(params string[] lines) =>
            string.Join(Environment.NewLine, lines) + Environment.NewLine;

        private static Task<RunResult> RunAsync(params string[] args) =>
            RunAsync<RootCommand>(args);

        private static async Task<RunResult> RunAsync<TCommand>(params string[] args)
            where TCommand : CommandBase
        {
            await using var provider = BuildProvider();
            var commandManager = provider.GetRequiredService<ICommandManager>();
            var recorder = provider.GetRequiredService<ExecutionRecorder>();
            var io = (CapturingIoService)commandManager.IoService;

            try
            {
                await commandManager.CreateCommand<TCommand>().RunAsync(args);
                return new RunResult(recorder, io, null);
            }
            catch (Exception ex) when (ex is CommandLineException or InvalidOperationException)
            {
                return new RunResult(recorder, io, ex);
            }
        }
    }
}
