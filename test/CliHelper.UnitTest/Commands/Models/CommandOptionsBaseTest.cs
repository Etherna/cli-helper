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
using Moq;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Xunit;

namespace Etherna.CliHelper.Commands.Models
{
    public class CommandOptionsBaseTest
    {
        // Internal classes.
        // Two options from a single helper line, so their order is unknown.
        private sealed class CommonLineOptions : CommandOptionsBase
        {
            public CommandOption First { get; } = CreateFlag("--first");
            public CommandOption Second { get; } = CreateFlag("--second");

            private static CommandOption CreateFlag(string longName) => new(null, longName, "Flag");
        }

        // An option of another file, like the half of a partial class, so their order is unknown.
        private sealed class DistantOptions : CommandOptionsBase
        {
            public CommandOption Here { get; } = new(null, "--here", "Here");
            public CommandOption There { get; } = new(null, "--there", "There", declarationFilePath: "Other.cs");
        }

        // Declared before the class it extends, so its lines come first.
        private sealed class ExtendedOptions : SharedOptions
        {
            public CommandOption Zulu { get; } = new(null, "--zulu", "Zulu");
            public CommandOption Alpha { get; } = new(null, "--alpha", "Alpha");
        }

        // A requirement on an option of another instance.
        private sealed class ForeignOptions : CommandOptionsBase
        {
            private static readonly CommandOption otherOption = new(null, "--other", "Other");

            public CommandOption Own { get; } = new(null, "--own", "Own");

            public override IEnumerable<OptionRequirementBase> Requirements =>
            [
                new RequireOneOfOptionRequirement(Own, otherOption)
            ];
        }

        // An option created anew on every read, losing what it is found with.
        private sealed class FreshOptions : CommandOptionsBase
        {
            public CommandOption Flag => new(null, "--flag", "Flag");
        }

        private sealed class MissingOptions : CommandOptionsBase
        {
            public CommandOption? Missing { get; }
        }

        // One option per value requirement.
        private sealed class NumberOptions : CommandOptionsBase
        {
            public CommandOption<double> Min { get; } = new(null, "--min", "Min");
            public CommandOption<double> Max { get; } = new(null, "--max", "Max");
            public CommandOption<double> Ranged { get; } = new(null, "--ranged", "Ranged");
            public CommandOption<long> Big { get; } = new(null, "--big", "Big");
            public CommandOption<int, int> Pair { get; } = new(null, "--pair", "Pair");

            public override IEnumerable<OptionRequirementBase> Requirements =>
            [
                new MinValueOptionRequirement<double>(Min, 0.5),
                new MaxValueOptionRequirement<double>(Max, 2.5),
                new RangeOptionRequirement<double>(Ranged, 0.5, 2.5),
                new MaxValueOptionRequirement<long>(Big, 9007199254740992), //2^53
                new MaxValueOptionRequirement<int>(Pair.Arg2, 10)
            ];
        }

        // Options related by requirements, like a postage batch either bought or reused.
        private sealed class RelatedOptions : CommandOptionsBase
        {
            public CommandOption<int> Amount { get; } = new("-a", "--amount", "Amount");
            public CommandOption<int> Ttl { get; } = new("-t", "--ttl", "Days to live");
            public CommandOption<string> Postage { get; } = new("-p", "--postage", "Existing postage batch");
            public CommandOption<string> Label { get; } = new("-l", "--label", "Label");

            public override IEnumerable<OptionRequirementBase> Requirements =>
            [
                new ExclusiveOptionRequirement(Amount, Ttl),
                new IfPresentThenOptionRequirement(Postage, new ForbiddenOptionRequirement(Label, Ttl)),
                new IfPresentThenOptionRequirement(Postage, new MaxValueOptionRequirement<int>(Amount, 30))
            ];
        }

        private sealed class RequiringOptions : CommandOptionsBase
        {
            public CommandOption Alpha { get; } = new("-a", "--alpha", "Alpha flag");
            public CommandOption<int> Count { get; } = new("-c", "--count", "Count");

            public override IEnumerable<OptionRequirementBase> Requirements =>
            [
                new RequireOneOfOptionRequirement(Alpha),
                new MinValueOptionRequirement<int>(Count, 1)
            ];
        }

        public enum Severity { Low = 1, Medium = 2, High = 4 }

        // Extended by a class declared before it.
        private abstract class SharedOptions : CommandOptionsBase
        {
            public CommandOption Verbose { get; } = new("-v", "--verbose", "Verbose");
        }

        private sealed class TestOptions : CommandOptionsBase
        {
            public CommandOption Alpha { get; } = new("-a", "--alpha", "Alpha flag");
            public CommandOption Beta { get; } = new("-b", "--beta", "Beta flag");
            public CommandOption Gamma { get; } = new("-g", "--gamma", "Gamma flag");
            public CommandOption<string> Name { get; } = new("-n", "--name", "Name");
            public CommandOption<int, int> Range { get; } = new("-r", "--range", "Range");
        }

        // One option per count of args, each of different types, an enum one, and a converted one.
        private sealed class TypedOptions : CommandOptionsBase
        {
            public CommandOption<int> One { get; } = new("-1", "--one", "One arg", defaultValue: 7);
            public CommandOption<string, double> Two { get; } = new("-2", "--two", "Two args");
            public CommandOption<int, string, Guid> Three { get; } = new("-3", "--three", "Three args");
            public CommandOption<int, int, int, int> Four { get; } = new("-4", "--four", "Four args");
            public CommandOption<int, string, double, Guid, TimeSpan> Five { get; } = new("-5", "--five", "Five args");
            public CommandEnumOption<Severity> Level { get; } = new("-l", "--level", "Level", defaultValue: Severity.Medium);
            public CommandConvertedOption<TimeSpan> Ttl { get; } = new("-t", "--ttl", "Days to live", ParseDays);

            private static TimeSpan ParseDays(string arg) =>
                int.TryParse(arg, CultureInfo.InvariantCulture, out var days) ?
                    TimeSpan.FromDays(days) :
                    throw new ArgumentException($"'{arg}' is not a number of days.");
        }

        // Consts.
        private const string SomeGuid = "3f2504e0-4f89-11d3-9a0c-0305e82c3301";

        // Fields.
        private readonly IIoService ioService = Mock.Of<IIoService>();

        // Tests.
        [Fact]
        public void DefinitionsAreInTheOrderOfTheirDeclarations()
        {
            // Setup.
            var options = new ExtendedOptions();

            // Action.
            var longNames = options.Definitions.Select(o => o.LongName).ToArray();

            // Assert.
            Assert.Equal(["--verbose", "--zulu", "--alpha"], longNames); //the ones of the base class first
        }

        [Fact]
        public void ParseArgsAcceptsArgsSatisfyingRequirements()
        {
            // Setup.
            var options = new NumberOptions();

            // Action.
            var parsedArgs = WithItalianCulture(() => options.ParseArgs(
                ["--min", "1.5", "--max", "1.5", "--ranged", "1.5", "--pair", "11", "1"], //only the second arg of --pair is bound
                ioService));

            // Assert.
            Assert.Equal(9, parsedArgs);
        }

        [Fact]
        public void ParseArgsConvertsOptionArgsToTheirTypes()
        {
            // Setup.
            var options = new TypedOptions();
            string[] args =
            [
                "--one", "1",
                "--two", "a", "0.5",
                "--three", "3", "b", SomeGuid,
                "--four", "1", "2", "3", "4",
                "--five", "5", "c", "2.5", SomeGuid, "01:30:00",
                "--ttl", "2",
                "commandArg"
            ];

            // Action.
            var parsedArgs = WithItalianCulture(() => options.ParseArgs(args, ioService));

            // Assert.
            Assert.Equal(22, parsedArgs);
            Assert.Equal(1, options.One.Value);
            Assert.Equal(("a", 0.5), options.Two.Value);
            Assert.Equal((3, "b", Guid.Parse(SomeGuid)), options.Three.Value);
            Assert.Equal((1, 2, 3, 4), options.Four.Value);
            Assert.Equal((5, "c", 2.5, Guid.Parse(SomeGuid), TimeSpan.FromMinutes(90)), options.Five.Value);
            Assert.Equal(TimeSpan.FromDays(2), options.Ttl.Value);
        }

        [Theory]
        [InlineData("high", Severity.High)]
        [InlineData("MEDIUM", Severity.Medium)] //any case
        [InlineData("1", Severity.Low)]         //the number of a value
        public void ParseArgsConvertsEnumOptionArgsByNameOrNumber(string arg, Severity expectedLevel)
        {
            // Setup.
            var options = new TypedOptions();

            // Action.
            options.ParseArgs(["--level", arg], ioService);

            // Assert.
            Assert.Equal(expectedLevel, options.Level.Value);
        }

        [Fact]
        public void ParseArgsKeepsParsingSingleOptions()
        {
            // Setup.
            var options = new TestOptions();

            // Action.
            var parsedArgs = options.ParseArgs(["--alpha", "-n", "value", "--beta", "commandArg"], ioService);

            // Assert.
            Assert.Equal(4, parsedArgs);
            Assert.True(options.Alpha.IsFound);
            Assert.True(options.Beta.IsFound);
            Assert.False(options.Gamma.IsFound);
            Assert.Equal("value", options.Name.Value);
        }

        [Fact]
        public void ParseArgsLeavesTheDefaultValuesOfOptionsNotFound()
        {
            // Setup.
            var options = new TypedOptions();

            // Action.
            options.ParseArgs(["--two", "a", "0.5"], ioService);

            // Assert.
            Assert.False(options.One.IsFound);
            Assert.Equal(7, options.One.Value);
            Assert.Equal(Severity.Medium, options.Level.Value);
        }

        [Theory]
        [InlineData(new[] { "-ab" }, 1, true, true, false, null)]
        [InlineData(new[] { "-ba", "commandArg" }, 1, true, true, false, null)]
        [InlineData(new[] { "-gab", "commandArg" }, 1, true, true, true, null)]
        [InlineData(new[] { "-ab", "-n", "value", "commandArg" }, 3, true, true, false, "value")]
        [InlineData(new[] { "-n", "value", "-ga", "commandArg" }, 3, true, false, true, "value")]
        [InlineData(new[] { "-an", "value", "commandArg" }, 2, true, false, false, "value")] //ends the group, takes the following arg
        [InlineData(new[] { "-anvalue", "commandArg" }, 1, true, false, false, "value")]     //ends the group, takes the rest of it
        [InlineData(new[] { "-nvalue", "-b" }, 2, false, true, false, "value")]
        [InlineData(new[] { "-nab", "commandArg" }, 1, false, false, false, "ab")]           //the rest of the group is the arg, not options
        public void ParseArgsParsesComposedShortOptions(
            string[] args, int expectedParsedArgs, bool expectedAlpha, bool expectedBeta, bool expectedGamma, string? expectedName)
        {
            // Setup.
            var options = new TestOptions();

            // Action.
            var parsedArgs = options.ParseArgs(args, ioService);

            // Assert.
            Assert.Equal(expectedParsedArgs, parsedArgs);
            Assert.Equal(expectedAlpha, options.Alpha.IsFound);
            Assert.Equal(expectedBeta, options.Beta.IsFound);
            Assert.Equal(expectedGamma, options.Gamma.IsFound);
            Assert.Equal(expectedName, options.Name.Value);
        }

        [Theory]
        [InlineData(new[] { "-an" }, "-n requires 1 args: string.")]
        [InlineData(new[] { "-r1" }, "-r requires 2 args: int32 int32.")]
        [InlineData(new[] { "-ax" }, "'-x' is not a valid option.")]
        [InlineData(new[] { "-aa" }, "option -a is duplicate.")]
        [InlineData(new[] { "--alpha", "-ba" }, "option -a is duplicate.")]
        public void ParseArgsRejectsInvalidComposedShortOptions(string[] args, string expectedMessage)
        {
            // Setup.
            var options = new TestOptions();

            // Action and assert.
            var exception = Assert.Throws<ArgumentException>(() => options.ParseArgs(args, ioService));
            Assert.Equal(expectedMessage, exception.Message);
        }

        [Theory]
        [InlineData(typeof(CommonLineOptions), "Options --first and --second of command 'CommonLineOptions' are declared on the same line, so their order is unknown")]
        [InlineData(typeof(DistantOptions), "Options --here and --there of command 'DistantOptions' are declared in different files, so their order is unknown")]
        [InlineData(typeof(ForeignOptions), "A requirement of command 'ForeignOptions' references option --other, which is not one of its options")]
        [InlineData(typeof(FreshOptions), "Option --flag of command 'FreshOptions' must return the same instance on every read, like { get; } = new(...)")]
        [InlineData(typeof(MissingOptions), "Option property Missing of command 'MissingOptions' holds no option")]
        public void ParseArgsRejectsInvalidOptionDeclarations(Type optionsType, string expectedMessage)
        {
            // Setup.
            var options = (CommandOptionsBase)Activator.CreateInstance(optionsType)!;

            // Action and assert.
            var exception = Assert.Throws<InvalidOperationException>(() => options.ParseArgs([], ioService));
            Assert.Equal(expectedMessage, exception.Message);
        }

        [Theory]
        [InlineData(new[] { "--one", "x" }, "'x' is not a valid int32 for --one.")]
        [InlineData(new[] { "-1x" }, "'x' is not a valid int32 for -1.")]                     //attached arg
        [InlineData(new[] { "--two", "a", "1,5" }, "'1,5' is not a valid double for --two.")]  //no group separators: not 15
        [InlineData(new[] { "--five", "5", "c", "2.5", "not-a-guid", "01:30:00" }, "'not-a-guid' is not a valid guid for --five.")]
        [InlineData(new[] { "--five", "5" }, "--five requires 5 args: int32 string double guid timespan.")]
        [InlineData(new[] { "--level", "3" }, "'3' is not a valid severity for --level.")]                     //a number the enum doesn't define
        [InlineData(new[] { "--level", "Low, Medium" }, "'Low, Medium' is not a valid severity for --level.")] //a combination of values
        [InlineData(new[] { "--level", "urgent" }, "'urgent' is not a valid severity for --level.")]
        [InlineData(new[] { "--ttl", "soon" }, "'soon' is not a number of days.")]                            //by the conversion of the application
        public void ParseArgsRejectsOptionArgsMissingOrNotConvertible(string[] args, string expectedMessage)
        {
            // Setup.
            var options = new TypedOptions();

            // Action and assert.
            var exception = Assert.Throws<ArgumentException>(() => options.ParseArgs(args, ioService));
            Assert.Equal(expectedMessage, exception.Message);
        }

        [Theory]
        [InlineData(new[] { "--min", "0.25", "--max", "3.5", "--ranged", "3.5" }, new[] {
            "--min has min value 0.5.",
            "--max has max value 2.5.",
            "--ranged has value in range [0.5, 2.5]." })]       //decimal point, also in the bounds
        [InlineData(new[] { "--big", "9007199254740993" }, new[] {
            "--big has max value 9007199254740992." })]         //2^53 + 1, equal to the bound as a double
        [InlineData(new[] { "--pair", "1", "11" }, new[] {
            "--pair arg 2 has max value 10." })]
        public void ParseArgsReportsConvertedArgsViolatingRequirements(
            string[] args, string[] expectedErrors)
        {
            // Setup.
            var expectedError = "Invalid options:" + Environment.NewLine +
                string.Concat(expectedErrors.Select(error => "  " + error + Environment.NewLine));
            var ioServiceMock = new Mock<IIoService>();
            var options = new NumberOptions();

            // Action and assert.
            var exception = WithItalianCulture(() =>
                Assert.Throws<ArgumentException>(() => options.ParseArgs(args, ioServiceMock.Object)));
            Assert.Equal("Errors with command options", exception.Message);
            ioServiceMock.Verify(io => io.WriteError(expectedError), Times.Once);
        }

        [Fact]
        public void ParseArgsReportsEveryViolatedRequirement()
        {
            // Setup.
            var ioServiceMock = new Mock<IIoService>();
            var options = new RequiringOptions();

            // Action and assert.
            var exception = Assert.Throws<ArgumentException>(() => options.ParseArgs(["-c", "0"], ioServiceMock.Object));
            Assert.Equal("Errors with command options", exception.Message);
            ioServiceMock.Verify(io => io.WriteError(
                "Invalid options:" + Environment.NewLine +
                "  --alpha is required." + Environment.NewLine +
                "  -c has min value 1." + Environment.NewLine), Times.Once);
        }

        [Theory]
        [InlineData(new[] { "-a", "1", "-t", "2" }, "-a, -t are mutual exclusive.")]
        [InlineData(new[] { "-p", "batch", "-t", "2" }, "If -p is present then -t is forbidden.")]
        [InlineData(new[] { "--postage", "batch", "--amount", "31" }, "If --postage is present then --amount has max value 30.")]
        public void ParseArgsReportsOptionsViolatingTheirRelations(string[] args, string expectedError)
        {
            // Setup.
            var ioServiceMock = new Mock<IIoService>();
            var options = new RelatedOptions();

            // Action and assert.
            var exception = Assert.Throws<ArgumentException>(() => options.ParseArgs(args, ioServiceMock.Object));
            Assert.Equal("Errors with command options", exception.Message);
            ioServiceMock.Verify(io => io.WriteError(
                "Invalid options:" + Environment.NewLine +
                "  " + expectedError + Environment.NewLine), Times.Once);
        }

        [Fact]
        public void ParseArgsSkipsConditionalRequirementsOfOptionsNotFound()
        {
            // Setup.
            var options = new RelatedOptions();

            // Action.
            var parsedArgs = options.ParseArgs(["--amount", "31", "--label", "name"], ioService);

            // Assert.
            Assert.Equal(4, parsedArgs);
        }

        [Fact]
        public void ParseArgsTakesAttachedArgAsFirstOfRequiredArgs()
        {
            // Setup.
            var options = new TestOptions();

            // Action.
            var parsedArgs = options.ParseArgs(["-ar1", "2", "commandArg"], ioService);

            // Assert.
            Assert.Equal(2, parsedArgs);
            Assert.True(options.Alpha.IsFound);
            Assert.Equal((1, 2), options.Range.Value);
        }

        [Fact]
        public void ParseArgsTakesFollowingArgsStartingWithDashAsOptionArgs()
        {
            // Setup.
            var options = new TestOptions();

            // Action.
            var parsedArgs = options.ParseArgs(["-n", "-b", "commandArg"], ioService);

            // Assert.
            Assert.Equal(2, parsedArgs);
            Assert.Equal("-b", options.Name.Value);
            Assert.False(options.Beta.IsFound);
        }

        [Fact]
        public void RequirementsPrintTheirBoundsWithTheInvariantCulture()
        {
            // Setup.
            var options = new NumberOptions();

            // Action.
            var helpLines = WithItalianCulture(() =>
                options.Requirements.Select(requirement => requirement.PrintHelpLine(options)).ToArray());

            // Assert.
            Assert.Equal(
                [
                    "--min has min value 0.5.",
                    "--max has max value 2.5.",
                    "--ranged has value in range [0.5, 2.5].",
                    "--big has max value 9007199254740992.",
                    "--pair arg 2 has max value 10."
                ],
                helpLines);
        }

        [Fact]
        public void RequirementsPrintTheOptionsTheyReference()
        {
            // Setup.
            var options = new RelatedOptions();

            // Action.
            var helpLines = options.Requirements.Select(requirement => requirement.PrintHelpLine(options)).ToArray();

            // Assert.
            Assert.Equal(
                [
                    "--amount, --ttl are mutual exclusive.",
                    "If --postage is present then --label, --ttl are forbidden.",
                    "If --postage is present then --amount has max value 30."
                ],
                helpLines);
        }

        // Helpers.
        // Runs with the current culture of an Italian user: decimal comma, dot grouping.
        private static T WithItalianCulture<T>(Func<T> func)
        {
            var currentCulture = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("it-IT");
            try
            {
                return func();
            }
            finally
            {
                CultureInfo.CurrentCulture = currentCulture;
            }
        }
    }
}
