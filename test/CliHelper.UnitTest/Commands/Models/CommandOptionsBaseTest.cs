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
        // One option per count of args, each arg named by its position, so an error tells which arg it names.
        private sealed class ArityOptions : CommandOptionsBase
        {
            public CommandOption<int> One { get; } = new(null, "--one", "One arg") { ValueName = "a" };
            public CommandOption<int, int> Two { get; } = new(null, "--two", "Two args") { ValueNames = ("a", "b") };
            public CommandOption<int, int, int> Three { get; } = new(null, "--three", "Three args")
            {
                ValueNames = ("a", "b", "c")
            };
            public CommandOption<int, int, int, int> Four { get; } = new(null, "--four", "Four args")
            {
                ValueNames = ("a", "b", "c", "d")
            };
            public CommandOption<int, int, int, int, int> Five { get; } = new(null, "--five", "Five args")
            {
                ValueNames = ("a", "b", "c", "d", "e")
            };
        }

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

        // Options naming their args, beside an enum option keeping the name of its type.
        private sealed class NamedOptions : CommandOptionsBase
        {
            public CommandEnumOption<Severity> Level { get; } = new("-l", "--level", "Level of the alerts") { ValueName = "level" };
            public CommandOption<int, int> Range { get; } = new("-r", "--range", "Range of the values") { ValueNames = ("min", "max") };
            public CommandConvertedOption<TimeSpan> Ttl { get; } = new(null, "--ttl", "Days to live", ParseDays) { ValueName = "days" };
            public CommandEnumOption<Severity> Notify { get; } = new(null, "--notify", "Severity to notify");

            private static TimeSpan ParseDays(string arg) =>
                TimeSpan.FromDays(int.Parse(arg, CultureInfo.InvariantCulture));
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
            public CommandOption<int> One { get; } = new("-o", "--one", "One arg", defaultValue: 7);
            public CommandOption<string, double> Two { get; } = new("-w", "--two", "Two args");
            public CommandOption<int, string, Guid> Three { get; } = new("-e", "--three", "Three args");
            public CommandOption<int, int, int, int> Four { get; } = new("-f", "--four", "Four args");
            public CommandOption<int, string, double, Guid, TimeSpan> Five { get; } = new("-v", "--five", "Five args");
            public CommandEnumOption<Severity> Level { get; } = new("-l", "--level", "Level", defaultValue: Severity.Medium);
            public CommandConvertedOption<TimeSpan> Ttl { get; } = new("-t", "--ttl", "Days to live", ParseDays);

            private static TimeSpan ParseDays(string arg) =>
                int.TryParse(arg, CultureInfo.InvariantCulture, out var days) ?
                    TimeSpan.FromDays(days) :
                    throw new ArgumentException($"'{arg}' is not a number of days.");
        }

        // Consts.
        private const string SomeGuid = "3f2504e0-4f89-11d3-9a0c-0305e82c3301";

        // Tests.
        [Fact]
        public void AppendHelpNamesTheArgsAndListsTheValuesOfAnEnumArg()
        {
            // Setup.
            var options = new NamedOptions();
            var help = new HelpBuilder();

            // Action.
            options.AppendHelp(help, "Options:");

            // Assert.
            Assert.Equal(
                string.Join(
                    Environment.NewLine,
                    "Options:",
                    "  -l, --level level        Level of the alerts",
                    "                           level: low, medium, high",
                    "  -r, --range min max      Range of the values",
                    "      --ttl days           Days to live",
                    "      --notify severity    Severity to notify",
                    "                           severity: low, medium, high",
                    "",
                    ""),
                help.ToString());
        }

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
                ["--min", "1.5", "--max", "1.5", "--ranged", "1.5", "--pair", "11", "1"])); //only the second arg of --pair is bound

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
            var parsedArgs = WithItalianCulture(() => options.ParseArgs(args));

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
            options.ParseArgs(["--level", arg]);

            // Assert.
            Assert.Equal(expectedLevel, options.Level.Value);
        }

        [Fact]
        public void ParseArgsKeepsParsingSingleOptions()
        {
            // Setup.
            var options = new TestOptions();

            // Action.
            var parsedArgs = options.ParseArgs(["--alpha", "-n", "value", "--beta", "commandArg"]);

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
            options.ParseArgs(["--two", "a", "0.5"]);

            // Assert.
            Assert.False(options.One.IsFound);
            Assert.Equal(7, options.One.Value);
            Assert.Equal(Severity.Medium, options.Level.Value);
        }

        [Theory]
        [InlineData(new[] { "--one", "x" }, "'x' is not valid for --one a.")]
        [InlineData(new[] { "--two", "x", "2" }, "'x' is not valid for --two a.")]
        [InlineData(new[] { "--two", "1", "x" }, "'x' is not valid for --two b.")]
        [InlineData(new[] { "--three", "x", "2", "3" }, "'x' is not valid for --three a.")]
        [InlineData(new[] { "--three", "1", "x", "3" }, "'x' is not valid for --three b.")]
        [InlineData(new[] { "--three", "1", "2", "x" }, "'x' is not valid for --three c.")]
        [InlineData(new[] { "--four", "x", "2", "3", "4" }, "'x' is not valid for --four a.")]
        [InlineData(new[] { "--four", "1", "x", "3", "4" }, "'x' is not valid for --four b.")]
        [InlineData(new[] { "--four", "1", "2", "x", "4" }, "'x' is not valid for --four c.")]
        [InlineData(new[] { "--four", "1", "2", "3", "x" }, "'x' is not valid for --four d.")]
        [InlineData(new[] { "--five", "x", "2", "3", "4", "5" }, "'x' is not valid for --five a.")]
        [InlineData(new[] { "--five", "1", "x", "3", "4", "5" }, "'x' is not valid for --five b.")]
        [InlineData(new[] { "--five", "1", "2", "x", "4", "5" }, "'x' is not valid for --five c.")]
        [InlineData(new[] { "--five", "1", "2", "3", "x", "5" }, "'x' is not valid for --five d.")]
        [InlineData(new[] { "--five", "1", "2", "3", "4", "x" }, "'x' is not valid for --five e.")]
        public void ParseArgsNamesEachArgInItsErrors(string[] args, string expectedMessage)
        {
            // Setup.
            var options = new ArityOptions();

            // Action and assert.
            var exception = Assert.Throws<CommandLineException>(() => options.ParseArgs(args));
            Assert.Equal(expectedMessage, exception.Message);
        }

        [Theory]
        [InlineData(new[] { "--level", "urgent" }, "'urgent' is not valid for --level level.")]
        [InlineData(new[] { "--range", "1" }, "--range requires 2 args: min max.")]
        [InlineData(new[] { "--range", "1", "x" }, "'x' is not valid for --range max.")] //the name of the second arg
        public void ParseArgsNamesTheArgsInItsErrors(string[] args, string expectedMessage)
        {
            // Setup.
            var options = new NamedOptions();

            // Action and assert.
            var exception = Assert.Throws<CommandLineException>(() => options.ParseArgs(args));
            Assert.Equal(expectedMessage, exception.Message);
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
            var parsedArgs = options.ParseArgs(args);

            // Assert.
            Assert.Equal(expectedParsedArgs, parsedArgs);
            Assert.Equal(expectedAlpha, options.Alpha.IsFound);
            Assert.Equal(expectedBeta, options.Beta.IsFound);
            Assert.Equal(expectedGamma, options.Gamma.IsFound);
            Assert.Equal(expectedName, options.Name.Value);
        }

        [Theory]
        [InlineData(new[] { "-an" }, "-n requires 1 arg: string.")]
        [InlineData(new[] { "-r1" }, "-r requires 2 args: int32 int32.")]
        [InlineData(new[] { "-ax" }, "'-x' is not a valid option.")]
        [InlineData(new[] { "-aa" }, "option -a is duplicate.")]
        [InlineData(new[] { "--alpha", "-ba" }, "option -a is duplicate.")]
        public void ParseArgsRejectsInvalidComposedShortOptions(string[] args, string expectedMessage)
        {
            // Setup.
            var options = new TestOptions();

            // Action and assert.
            var exception = Assert.Throws<CommandLineException>(() => options.ParseArgs(args));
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
            var exception = Assert.Throws<InvalidOperationException>(() => options.ParseArgs([]));
            Assert.Equal(expectedMessage, exception.Message);
        }

        [Theory]
        [InlineData(new[] { "--one", "x" }, "'x' is not valid for --one int32.")]
        [InlineData(new[] { "-ox" }, "'x' is not valid for -o int32.")]                     //attached arg
        [InlineData(new[] { "--two", "a", "1,5" }, "'1,5' is not valid for --two double.")]  //no group separators: not 15
        [InlineData(new[] { "--five", "5", "c", "2.5", "not-a-guid", "01:30:00" }, "'not-a-guid' is not valid for --five guid.")]
        [InlineData(new[] { "--five", "5" }, "--five requires 5 args: int32 string double guid timespan.")]
        [InlineData(new[] { "--level", "3" }, "'3' is not valid for --level severity.")]                     //a number the enum doesn't define
        [InlineData(new[] { "--level", "Low, Medium" }, "'Low, Medium' is not valid for --level severity.")] //a combination of values
        [InlineData(new[] { "--level", "urgent" }, "'urgent' is not valid for --level severity.")]
        [InlineData(new[] { "--ttl", "soon" }, "'soon' is not a number of days.")]                            //by the conversion of the application
        public void ParseArgsRejectsOptionArgsMissingOrNotConvertible(string[] args, string expectedMessage)
        {
            // Setup.
            var options = new TypedOptions();

            // Action and assert.
            var exception = Assert.Throws<CommandLineException>(() => options.ParseArgs(args));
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
            var options = new NumberOptions();

            // Action and assert.
            var exception = WithItalianCulture(() =>
                Assert.Throws<CommandLineException>(() => options.ParseArgs(args)));
            Assert.Equal(
                string.Join(Environment.NewLine, ["invalid options:", .. expectedErrors.Select(error => "  " + error)]),
                exception.Message);
        }

        [Fact]
        public void ParseArgsReportsEveryViolatedRequirement()
        {
            // Setup.
            var options = new RequiringOptions();

            // Action and assert.
            var exception = Assert.Throws<CommandLineException>(() => options.ParseArgs(["-c", "0"]));
            Assert.Equal(
                string.Join(
                    Environment.NewLine,
                    "invalid options:",
                    "  --alpha is required.",
                    "  -c has min value 1."),
                exception.Message);
        }

        [Theory]
        [InlineData(new[] { "-a", "1", "-t", "2" }, "-a, -t are mutual exclusive.")]
        [InlineData(new[] { "-p", "batch", "-t", "2" }, "If -p is present then -t is forbidden.")]
        [InlineData(new[] { "--postage", "batch", "--amount", "31" }, "If --postage is present then --amount has max value 30.")]
        public void ParseArgsReportsOptionsViolatingTheirRelations(string[] args, string expectedError)
        {
            // Setup.
            var options = new RelatedOptions();

            // Action and assert.
            var exception = Assert.Throws<CommandLineException>(() => options.ParseArgs(args));
            Assert.Equal("invalid options:" + Environment.NewLine + "  " + expectedError, exception.Message);
        }

        [Fact]
        public void ParseArgsSkipsConditionalRequirementsOfOptionsNotFound()
        {
            // Setup.
            var options = new RelatedOptions();

            // Action.
            var parsedArgs = options.ParseArgs(["--amount", "31", "--label", "name"]);

            // Assert.
            Assert.Equal(4, parsedArgs);
        }

        [Theory]
        [InlineData(new[] { "--alpha", "-3", "--beta" }, 1)]   //a negative number
        [InlineData(new[] { "--alpha", "-", "--beta" }, 1)]    //a dash alone
        [InlineData(new[] { "--alpha", "--", "--beta" }, 2)]   //the end of the options, counted with them
        public void ParseArgsStopsAtTheFirstArgThatIsNotAnOption(string[] args, int expectedParsedArgs)
        {
            // Setup.
            var options = new TestOptions();

            // Action.
            var parsedArgs = options.ParseArgs(args);

            // Assert.
            Assert.Equal(expectedParsedArgs, parsedArgs);
            Assert.True(options.Alpha.IsFound);
            Assert.False(options.Beta.IsFound);
        }

        [Fact]
        public void ParseArgsTakesAttachedArgAsFirstOfRequiredArgs()
        {
            // Setup.
            var options = new TestOptions();

            // Action.
            var parsedArgs = options.ParseArgs(["-ar1", "2", "commandArg"]);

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
            var parsedArgs = options.ParseArgs(["-n", "-b", "commandArg"]);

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
