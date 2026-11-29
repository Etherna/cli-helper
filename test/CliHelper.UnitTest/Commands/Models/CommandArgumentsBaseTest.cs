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
using System.Threading.Tasks;
using Xunit;

namespace Etherna.CliHelper.Commands.Models
{
    public class CommandArgumentsBaseTest
    {
        // Internal classes.
        // The command tree:
        //   root
        //   ├── get       RESOURCE_ID guid, [OUTPUT_DIR string]
        //   ├── put       -p/--pin, COPIES int32 (max 5), SOURCE string...
        //   ├── scale     REPLICAS int32 (min 1), [WEIGHT double ...] (range 0 to 1)
        //   ├── raw       VALUE string (min 0, max 20, range 0 to 20), a number only to its requirements
        //   ├── numbers   D decimal, F single, H half
        //   ├── paint     COLOR color, an enum
        //   ├── twice     NAME, NAME, defined twice
        //   ├── late      [NAME], ID, required after an optional argument
        //   ├── greedy    WORDS..., NAME, variadic before the last argument
        //   └── fresh     VALUE string, arguments returning a new instance on every read
        private sealed class CapturingIoService : IIoService
        {
            private readonly StringBuilder error = new();
            private readonly StringBuilder output = new();

            public string Error => error.ToString();
            public string Output => output.ToString();

            public ConsoleKeyInfo ReadKey() => throw new NotSupportedException();
            public string? ReadLine() => null;
            public void Write(string? value) => output.Append(value);
            public void WriteError(string value) => error.Append(value);
            public void WriteErrorLine(string value) => error.AppendLine(value);
            public void WriteLine(string? value = null) => output.AppendLine(value);
        }

        public enum Color { Red, Green, Blue }

        private sealed class ExecutionRecorder
        {
            public Color? Color { get; set; }
            public string[]? CommandArgs { get; set; }
            public int? Copies { get; set; }
            public string? OutputDir { get; set; }
            public bool Pin { get; set; }
            public int? Replicas { get; set; }
            public Guid? ResourceId { get; set; }
            public IReadOnlyList<string>? Sources { get; set; }
            public IReadOnlyList<double>? Weights { get; set; }
        }

        private sealed class FreshCommand : CommandBase
        {
            public override FreshCommandArguments Arguments => new();
            public override string Description => "Return new arguments on every read";
        }

        private sealed class FreshCommandArguments : CommandArgumentsBase
        {
            public override IEnumerable<CommandArgument> Definitions =>
            [
                new CommandArgument<string>("VALUE", "Value", _ => { })
            ];
        }

        private sealed class GetCommand(ExecutionRecorder recorder) : CommandBase
        {
            public override GetCommandArguments Arguments { get; } = new();
            public override string Description => "Get a resource";

            protected override Task ExecuteAsync(string[] commandArgs)
            {
                recorder.CommandArgs = commandArgs;
                recorder.OutputDir = Arguments.OutputDir;
                recorder.ResourceId = Arguments.ResourceId;
                return Task.CompletedTask;
            }
        }

        private sealed class GetCommandArguments : CommandArgumentsBase
        {
            public string? OutputDir { get; private set; }
            public Guid ResourceId { get; private set; }

            public override IEnumerable<CommandArgument> Definitions =>
            [
                new CommandArgument<Guid>("RESOURCE_ID", "Resource to get", v => ResourceId = v),
                new CommandArgument<string>("OUTPUT_DIR", "Directory to save it in", v => OutputDir = v, isOptional: true)
            ];
        }

        private sealed class GreedyCommand : CommandBase
        {
            public override GreedyCommandArguments Arguments { get; } = new();
            public override string Description => "Define a variadic argument before the last one";
        }

        private sealed class GreedyCommandArguments : CommandArgumentsBase
        {
            public override IEnumerable<CommandArgument> Definitions =>
            [
                new CommandArgument<string>("WORDS", "Words", _ => { }, isVariadic: true),
                new CommandArgument<string>("NAME", "Name", _ => { })
            ];
        }

        private sealed class LateCommand : CommandBase
        {
            public override LateCommandArguments Arguments { get; } = new();
            public override string Description => "Define a required argument after an optional one";
        }

        private sealed class LateCommandArguments : CommandArgumentsBase
        {
            public override IEnumerable<CommandArgument> Definitions =>
            [
                new CommandArgument<string>("NAME", "Name", _ => { }, isOptional: true),
                new CommandArgument<int>("ID", "Id", _ => { })
            ];
        }

        private sealed class NumbersCommand : CommandBase
        {
            public override NumbersCommandArguments Arguments { get; } = new();
            public override string Description => "Take a number of each floating point type but double";
        }

        private sealed class NumbersCommandArguments : CommandArgumentsBase
        {
            public override IEnumerable<CommandArgument> Definitions =>
            [
                new CommandArgument<decimal>("D", "Decimal", _ => { }),
                new CommandArgument<float>("F", "Float", _ => { }),
                new CommandArgument<Half>("H", "Half", _ => { })
            ];
        }

        private sealed class PaintCommand(ExecutionRecorder recorder) : CommandBase
        {
            public override PaintCommandArguments Arguments { get; } = new();
            public override string Description => "Paint with a color";

            protected override Task ExecuteAsync(string[] commandArgs)
            {
                recorder.Color = Arguments.Color;
                return Task.CompletedTask;
            }
        }

        private sealed class PaintCommandArguments : CommandArgumentsBase
        {
            public Color Color { get; private set; }

            public override IEnumerable<CommandArgument> Definitions =>
            [
                new CommandEnumArgument<Color>("COLOR", "Color to paint with", v => Color = v)
            ];
        }

        private sealed class PutCommand(ExecutionRecorder recorder) : CommandBase
        {
            public override PutCommandArguments Arguments { get; } = new();
            public override string Description => "Put sources";
            public override PutCommandOptions Options { get; } = new();

            protected override Task ExecuteAsync(string[] commandArgs)
            {
                recorder.CommandArgs = commandArgs;
                recorder.Copies = Arguments.Copies;
                recorder.Pin = Options.Pin;
                recorder.Sources = Arguments.Sources;
                return Task.CompletedTask;
            }
        }

        private sealed class PutCommandArguments : CommandArgumentsBase
        {
            private readonly List<string> sources = [];

            public int Copies { get; private set; }
            public IReadOnlyList<string> Sources => sources;

            public override IEnumerable<CommandArgument> Definitions =>
            [
                new CommandArgument<int>("COPIES", "Copies to keep", v => Copies = v),
                new CommandArgument<string>("SOURCE", "Sources to put", sources.Add, isVariadic: true)
            ];

            public override IEnumerable<ArgumentRequirementBase> Requirements =>
            [
                new MaxValueArgumentRequirement("COPIES", 5)
            ];
        }

        private sealed class PutCommandOptions : CommandOptionsBase
        {
            public bool Pin { get; private set; }

            public override IEnumerable<CommandOption> Definitions =>
            [
                new("-p", "--pin", "Pin the copies", () => Pin = true)
            ];
        }

        private sealed class RawCommand : CommandBase
        {
            public override RawCommandArguments Arguments { get; } = new();
            public override string Description => "Take a value checked as a number by its requirements only";
        }

        private sealed class RawCommandArguments : CommandArgumentsBase
        {
            public override IEnumerable<CommandArgument> Definitions =>
            [
                new CommandArgument<string>("VALUE", "Value", _ => { })
            ];

            public override IEnumerable<ArgumentRequirementBase> Requirements =>
            [
                new MinValueArgumentRequirement("VALUE", 0),
                new MaxValueArgumentRequirement("VALUE", 20),
                new RangeArgumentRequirement("VALUE", 0, 20)
            ];
        }

        private sealed class RootCommand : CommandBase
        {
            public override string Description => "Root command";
            public override bool IsRootCommand => true;
        }

        private sealed class ScaleCommand(ExecutionRecorder recorder) : CommandBase
        {
            public override ScaleCommandArguments Arguments { get; } = new();
            public override string Description => "Scale a resource";

            protected override Task ExecuteAsync(string[] commandArgs)
            {
                recorder.CommandArgs = commandArgs;
                recorder.Replicas = Arguments.Replicas;
                recorder.Weights = Arguments.Weights;
                return Task.CompletedTask;
            }
        }

        private sealed class ScaleCommandArguments : CommandArgumentsBase
        {
            private readonly List<double> weights = [];

            public int Replicas { get; private set; }
            public IReadOnlyList<double> Weights => weights;

            public override IEnumerable<CommandArgument> Definitions =>
            [
                new CommandArgument<int>("REPLICAS", "Replicas to run", v => Replicas = v),
                new CommandArgument<double>("WEIGHT", "Weights of the replicas", weights.Add, isOptional: true, isVariadic: true)
            ];

            public override IEnumerable<ArgumentRequirementBase> Requirements =>
            [
                new MinValueArgumentRequirement("REPLICAS", 1),
                new RangeArgumentRequirement("WEIGHT", 0, 1)
            ];
        }

        private sealed record RunResult(
            ExecutionRecorder Recorder,
            CapturingIoService Io,
            Exception? Exception);

        private sealed class TwiceCommand : CommandBase
        {
            public override TwiceCommandArguments Arguments { get; } = new();
            public override string Description => "Define an argument name twice";
        }

        private sealed class TwiceCommandArguments : CommandArgumentsBase
        {
            public override IEnumerable<CommandArgument> Definitions =>
            [
                new CommandArgument<string>("NAME", "Name", _ => { }),
                new CommandArgument<string>("NAME", "Name again", _ => { })
            ];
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
            { ["put", "--help"], PutHelp },
            { ["scale", "-h"], ScaleHelp }
        };

        public static TheoryData<string[], string> RequirementErrorArgs => new()
        {
            { ["put", "6", "a"], JoinLines(
                "Invalid arguments:",
                "  COPIES has max value 5.") },
            { ["scale", "0"], JoinLines(
                "Invalid arguments:",
                "  REPLICAS has min value 1.") },
            { ["scale", "2", "0.5", "1.5"], JoinLines(
                "Invalid arguments:",
                "  WEIGHT has value in range [0, 1].") },     //every value of a variadic argument
            { ["scale", "0", "0.5", "1.5"], JoinLines(
                "Invalid arguments:",
                "  REPLICAS has min value 1.",
                "  WEIGHT has value in range [0, 1].") },     //all of them
            { ["raw", "1,5"], JoinLines(
                "Invalid arguments:",
                "  Invalid argument value: VALUE 1,5",
                "  Invalid argument value: VALUE 1,5",
                "  Invalid argument value: VALUE 1,5") }      //no group separators: not 15, in the bounds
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

        [Theory]
        [InlineData(new[] { "get", ResourceId }, null)]
        [InlineData(new[] { "get", ResourceId, "out" }, "out")]
        public async Task RunAsyncLeavesOmittedOptionalArgumentsUnset(string[] args, string? expectedOutputDir)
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

        [Fact]
        public async Task RunAsyncRejectsArgumentsReturningANewInstanceOnEveryRead()
        {
            // Action.
            var result = await RunAsync("fresh", "value");

            // Assert.
            Assert.IsType<InvalidOperationException>(result.Exception);
            Assert.Equal(
                "Arguments of command 'root fresh' must return the same instance on every read, like { get; } = new()",
                result.Exception.Message);
        }

        [Theory]
        [InlineData(new[] { "twice", "a", "b" }, "Argument NAME of command 'root twice' is defined more than once")]
        [InlineData(new[] { "late" }, "Argument ID of command 'root late' is required, but follows an optional argument")]
        [InlineData(new[] { "greedy", "a", "b" }, "Argument WORDS of command 'root greedy' is variadic, but is not the last argument")]
        public async Task RunAsyncRejectsInvalidArgumentDefinitions(string[] args, string expectedMessage)
        {
            // Action.
            var result = await RunAsync(args);

            // Assert.
            Assert.IsType<InvalidOperationException>(result.Exception);
            Assert.Equal(expectedMessage, result.Exception.Message);
        }

        [Theory]
        [InlineData(new[] { "put", "2" }, "root put: SOURCE is required.")]
        [InlineData(new[] { "put", "-p", "two", "a" }, "root put: 'two' is not a valid int32 for COPIES.")]
        [InlineData(new[] { "get", "not-a-guid" }, "root get: 'not-a-guid' is not a valid guid for RESOURCE_ID.")]
        [InlineData(new[] { "get", ResourceId, "out", "extra" }, "root get: unexpected argument 'extra'.")]
        [InlineData(new[] { "get", ResourceId, "out", "-p" }, "root get: unexpected argument '-p'.")] //options end before the args
        [InlineData(new[] { "scale", "2", "0.5", "heavy" }, "root scale: 'heavy' is not a valid double for WEIGHT.")]
        [InlineData(new[] { "scale", "2", "1,5" }, "root scale: '1,5' is not a valid double for WEIGHT.")] //no group separators: not 15
        [InlineData(new[] { "numbers", "1,5", "1", "1" }, "root numbers: '1,5' is not a valid decimal for D.")]
        [InlineData(new[] { "numbers", "1", "1,5", "1" }, "root numbers: '1,5' is not a valid single for F.")]
        [InlineData(new[] { "numbers", "1", "1", "1,5" }, "root numbers: '1,5' is not a valid half for H.")]
        [InlineData(new[] { "paint", "7" }, "root paint: '7' is not a valid color for COLOR.")]          //a number the enum doesn't define
        [InlineData(new[] { "paint", "purple" }, "root paint: 'purple' is not a valid color for COLOR.")]
        public async Task RunAsyncRejectsInvalidArgumentsBeforeExecutingTheCommand(string[] args, string expectedMessage)
        {
            // Action.
            var result = await RunAsync(args);

            // Assert.
            Assert.IsType<ArgumentException>(result.Exception);
            Assert.Equal(expectedMessage, result.Exception.Message);
            Assert.Null(result.Recorder.CommandArgs);
        }

        [Theory]
        [MemberData(nameof(RequirementErrorArgs))]
        public async Task RunAsyncReportsEveryViolatedArgumentRequirement(string[] args, string expectedError)
        {
            // Action.
            var result = await RunAsync(args);

            // Assert.
            Assert.IsType<ArgumentException>(result.Exception);
            Assert.Equal("Errors with command arguments", result.Exception.Message);
            Assert.Equal(expectedError, result.Io.Error);
            Assert.Null(result.Recorder.CommandArgs);
        }

        [Theory]
        [InlineData(new[] { "put", "1", "a", "-p" }, new[] { "a", "-p" }, false)] //options end before the args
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
            services.AddCliHelper<CapturingIoService>()
                .AddCommand<RootCommand>(root => root
                    .AddCommand<GetCommand>()
                    .AddCommand<PutCommand>()
                    .AddCommand<ScaleCommand>()
                    .AddCommand<RawCommand>()
                    .AddCommand<NumbersCommand>()
                    .AddCommand<PaintCommand>()
                    .AddCommand<TwiceCommand>()
                    .AddCommand<LateCommand>()
                    .AddCommand<GreedyCommand>()
                    .AddCommand<FreshCommand>());

            await using var provider = services.BuildServiceProvider();
            var commandManager = provider.GetRequiredService<ICommandManager>();
            var recorder = provider.GetRequiredService<ExecutionRecorder>();
            var io = (CapturingIoService)commandManager.IoService;

            try
            {
                await commandManager.CreateCommand<RootCommand>().RunAsync(args);
                return new RunResult(recorder, io, null);
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
            {
                return new RunResult(recorder, io, ex);
            }
        }
    }
}
