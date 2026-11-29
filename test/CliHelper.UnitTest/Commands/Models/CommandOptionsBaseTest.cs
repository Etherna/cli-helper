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
        // Strings, numbers only to their requirements.
        private sealed class NumberOptions : CommandOptionsBase
        {
            public override IEnumerable<CommandOption> Definitions =>
            [
                new CommandOption<string>(null, "--min", "Min", _ => { }),
                new CommandOption<string>(null, "--max", "Max", _ => { }),
                new CommandOption<string>(null, "--ranged", "Ranged", _ => { })
            ];

            public override IEnumerable<OptionRequirementBase> Requirements =>
            [
                new MinValueOptionRequirement("--min", 0.5),
                new MaxValueOptionRequirement("--max", 2.5),
                new RangeOptionRequirement("--ranged", 0.5, 2.5)
            ];
        }

        private sealed class RequiringOptions : CommandOptionsBase
        {
            public override IEnumerable<CommandOption> Definitions =>
            [
                new("-a", "--alpha", "Alpha flag", () => { }),
                new CommandOption<int>("-c", "--count", "Count", _ => { })
            ];

            public override IEnumerable<OptionRequirementBase> Requirements =>
            [
                new RequireOneOfOptionRequirement("-a"),
                new MinValueOptionRequirement("--count", 1)
            ];
        }

        public enum Severity { Low = 1, Medium = 2, High = 4 }

        private sealed class TestOptions : CommandOptionsBase
        {
            public bool Alpha { get; private set; }
            public bool Beta { get; private set; }
            public bool Gamma { get; private set; }
            public string? Name { get; private set; }
            public int[]? Range { get; private set; }

            public override IEnumerable<CommandOption> Definitions =>
            [
                new("-a", "--alpha", "Alpha flag", () => Alpha = true),
                new("-b", "--beta", "Beta flag", () => Beta = true),
                new("-g", "--gamma", "Gamma flag", () => Gamma = true),
                new CommandOption<string>("-n", "--name", "Name", value => Name = value),
                new CommandOption<int, int>("-r", "--range", "Range", (from, to) => Range = [from, to])
            ];
        }

        // One option per count of args, each of different types.
        private sealed class TypedOptions : CommandOptionsBase
        {
            public (int, int, int, int)? Four { get; private set; }
            public (int, string, double, Guid, TimeSpan)? Five { get; private set; }
            public Severity? Level { get; private set; }
            public int? One { get; private set; }
            public (int, string, Guid)? Three { get; private set; }
            public (string, double)? Two { get; private set; }

            public override IEnumerable<CommandOption> Definitions =>
            [
                new CommandOption<int>("-1", "--one", "One arg", a => One = a),
                new CommandOption<string, double>("-2", "--two", "Two args", (a, b) => Two = (a, b)),
                new CommandOption<int, string, Guid>("-3", "--three", "Three args", (a, b, c) => Three = (a, b, c)),
                new CommandOption<int, int, int, int>("-4", "--four", "Four args", (a, b, c, d) => Four = (a, b, c, d)),
                new CommandOption<int, string, double, Guid, TimeSpan>(
                    "-5", "--five", "Five args", (a, b, c, d, e) => Five = (a, b, c, d, e)),
                new CommandEnumOption<Severity>("-l", "--level", "Level", a => Level = a)
            ];
        }

        // Consts.
        private const string SomeGuid = "3f2504e0-4f89-11d3-9a0c-0305e82c3301";

        // Fields.
        private readonly IIoService ioService = Mock.Of<IIoService>();

        // Tests.
        [Fact]
        public void ParseArgsAcceptsNumbersWithTheInvariantCulture()
        {
            // Setup.
            var options = new NumberOptions();

            // Action.
            var parsedArgs = WithItalianCulture(() =>
                options.ParseArgs(["--min", "1.5", "--max", "1.5", "--ranged", "1.5"], ioService));

            // Assert.
            Assert.Equal(6, parsedArgs);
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
                "commandArg"
            ];

            // Action.
            var parsedArgs = WithItalianCulture(() => options.ParseArgs(args, ioService));

            // Assert.
            Assert.Equal(20, parsedArgs);
            Assert.Equal(1, options.One);
            Assert.Equal(("a", 0.5), options.Two);
            Assert.Equal((3, "b", Guid.Parse(SomeGuid)), options.Three);
            Assert.Equal((1, 2, 3, 4), options.Four);
            Assert.Equal((5, "c", 2.5, Guid.Parse(SomeGuid), TimeSpan.FromMinutes(90)), options.Five);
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
            Assert.Equal(expectedLevel, options.Level);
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
            Assert.True(options.Alpha);
            Assert.True(options.Beta);
            Assert.False(options.Gamma);
            Assert.Equal("value", options.Name);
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
            Assert.Equal(expectedAlpha, options.Alpha);
            Assert.Equal(expectedBeta, options.Beta);
            Assert.Equal(expectedGamma, options.Gamma);
            Assert.Equal(expectedName, options.Name);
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
        [InlineData(new[] { "--one", "x" }, "'x' is not a valid int32 for --one.")]
        [InlineData(new[] { "-1x" }, "'x' is not a valid int32 for -1.")]                     //attached arg
        [InlineData(new[] { "--two", "a", "1,5" }, "'1,5' is not a valid double for --two.")]  //no group separators: not 15
        [InlineData(new[] { "--five", "5", "c", "2.5", "not-a-guid", "01:30:00" }, "'not-a-guid' is not a valid guid for --five.")]
        [InlineData(new[] { "--five", "5" }, "--five requires 5 args: int32 string double guid timespan.")]
        [InlineData(new[] { "--level", "3" }, "'3' is not a valid severity for --level.")]                     //a number the enum doesn't define
        [InlineData(new[] { "--level", "Low, Medium" }, "'Low, Medium' is not a valid severity for --level.")] //a combination of values
        [InlineData(new[] { "--level", "urgent" }, "'urgent' is not a valid severity for --level.")]
        public void ParseArgsRejectsOptionArgsMissingOrNotConvertible(string[] args, string expectedMessage)
        {
            // Setup.
            var options = new TypedOptions();

            // Action and assert.
            var exception = Assert.Throws<ArgumentException>(() => options.ParseArgs(args, ioService));
            Assert.Equal(expectedMessage, exception.Message);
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
        [InlineData(new[] { "--min", "0.25", "--max", "3.5", "--ranged", "3.5" }, new[] {
            "--min has min value 0.5.",
            "--max has max value 2.5.",
            "--ranged has value in range [0.5, 2.5]." })]       //decimal point, also in the bounds
        [InlineData(new[] { "--min", "1,5", "--max", "1,5", "--ranged", "1,5" }, new[] {
            "Invalid argument value: --min 1,5",
            "Invalid argument value: --max 1,5",
            "Invalid argument value: --ranged 1,5" })]          //no group separators: neither 15 nor 1.5
        public void ParseArgsReportsNumbersViolatingRequirementsWithTheInvariantCulture(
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
        public void ParseArgsTakesAttachedArgAsFirstOfRequiredArgs()
        {
            // Setup.
            var options = new TestOptions();

            // Action.
            var parsedArgs = options.ParseArgs(["-ar1", "2", "commandArg"], ioService);

            // Assert.
            Assert.Equal(2, parsedArgs);
            Assert.True(options.Alpha);
            Assert.Equal(new[] { 1, 2 }, options.Range);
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
            Assert.Equal("-b", options.Name);
            Assert.False(options.Beta);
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
                ["--min has min value 0.5.", "--max has max value 2.5.", "--ranged has value in range [0.5, 2.5]."],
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
