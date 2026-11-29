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
        private sealed class NumberOptions : CommandOptionsBase
        {
            public override IEnumerable<CommandOption> Definitions =>
            [
                new(null, "--min", "Min", _ => { }, [typeof(double)]),
                new(null, "--max", "Max", _ => { }, [typeof(double)]),
                new(null, "--ranged", "Ranged", _ => { }, [typeof(double)])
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
                new("-a", "--alpha", "Alpha flag", _ => { }),
                new("-c", "--count", "Count", _ => { }, [typeof(int)])
            ];

            public override IEnumerable<OptionRequirementBase> Requirements =>
            [
                new RequireOneOfOptionRequirement("-a"),
                new MinValueOptionRequirement("--count", 1)
            ];
        }

        private sealed class TestOptions : CommandOptionsBase
        {
            public bool Alpha { get; private set; }
            public bool Beta { get; private set; }
            public bool Gamma { get; private set; }
            public string? Name { get; private set; }
            public string[]? Range { get; private set; }

            public override IEnumerable<CommandOption> Definitions =>
            [
                new("-a", "--alpha", "Alpha flag", _ => Alpha = true),
                new("-b", "--beta", "Beta flag", _ => Beta = true),
                new("-g", "--gamma", "Gamma flag", _ => Gamma = true),
                new("-n", "--name", "Name", args => Name = args[0], [typeof(string)]),
                new("-r", "--range", "Range", args => Range = args, [typeof(int), typeof(int)])
            ];
        }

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
        [InlineData(new[] { "-an" }, "-n requires 1 args: string")]
        [InlineData(new[] { "-r1" }, "-r requires 2 args: int32 int32")]
        [InlineData(new[] { "-ax" }, "-x is not a valid option")]
        [InlineData(new[] { "-aa" }, "-a option is duplicate")]
        [InlineData(new[] { "--alpha", "-ba" }, "-a option is duplicate")]
        public void ParseArgsRejectsInvalidComposedShortOptions(string[] args, string expectedMessage)
        {
            // Setup.
            var options = new TestOptions();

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
            Assert.Equal(new[] { "1", "2" }, options.Range);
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
