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

using Etherna.CliHelper.Commands.Models.ArgumentRequirements;
using Etherna.CliHelper.Services;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Etherna.CliHelper.Commands.Models
{
    public class CommandArgumentsBaseTest
    {
        // Internal classes.
        // The command tree:
        //   root
        //   ├── get       RESOURCE_ID guid, [OUTPUT_DIR string] (default .)
        //   ├── put       -p/--pin, COPIES int32 (max 5), SOURCE string...
        //   ├── scale     REPLICAS int32 (min 1), [WEIGHT double ...] (range 0 to 1)
        //   ├── numbers   D decimal (max 0.1), F single, H half
        //   ├── paint     COLOR shade, an enum naming its values
        //   ├── delay     DELAY timespan, converted from seconds by the application
        //   ├── twice     NAME, NAME, defined twice
        //   ├── late      [NAME], ID, required after an optional argument
        //   ├── greedy    WORDS..., NAME, variadic before the last argument
        //   ├── foreign   VALUE string, a requirement on an argument of another instance
        //   ├── report    -v/--verbose, FORMAT string, with a help extended by its arguments and its options
        //   ├── remote    NAME string, [FIELD string], its own arguments beside its sub command
        //   │   └── add   runs with no args, reading the arguments of its parent
        //   └── mirror    NAME string, its own argument beside its sub command, dispatching to it by default
        //       └── sync  runs with no args
        [CommandDescription("Add a remote", PrintHelpWithNoArgs = false)]
        private sealed class AddCommand(ExecutionRecorder recorder) : CommandBase
        {
            protected override Task ExecuteAsync(string[] commandArgs, CancellationToken cancellationToken)
            {
                recorder.RemoteAdded = true;
                recorder.RemoteArgumentsException = Record.Exception(() => GetParentCommand<RemoteCommand>().Arguments);
                return Task.CompletedTask;
            }
        }

        private sealed class CapturingIoService : IIoService
        {
            private readonly StringBuilder error = new();
            private readonly StringBuilder output = new();

            public event ConsoleCancelEventHandler? CancelKeyPress
            {
                add => throw new NotSupportedException();
                remove => throw new NotSupportedException();
            }

            public List<(string? Value, System.Drawing.Color Color)> ColoredWrites { get; } = [];
            public string Error => error.ToString();
            public string Output => output.ToString();

            public IDisposable BeginPrefix(string prefix) => throw new NotSupportedException();
            public ConsoleKeyInfo ReadKey(string question, CancellationToken cancellationToken = default) => throw new NotSupportedException();
            public string? ReadLine(string question, CancellationToken cancellationToken = default) => null;
            public void Write(string? value) => throw new NotSupportedException();
            public void Write(string? value, bool addTimeStamp) => throw new NotSupportedException();
            public void Write(string? value, System.Drawing.Color foregroundColor) => throw new NotSupportedException();
            public void WriteData(string? value) => output.Append(value);
            public void WriteData(string? value, System.Drawing.Color foregroundColor)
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

        public enum Color { Red, Green, Blue }

        [CommandDescription("Wait some time")]
        private sealed class DelayCommand(ExecutionRecorder recorder) : CommandWithArgumentsBase<DelayCommandArguments>
        {
            protected override Task ExecuteAsync(string[] commandArgs, CancellationToken cancellationToken)
            {
                recorder.CommandArgs = commandArgs;
                recorder.Delay = Arguments.Delay.Value;
                return Task.CompletedTask;
            }
        }

        private sealed class DelayCommandArguments : CommandArgumentsBase
        {
            public CommandConvertedArgument<TimeSpan> Delay { get; } = new("DELAY", "Seconds to wait", ParseSeconds);

            private static TimeSpan ParseSeconds(string value) =>
                int.TryParse(value, CultureInfo.InvariantCulture, out var seconds) ?
                    TimeSpan.FromSeconds(seconds) :
                    throw new ArgumentException($"'{value}' is not a number of seconds.");
        }

        private sealed class ExecutionRecorder
        {
            public Color? Color { get; set; }
            public string[]? CommandArgs { get; set; }
            public int? Copies { get; set; }
            public TimeSpan? Delay { get; set; }
            public bool? IsSubCommandSelected { get; set; }
            public string? OutputDir { get; set; }
            public bool Pin { get; set; }
            public bool RemoteAdded { get; set; }
            public Exception? RemoteArgumentsException { get; set; }
            public string? RemoteField { get; set; }
            public string? RemoteName { get; set; }
            public int? Replicas { get; set; }
            public Guid? ResourceId { get; set; }
            public IReadOnlyList<string>? Sources { get; set; }
            public IReadOnlyList<double>? Weights { get; set; }
        }

        [CommandDescription("Require a value of an argument of another instance")]
        private sealed class ForeignCommand : CommandWithArgumentsBase<ForeignCommandArguments>;

        private sealed class ForeignCommandArguments : CommandArgumentsBase
        {
            private static readonly CommandArgument<int> otherArgument = new("OTHER", "Other");

            public CommandArgument<string> Value { get; } = new("VALUE", "Value");

            public override IEnumerable<ArgumentRequirementBase> Requirements =>
            [
                new MinValueArgumentRequirement<int>(otherArgument, 1)
            ];
        }

        [CommandDescription("Get a resource")]
        private sealed class GetCommand(ExecutionRecorder recorder) : CommandWithArgumentsBase<GetCommandArguments>
        {
            protected override Task ExecuteAsync(string[] commandArgs, CancellationToken cancellationToken)
            {
                recorder.CommandArgs = commandArgs;
                recorder.OutputDir = Arguments.OutputDir.Value;
                recorder.ResourceId = Arguments.ResourceId.Value;
                return Task.CompletedTask;
            }
        }

        private sealed class GetCommandArguments : CommandArgumentsBase
        {
            public CommandArgument<Guid> ResourceId { get; } = new("RESOURCE_ID", "Resource to get");
            public CommandArgument<string> OutputDir { get; } =
                new("OUTPUT_DIR", "Directory to save it in", isOptional: true, defaultValue: ".");
        }

        [CommandDescription("Define a variadic argument before the last one")]
        private sealed class GreedyCommand : CommandWithArgumentsBase<GreedyCommandArguments>;

        private sealed class GreedyCommandArguments : CommandArgumentsBase
        {
            public CommandArgument<string> Words { get; } = new("WORDS", "Words", isVariadic: true);
            public CommandArgument<string> Name { get; } = new("NAME", "Name");
        }

        [CommandDescription("Define a required argument after an optional one")]
        private sealed class LateCommand : CommandWithArgumentsBase<LateCommandArguments>;

        private sealed class LateCommandArguments : CommandArgumentsBase
        {
            public CommandArgument<string> Name { get; } = new("NAME", "Name", isOptional: true);
            public CommandArgument<int> Id { get; } = new("ID", "Id");
        }

        [CommandDescription("Mirror a remote")]
        private sealed class MirrorCommand : CommandWithArgumentsBase<MirrorCommandArguments>;

        private sealed class MirrorCommandArguments : CommandArgumentsBase
        {
            public CommandArgument<string> Name { get; } = new("NAME", "Remote to mirror");
        }

        [CommandDescription("Take a number of each floating point type but double")]
        private sealed class NumbersCommand : CommandWithArgumentsBase<NumbersCommandArguments>;

        private sealed class NumbersCommandArguments : CommandArgumentsBase
        {
            public CommandArgument<decimal> D { get; } = new("D", "Decimal");
            public CommandArgument<float> F { get; } = new("F", "Float");
            public CommandArgument<Half> H { get; } = new("H", "Half");

            public override IEnumerable<ArgumentRequirementBase> Requirements =>
            [
                new MaxValueArgumentRequirement<decimal>(D, 0.1m)
            ];
        }

        [CommandDescription("Paint with a color")]
        private sealed class PaintCommand(ExecutionRecorder recorder) : CommandWithArgumentsBase<PaintCommandArguments>
        {
            protected override Task ExecuteAsync(string[] commandArgs, CancellationToken cancellationToken)
            {
                recorder.Color = Arguments.Color.Value;
                return Task.CompletedTask;
            }
        }

        private sealed class PaintCommandArguments : CommandArgumentsBase
        {
            public CommandEnumArgument<Color> Color { get; } = new("COLOR", "Color to paint with") { ValueName = "shade" };
        }

        [CommandDescription("Put sources")]
        private sealed class PutCommand(ExecutionRecorder recorder)
            : CommandBase<PutCommandArguments, PutCommandOptions>
        {
            protected override Task ExecuteAsync(string[] commandArgs, CancellationToken cancellationToken)
            {
                recorder.CommandArgs = commandArgs;
                recorder.Copies = Arguments.Copies.Value;
                recorder.Pin = Options.Pin.IsFound;
                recorder.Sources = Arguments.Sources.Values;
                return Task.CompletedTask;
            }
        }

        private sealed class PutCommandArguments : CommandArgumentsBase
        {
            public CommandArgument<int> Copies { get; } = new("COPIES", "Copies to keep");
            public CommandArgument<string> Sources { get; } = new("SOURCE", "Sources to put", isVariadic: true);

            public override IEnumerable<ArgumentRequirementBase> Requirements =>
            [
                new MaxValueArgumentRequirement<int>(Copies, 5)
            ];
        }

        private sealed class PutCommandOptions : CommandOptionsBase
        {
            public CommandOption Pin { get; } = new("-p", "--pin", "Pin the copies");
        }

        [CommandDescription("Show a remote")]
        private sealed class RemoteCommand(ExecutionRecorder recorder) : CommandWithArgumentsBase<RemoteCommandArguments>
        {
            protected override async Task ExecuteAsync(string[] commandArgs, CancellationToken cancellationToken)
            {
                recorder.IsSubCommandSelected = IsSubCommandSelected;
                if (IsSubCommandSelected)
                {
                    await ExecuteSubCommandAsync(commandArgs, cancellationToken);
                    return;
                }

                recorder.RemoteField = Arguments.Field.Value;
                recorder.RemoteName = Arguments.Name.Value;
            }
        }

        private sealed class RemoteCommandArguments : CommandArgumentsBase
        {
            public CommandArgument<string> Name { get; } = new("NAME", "Remote to show");
            public CommandArgument<string> Field { get; } = new("FIELD", "Field to show", isOptional: true);
        }

        [CommandDescription("Write a report")]
        private sealed class ReportCommand : CommandBase<ReportCommandArguments, ReportCommandOptions>;

        // The tests see the internals of the library, so their overrides of its protected internal members are
        // protected internal too: an application overrides them as protected.
        private sealed class ReportCommandArguments : CommandArgumentsBase
        {
            public CommandArgument<string> Format { get; } = new("FORMAT", "Format of the report");

            protected internal override string UsageHelpString => "FORMAT[:VERSION]";

            protected internal override void AppendHelp(HelpBuilder help)
            {
                base.AppendHelp(help);
                help.AppendHeader("Formats:").AppendLine();
                help.AppendLine("  csv, json");
                help.AppendLine();
            }
        }

        private sealed class ReportCommandOptions : CommandOptionsBase
        {
            public CommandOption Verbose { get; } = new("-v", "--verbose", "Explain every line");

            protected internal override void AppendHelp(HelpBuilder help, string header)
            {
                base.AppendHelp(help, header);
                help.AppendLine("The options are also read from the profile.");
                help.AppendLine();
            }
        }

        [CommandDescription("Root command")]
        private sealed class RootCommand : CommandBase;

        [CommandDescription("Scale a resource")]
        private sealed class ScaleCommand(ExecutionRecorder recorder) : CommandWithArgumentsBase<ScaleCommandArguments>
        {
            protected override Task ExecuteAsync(string[] commandArgs, CancellationToken cancellationToken)
            {
                recorder.CommandArgs = commandArgs;
                recorder.Replicas = Arguments.Replicas.Value;
                recorder.Weights = Arguments.Weights.Values;
                return Task.CompletedTask;
            }
        }

        private sealed class ScaleCommandArguments : CommandArgumentsBase
        {
            public CommandArgument<int> Replicas { get; } = new("REPLICAS", "Replicas to run");
            public CommandArgument<double> Weights { get; } =
                new("WEIGHT", "Weights of the replicas", isOptional: true, isVariadic: true);

            public override IEnumerable<ArgumentRequirementBase> Requirements =>
            [
                new MinValueArgumentRequirement<int>(Replicas, 1),
                new RangeArgumentRequirement<double>(Weights, 0, 1)
            ];
        }

        private sealed record RunResult(
            ExecutionRecorder Recorder,
            CapturingIoService Io,
            Exception? Exception);

        [CommandDescription("Sync a mirror", PrintHelpWithNoArgs = false)]
        private sealed class SyncCommand : CommandBase;

        [CommandDescription("Define an argument name twice")]
        private sealed class TwiceCommand : CommandWithArgumentsBase<TwiceCommandArguments>;

        private sealed class TwiceCommandArguments : CommandArgumentsBase
        {
            public CommandArgument<string> Name { get; } = new("NAME", "Name");
            public CommandArgument<string> NameAgain { get; } = new("NAME", "Name again");
        }

        // Consts.
        private const string ResourceId = "3f2504e0-4f89-11d3-9a0c-0305e82c3301";

        private static readonly string GetHelp = JoinLines(
            "root get",
            "Get a resource",
            "",
            "Usage:  root get RESOURCE_ID [OUTPUT_DIR]",
            "",
            "Arguments:",
            "  RESOURCE_ID guid     Resource to get",
            "  OUTPUT_DIR string    Directory to save it in",
            "",
            "Run 'root get -h' or 'root get --help' to print help.",
            "");

        private static readonly string PaintHelp = JoinLines(
            "root paint",
            "Paint with a color",
            "",
            "Usage:  root paint COLOR",
            "",
            "Arguments:",
            "  COLOR shade    Color to paint with",
            "                 shade: red, green, blue",
            "",
            "Run 'root paint -h' or 'root paint --help' to print help.",
            "");

        private static readonly string PutHelp = JoinLines(
            "root put",
            "Put sources",
            "",
            "Usage:  root put [OPTIONS] COPIES SOURCE [SOURCE ...]",
            "",
            "Arguments:",
            "  COPIES int32     Copies to keep",
            "  SOURCE string    Sources to put",
            "",
            "Options:",
            "  -p, --pin    Pin the copies",
            "",
            "Argument requirements:",
            "  COPIES has max value 5.",
            "",
            "Run 'root put -h' or 'root put --help' to print help.",
            "");

        private static readonly string RemoteHelp = JoinLines(
            "root remote",
            "Show a remote",
            "",
            "Usage:  root remote (COMMAND | NAME [FIELD])",
            "",
            "Commands:",
            "  add    Add a remote",
            "",
            "Arguments:",
            "  NAME string     Remote to show",
            "  FIELD string    Field to show",
            "",
            "Run 'root remote -h' or 'root remote --help' to print help.",
            "");

        private static readonly string ReportHelp = JoinLines(
            "root report",
            "Write a report",
            "",
            "Usage:  root report [OPTIONS] FORMAT[:VERSION]",
            "",
            "Arguments:",
            "  FORMAT string    Format of the report",
            "",
            "Formats:",
            "  csv, json",
            "",
            "Options:",
            "  -v, --verbose    Explain every line",
            "",
            "The options are also read from the profile.",
            "",
            "Run 'root report -h' or 'root report --help' to print help.",
            "");

        private static readonly string ScaleHelp = JoinLines(
            "root scale",
            "Scale a resource",
            "",
            "Usage:  root scale REPLICAS [WEIGHT ...]",
            "",
            "Arguments:",
            "  REPLICAS int32    Replicas to run",
            "  WEIGHT double     Weights of the replicas",
            "",
            "Argument requirements:",
            "  REPLICAS has min value 1.",
            "  WEIGHT has value in range [0, 1].",
            "",
            "Run 'root scale -h' or 'root scale --help' to print help.",
            "");

        // Data.
        public static TheoryData<string[], string> HelpArgs => new()
        {
            { ["get"], GetHelp },          //nothing follows the leaf
            { ["paint", "--help"], PaintHelp },
            { ["put", "--help"], PutHelp },
            { ["scale", "-h"], ScaleHelp },
            { ["remote", "-h"], RemoteHelp } //the arguments as an alternative to the sub commands
        };

        public static TheoryData<string[], string> RequirementErrorArgs => new()
        {
            { ["put", "6", "a"], string.Join(
                Environment.NewLine,
                "root put: invalid arguments:",
                "  COPIES has max value 5.") },
            { ["scale", "0"], string.Join(
                Environment.NewLine,
                "root scale: invalid arguments:",
                "  REPLICAS has min value 1.") },
            { ["scale", "2", "0.5", "1.5"], string.Join(
                Environment.NewLine,
                "root scale: invalid arguments:",
                "  WEIGHT has value in range [0, 1].") },     //every value of a variadic argument
            { ["scale", "0", "0.5", "1.5"], string.Join(
                Environment.NewLine,
                "root scale: invalid arguments:",
                "  REPLICAS has min value 1.",
                "  WEIGHT has value in range [0, 1].") },     //all of them
            { ["numbers", "0.10000000000000000001", "1", "1"], string.Join(
                Environment.NewLine,
                "root numbers: invalid arguments:",
                "  D has max value 0.1.") },                  //equal to the bound as a double
            { ["scale", "-1", "-0.5"], string.Join(
                Environment.NewLine,
                "root scale: invalid arguments:",
                "  REPLICAS has min value 1.",
                "  WEIGHT has value in range [0, 1].") }      //negative numbers are values, not options
        };

        // Tests.
        [Fact]
        public async Task RunAsyncConvertsArgumentsBeforeExecutingTheCommand()
        {
            // Action.
            var result = await RunAsync("put", "-p", "2", "a", "b");

            // Assert.
            Assert.Null(result.Exception);
            Assert.Equal(2, result.Recorder.Copies);
            Assert.True(result.Recorder.Pin);
            Assert.Equal(new[] { "a", "b" }, result.Recorder.Sources);
            Assert.Equal(new[] { "2", "a", "b" }, result.Recorder.CommandArgs);
        }

        [Fact]
        public async Task RunAsyncConvertsArgumentsWithTheConversionOfTheApplication()
        {
            // Action.
            var result = await RunAsync("delay", "90");

            // Assert.
            Assert.Null(result.Exception);
            Assert.Equal(TimeSpan.FromSeconds(90), result.Recorder.Delay);
        }

        [Fact]
        public async Task RunAsyncConvertsArgumentsWithTheInvariantCulture()
        {
            // Setup.
            var currentCulture = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("it-IT"); //decimal comma, dot grouping

            try
            {
                // Action.
                var result = await RunAsync("scale", "3", "0.5");

                // Assert.
                Assert.Null(result.Exception);
                Assert.Equal(new[] { 0.5 }, result.Recorder.Weights);
            }
            finally
            {
                CultureInfo.CurrentCulture = currentCulture;
            }
        }

        [Theory]
        [InlineData("green", Color.Green)]
        [InlineData("BLUE", Color.Blue)]  //any case
        [InlineData("0", Color.Red)]      //the number of a value
        public async Task RunAsyncConvertsEnumArgumentsByNameOrNumber(string arg, Color expectedColor)
        {
            // Action.
            var result = await RunAsync("paint", arg);

            // Assert.
            Assert.Null(result.Exception);
            Assert.Equal(expectedColor, result.Recorder.Color);
        }

        // Only the last command of the path takes arguments: a command dispatching to its sub command has none.
        [Fact]
        public async Task RunAsyncDispatchesACommandWithArgumentsToTheSubCommandTheArgsSelect()
        {
            // Action.
            var result = await RunAsync("remote", "add");

            // Assert.
            Assert.Null(result.Exception);
            Assert.True(result.Recorder.IsSubCommandSelected);
            Assert.True(result.Recorder.RemoteAdded);
            Assert.IsType<InvalidOperationException>(result.Recorder.RemoteArgumentsException);
            Assert.Equal(
                "The arguments of command 'remote' are set when it is executed, unless the args select one of its sub commands",
                result.Recorder.RemoteArgumentsException.Message);
        }

        [Fact]
        public async Task RunAsyncGivesACommandWithSubCommandsTheArgsSelectingNoneAsItsArguments()
        {
            // Action.
            var result = await RunAsync("remote", "origin", "url");

            // Assert.
            Assert.Null(result.Exception);
            Assert.False(result.Recorder.IsSubCommandSelected);
            Assert.False(result.Recorder.RemoteAdded);
            Assert.Equal("origin", result.Recorder.RemoteName);
            Assert.Equal("url", result.Recorder.RemoteField);
        }

        [Theory]
        [InlineData(new[] { "get", ResourceId }, ".")]
        [InlineData(new[] { "get", ResourceId, "out" }, "out")]
        public async Task RunAsyncGivesOmittedOptionalArgumentsTheirDefaultValue(string[] args, string expectedOutputDir)
        {
            // Action.
            var result = await RunAsync(args);

            // Assert.
            Assert.Null(result.Exception);
            Assert.Equal(Guid.Parse(ResourceId), result.Recorder.ResourceId);
            Assert.Equal(expectedOutputDir, result.Recorder.OutputDir);
        }

        [Theory]
        [MemberData(nameof(HelpArgs))]
        public async Task RunAsyncPrintsHelpWithArgumentsAndTheirRequirements(string[] args, string expectedHelp)
        {
            // Action.
            var result = await RunAsync(args);

            // Assert.
            Assert.Null(result.Exception);
            Assert.Null(result.Recorder.CommandArgs);
            Assert.Equal(expectedHelp, result.Io.Output);
        }

        // The user doesn't type the names and the types of the arguments: only their headers are colored.
        [Fact]
        public async Task RunAsyncPrintsHelpWithArgumentsUnderColoredHeaders()
        {
            // Action.
            var result = await RunAsync("put", "--help");

            // Assert.
            var header = HelpColors.Default.Header!.Value;
            var name = HelpColors.Default.Name!.Value;
            (string?, System.Drawing.Color)[] expectedColoredWrites =
            [
                ("root put", header),
                ("Usage:", header),
                ("Arguments:", header),
                ("Options:", header),
                ("-p", name),
                ("--pin", name),
                ("Argument requirements:", header)
            ];
            Assert.Null(result.Exception);
            Assert.Equal(expectedColoredWrites, result.Io.ColoredWrites);
        }

        [Fact]
        public async Task RunAsyncPrintsHelpWithTheHelpAppendedByArgumentsAndOptions()
        {
            // Action.
            var result = await RunAsync("report", "--help");

            // Assert.
            Assert.Null(result.Exception);
            Assert.Equal(ReportHelp, result.Io.Output);
        }

        [Theory]
        [InlineData(new[] { "twice", "a", "b" }, "Argument NAME of command 'root twice' is defined more than once")]
        [InlineData(new[] { "late" }, "Argument ID of command 'root late' is required, but follows an optional argument")]
        [InlineData(new[] { "greedy", "a", "b" }, "Argument WORDS of command 'root greedy' is variadic, but is not the last argument")]
        [InlineData(new[] { "foreign", "a" }, "A requirement of command 'root foreign' references argument OTHER, which is not one of its arguments")]
        public async Task RunAsyncRejectsInvalidArgumentDefinitions(string[] args, string expectedMessage)
        {
            // Action.
            var result = await RunAsync(args);

            // Assert.
            Assert.IsType<InvalidOperationException>(result.Exception);
            Assert.Equal(expectedMessage, result.Exception.Message);
        }

        // A command with arguments of its own, dispatching to its sub command with the default execution, finds
        // none when the args are its arguments: a mistake of the user, found while the command runs.
        [Fact]
        public async Task RunAsyncRejectsArgsSelectingNoSubCommandOfACommandDispatchingToOne()
        {
            // Action.
            var result = await RunAsync("mirror", "origin");

            // Assert.
            Assert.IsType<CommandLineException>(result.Exception);
            Assert.Equal("root mirror: 'origin' is not a valid command.", result.Exception.Message);
        }

        [Theory]
        [InlineData(new[] { "put", "2" }, "root put: SOURCE is required.")]
        [InlineData(new[] { "put", "-p", "two", "a" }, "root put: 'two' is not valid for COPIES int32.")]
        [InlineData(new[] { "get", "not-a-guid" }, "root get: 'not-a-guid' is not valid for RESOURCE_ID guid.")]
        [InlineData(new[] { "get", ResourceId, "out", "extra" }, "root get: unexpected argument 'extra'.")]
        [InlineData(new[] { "get", ResourceId, "out", "-p" }, "root get: '-p' is not a valid option.")] //an option among the args
        [InlineData(new[] { "scale", "2", "0.5", "heavy" }, "root scale: 'heavy' is not valid for WEIGHT double.")]
        [InlineData(new[] { "scale", "2", "1,5" }, "root scale: '1,5' is not valid for WEIGHT double.")] //no group separators: not 15
        [InlineData(new[] { "numbers", "1,5", "1", "1" }, "root numbers: '1,5' is not valid for D decimal.")]
        [InlineData(new[] { "numbers", "1", "1,5", "1" }, "root numbers: '1,5' is not valid for F single.")]
        [InlineData(new[] { "numbers", "1", "1", "1,5" }, "root numbers: '1,5' is not valid for H half.")]
        [InlineData(new[] { "paint", "7" }, "root paint: '7' is not valid for COLOR shade.")]          //a number the enum doesn't define
        [InlineData(new[] { "paint", "purple" }, "root paint: 'purple' is not valid for COLOR shade.")]
        [InlineData(new[] { "delay", "soon" }, "root delay: 'soon' is not a number of seconds.")]         //by the conversion of the application
        public async Task RunAsyncRejectsInvalidArgumentsBeforeExecutingTheCommand(string[] args, string expectedMessage)
        {
            // Action.
            var result = await RunAsync(args);

            // Assert.
            Assert.IsType<CommandLineException>(result.Exception);
            Assert.Equal(expectedMessage, result.Exception.Message);
            Assert.Null(result.Recorder.CommandArgs);
        }

        [Theory]
        [MemberData(nameof(RequirementErrorArgs))]
        public async Task RunAsyncReportsEveryViolatedArgumentRequirement(string[] args, string expectedMessage)
        {
            // Action.
            var result = await RunAsync(args);

            // Assert.
            Assert.IsType<CommandLineException>(result.Exception);
            Assert.Equal(expectedMessage, result.Exception.Message);
            Assert.Equal("", result.Io.Error); //reported once, by the exception
            Assert.Null(result.Recorder.CommandArgs);
        }

        [Theory]
        [InlineData(new[] { "put", "1", "a", "-p" }, new[] { "a" }, true)]          //an option after the values
        [InlineData(new[] { "put", "1", "a", "-p", "b" }, new[] { "a", "b" }, true)] //an option among the values
        [InlineData(new[] { "put", "1", "a", "--", "-p" }, new[] { "a", "-p" }, false)] //a value after the end of the options
        [InlineData(new[] { "put", "-p", "1", "a" }, new[] { "a" }, true)]
        [InlineData(new[] { "put", "1", "a,b" }, new[] { "a,b" }, false)] //group separators are refused only in numbers
        public async Task RunAsyncTakesTheRemainingArgsAsVariadicValues(string[] args, string[] expectedSources, bool expectedPin)
        {
            // Action.
            var result = await RunAsync(args);

            // Assert.
            Assert.Null(result.Exception);
            Assert.Equal(expectedSources, result.Recorder.Sources);
            Assert.Equal(expectedPin, result.Recorder.Pin);
        }

        [Theory]
        [InlineData(new[] { "scale", "3" }, new double[0])]
        [InlineData(new[] { "scale", "3", "0.5", "1" }, new[] { 0.5, 1 })]
        public async Task RunAsyncTakesZeroOrMoreValuesOfAnOptionalVariadicArgument(string[] args, double[] expectedWeights)
        {
            // Action.
            var result = await RunAsync(args);

            // Assert.
            Assert.Null(result.Exception);
            Assert.Equal(3, result.Recorder.Replicas);
            Assert.Equal(expectedWeights, result.Recorder.Weights);
        }

        // Helpers.
        private static string JoinLines(params string[] lines) =>
            string.Join(Environment.NewLine, lines) + Environment.NewLine;

        private static async Task<RunResult> RunAsync(params string[] args)
        {
            var services = new ServiceCollection();
            services.AddSingleton<ExecutionRecorder>();
            services.AddCliHelper(new CapturingIoService())
                .AddCommand<RootCommand>(root => root
                    .AddCommand<GetCommand>()
                    .AddCommand<PutCommand>()
                    .AddCommand<ScaleCommand>()
                    .AddCommand<NumbersCommand>()
                    .AddCommand<PaintCommand>()
                    .AddCommand<DelayCommand>()
                    .AddCommand<TwiceCommand>()
                    .AddCommand<LateCommand>()
                    .AddCommand<GreedyCommand>()
                    .AddCommand<ForeignCommand>()
                    .AddCommand<ReportCommand>()
                    .AddCommand<RemoteCommand>(remote => remote
                        .AddCommand<AddCommand>())
                    .AddCommand<MirrorCommand>(mirror => mirror
                        .AddCommand<SyncCommand>()));

            await using var provider = services.BuildServiceProvider();
            var commandManager = provider.GetRequiredService<ICommandManager>();
            var recorder = provider.GetRequiredService<ExecutionRecorder>();
            var io = (CapturingIoService)commandManager.IoService;

            try
            {
                await commandManager.CreateCommand<RootCommand>().RunAsync(args);
                return new RunResult(recorder, io, null);
            }
            catch (Exception ex) when (ex is CommandLineException or InvalidOperationException)
            {
                return new RunResult(recorder, io, ex);
            }
        }
    }
}
