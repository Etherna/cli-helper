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
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Etherna.CliHelper.Services
{
    // Console.Out and Console.Error are shared by the whole process: the tests redirecting them run alone.
    [Collection(nameof(ConsoleIoServiceTest))]
    [CollectionDefinition(nameof(ConsoleIoServiceTest), DisableParallelization = true)]
    public sealed partial class ConsoleIoServiceTest : IDisposable
    {
        // Internal classes.
        [CommandDescription("A sample command line tool")]
        private sealed class ToolCommand : CommandBase;

        // Fields.
        private readonly StringWriter error = new();
        private readonly TextWriter originalError = Console.Error;
        private readonly TextWriter originalOutput = Console.Out;
        private readonly StringWriter output = new();

        // Constructor.
        public ConsoleIoServiceTest()
        {
            Console.SetError(error);
            Console.SetOut(output);
        }

        // Data.
        public static TheoryData<Action<ConsoleIoService>, string, string> DefaultTimeStampedWritesAndTheirStreams => new()
        {
            { io => io.Write("data"), "data", "" },
            { io => io.WriteLine("data"), "data" + Environment.NewLine, "" },
            { io => io.WriteProgress("data"), "data" + Environment.NewLine, "" },
            { io => io.WriteSuccess("data"), "data", "" },
            { io => io.WriteSuccessLine("data"), "data" + Environment.NewLine, "" },
            { io => io.WriteError("data"), "", "data" },
            { io => io.WriteErrorLine("data"), "", "data" + Environment.NewLine }
        };

        public static TheoryData<string, Action<ConsoleIoService>, string> LogOnStandardErrorColoredWrites => new()
        {
            { nameof(ConsoleColorDepth.None), io => io.WriteErrorLine("failure"), "failure" + Environment.NewLine },
            { nameof(ConsoleColorDepth.Palette16), io => io.WriteErrorLine("failure"), "\u001b[31mfailure\u001b[39m" + Environment.NewLine },
            { nameof(ConsoleColorDepth.TrueColor), io => io.WriteSuccess("done"), "\u001b[32mdone\u001b[39m" },                            //the 16 colors at any depth
            { nameof(ConsoleColorDepth.Palette16), io => io.Write("data", Color.FromArgb(0x61, 0xD6, 0xD6)), "\u001b[96mdata\u001b[39m" }, //the nearest ConsoleColor, Cyan
            { nameof(ConsoleColorDepth.TrueColor), io => io.Write("data", Color.FromArgb(0x01, 0x02, 0x03)), "\u001b[38;2;1;2;3mdata\u001b[39m" }
        };

        public static TheoryData<Action<ConsoleIoService>, string, string> LogOnStandardErrorWritesAndTheirStreams => new()
        {
            { io => io.Write("data"), "", "data" },
            { io => io.Write("data", false), "", "data" },
            { io => io.Write("data", Color.Red), "", "data" },
            { io => io.WriteData("data"), "data", "" },
            { io => io.WriteData("data", Color.Red), "data", "" },
            { io => io.WriteDataLine("data"), "data" + Environment.NewLine, "" },
            { io => io.WriteLine("data"), "", "data" + Environment.NewLine },
            { io => io.WriteLine("data", false), "", "data" + Environment.NewLine },
            { io => io.WriteProgress("data"), "", "data" + Environment.NewLine },
            { io => io.WriteProgress("data", false), "", "data" + Environment.NewLine },
            { io => io.WriteSuccess("data"), "", "data" },
            { io => io.WriteSuccess("data", false), "", "data" },
            { io => io.WriteSuccessLine("data"), "", "data" + Environment.NewLine },
            { io => io.WriteSuccessLine("data", false), "", "data" + Environment.NewLine }
        };

        public static TheoryData<int, string[], string> ProgressesAndTheirLine => new()
        {
            { 80, ["10%", "100%"], "\r10%\r100%" },
            { 80, ["1000 chunks", "done"], "\r1000 chunks\rdone       " },     //spaces cover the longer progress
            { 10, ["0123456789", "012345678"], "\r012345678\r012345678" },   //cut, leaving the last column free
            { 0, ["0123456789"], "\r0123456789" }                             //a terminal telling no width
        };

        public static TheoryData<Action<ConsoleIoService, bool>, string, string> TimeStampedWritesAndTheirStreams => new()
        {
            { (io, addTimeStamp) => io.Write("data", addTimeStamp), "data", "" },
            { (io, addTimeStamp) => io.WriteLine("data", addTimeStamp), "data" + Environment.NewLine, "" },
            { (io, addTimeStamp) => io.WriteProgress("data", addTimeStamp), "data" + Environment.NewLine, "" },
            { (io, addTimeStamp) => io.WriteSuccess("data", addTimeStamp), "data", "" },
            { (io, addTimeStamp) => io.WriteSuccessLine("data", addTimeStamp), "data" + Environment.NewLine, "" },
            { (io, addTimeStamp) => io.WriteError("data", addTimeStamp), "", "data" },
            { (io, addTimeStamp) => io.WriteErrorLine("data", addTimeStamp), "", "data" + Environment.NewLine }
        };

        public static TheoryData<Action<ConsoleIoService>, string, string> WritesAndTheirStreams => new()
        {
            { io => io.Write("data"), "data", "" },
            { io => io.WriteLine("data"), "data" + Environment.NewLine, "" },
            { io => io.WriteSuccess("data"), "data", "" },
            { io => io.WriteSuccessLine("data"), "data" + Environment.NewLine, "" },
            { io => io.WriteError("failure"), "", "failure" },
            { io => io.WriteErrorLine("failure"), "", "failure" + Environment.NewLine },
            { io => io.WriteException(new InvalidOperationException("failure")), "", "InvalidOperationException: failure" + Environment.NewLine }
        };

        // Methods.
        public void Dispose()
        {
            Console.SetError(originalError);
            Console.SetOut(originalOutput);
            error.Dispose();
            output.Dispose();
        }

        // Tests.
        [Fact]
        public async Task AddCliHelperGivesTheIoServiceItsOptions()
        {
            // Setup.
            var services = new ServiceCollection();
            services.AddCliHelper<ConsoleIoService>(ioServiceOptions: new IoServiceOptions { IsTimeStampAdded = true });
            await using var serviceProvider = services.BuildServiceProvider();

            // Action.
            serviceProvider.GetRequiredService<IIoService>().WriteLine("data");

            // Assert.
            var match = TimeStampRegex().Match(output.ToString());
            Assert.True(match.Success, output.ToString());
            Assert.Equal("data" + Environment.NewLine, output.ToString()[match.Length..]);
        }

        [Theory]
        [InlineData(false, false, "", false, false, nameof(ConsoleColorDepth.Palette16))]                     //a terminal naming no depth
        [InlineData(false, false, "TERM=xterm-256color", false, false, nameof(ConsoleColorDepth.Palette256))]
        [InlineData(false, false, "COLORTERM=truecolor TERM=xterm-256color", false, false, nameof(ConsoleColorDepth.TrueColor))]
        [InlineData(false, false, "COLORTERM=24bit", false, false, nameof(ConsoleColorDepth.TrueColor))]
        [InlineData(false, false, "COLORTERM=truecolor NO_COLOR=1", false, false, nameof(ConsoleColorDepth.None))]
        [InlineData(false, false, "COLORTERM=truecolor NO_COLOR=", false, false, nameof(ConsoleColorDepth.None))] //whatever its value
        [InlineData(false, false, "COLORTERM=truecolor TERM=dumb", false, false, nameof(ConsoleColorDepth.None))]
        [InlineData(false, true, "COLORTERM=truecolor", false, false, nameof(ConsoleColorDepth.None))]
        [InlineData(false, true, "COLORTERM=truecolor DOTNET_SYSTEM_CONSOLE_ALLOW_ANSI_COLOR_REDIRECTION=True", false, false, nameof(ConsoleColorDepth.TrueColor))]
        [InlineData(false, true, "COLORTERM=truecolor DOTNET_SYSTEM_CONSOLE_ALLOW_ANSI_COLOR_REDIRECTION=yes", false, false, nameof(ConsoleColorDepth.None))]
        [InlineData(false, false, "", true, true, nameof(ConsoleColorDepth.TrueColor))]                       //a Windows console interpreting the sequences
        [InlineData(false, false, "COLORTERM=truecolor TERM=xterm-256color", true, false, nameof(ConsoleColorDepth.Palette16))] //on Windows the console decides
        [InlineData(false, false, "NO_COLOR=1", true, true, nameof(ConsoleColorDepth.None))]
        [InlineData(true, false, "", true, false, nameof(ConsoleColorDepth.None))]                            //the runtime colors the standard output only
        [InlineData(true, false, "", true, true, nameof(ConsoleColorDepth.TrueColor))]
        public void GetColorDepthFollowsTheStreamAndTheEnvironment(
            bool isStandardError,
            bool isRedirected,
            string environment,
            bool isWindows,
            bool isVirtualTerminalEnabled,
            string expectedDepth)
        {
            // Setup.
            var variables = environment
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Select(v => v.Split('=', 2))
                .ToDictionary(v => v[0], v => v[1]);

            // Action.
            var depth = ConsoleIoService.GetColorDepth(
                isStandardError,
                isRedirected,
                variables.GetValueOrDefault,
                isWindows,
                () => isVirtualTerminalEnabled);

            // Assert.
            Assert.Equal(expectedDepth, depth.ToString());
        }

        [Theory]
        [InlineData(0x00, 0xAA, 0xBE, ConsoleColor.DarkCyan)]
        [InlineData(0x32, 0x88, 0xC6, ConsoleColor.DarkCyan)]
        [InlineData(0xFF, 0xFF, 0xFF, ConsoleColor.White)]
        public void GetNearestConsoleColorMeasuresOnTheWindowsConsoleScheme(
            int red,
            int green,
            int blue,
            ConsoleColor expectedConsoleColor)
        {
            // Action.
            var consoleColor = ConsoleIoService.GetNearestConsoleColor(Color.FromArgb(red, green, blue));

            // Assert.
            Assert.Equal(expectedConsoleColor, consoleColor);
        }

        [Theory]
        [InlineData(0x32, 0x88, 0xC6, 68)]  //levels 95, 135, 215 of the cube
        [InlineData(0x00, 0xAA, 0xBE, 37)]  //levels 0, 175, 175 of the cube
        [InlineData(0xFF, 0x00, 0x00, 196)]
        [InlineData(0x00, 0x00, 0x00, 16)]  //the cube holds black and white
        [InlineData(0xFF, 0xFF, 0xFF, 231)]
        [InlineData(0x80, 0x80, 0x80, 244)] //nearer to the grays than to the cube
        public void GetPalette256IndexTakesTheNearestOfTheCubeAndTheGrays(int red, int green, int blue, int expectedIndex)
        {
            // Action.
            var index = ConsoleIoService.GetPalette256Index(Color.FromArgb(red, green, blue));

            // Assert.
            Assert.Equal(expectedIndex, index);
        }

        [Fact]
        public void ReadKeyPollsTheConsoleWhileTheTokenCanBeCanceled()
        {
            // Setup.
            using var cancellation = new CancellationTokenSource();
            var polls = 0;
            var key = new ConsoleKeyInfo('y', ConsoleKey.Y, false, false, false);

            // Action.
            var readKey = ConsoleIoService.ReadKey(false, () => ++polls == 3, () => key, cancellation.Token);

            // Assert.
            Assert.Equal(key, readKey);
            Assert.Equal(3, polls);
        }

        // With no token to stop the wait, the read waits for the key itself; a redirected input has no keys to
        // wait for, and the read throws at once.
        [Theory]
        [InlineData(false, false)]
        [InlineData(true, true)]
        public void ReadKeyReadsWithoutPollingWithNoTokenOrOnARedirectedInput(bool isInputRedirected, bool canBeCanceled)
        {
            // Setup.
            using var cancellation = new CancellationTokenSource();
            var key = new ConsoleKeyInfo('y', ConsoleKey.Y, false, false, false);

            // Action.
            var readKey = ConsoleIoService.ReadKey(
                isInputRedirected,
                () => throw new InvalidOperationException("polled"),
                () => key,
                canBeCanceled ? cancellation.Token : CancellationToken.None);

            // Assert.
            Assert.Equal(key, readKey);
        }

        [Theory]
        [InlineData(false)] //canceled while waiting
        [InlineData(true)]  //already canceled, with a key waiting
        public void ReadKeyThrowsWhenTheTokenIsCanceled(bool isKeyAvailable)
        {
            // Setup.
            using var cancellation = new CancellationTokenSource();
            if (isKeyAvailable)
                cancellation.Cancel();
            else
                cancellation.CancelAfter(TimeSpan.FromMilliseconds(100));
            var isKeyRead = false;

            // Action and assert.
            Assert.Throws<OperationCanceledException>(() => ConsoleIoService.ReadKey(
                false,
                () => isKeyAvailable,
                () =>
                {
                    isKeyRead = true;
                    return default;
                },
                cancellation.Token));
            Assert.False(isKeyRead);
        }

        // The help is written in pieces, the colored ones included, each one starting a line in turn.
        [Fact]
        public async Task RunAsyncWritesTheHelpWithoutTheDefaultTimeStamp()
        {
            // Setup.
            var services = new ServiceCollection();
            services.AddCliHelper<ConsoleIoService>(ioServiceOptions: new IoServiceOptions { IsTimeStampAdded = true })
                .AddCommand<ToolCommand>();
            await using var serviceProvider = services.BuildServiceProvider();

            // Action.
            await serviceProvider.GetRequiredService<ToolCommand>().RunAsync(["--help"]);

            // Assert.
            Assert.Contains("A sample command line tool", output.ToString(), StringComparison.Ordinal);
            Assert.DoesNotMatch(TimeStampsRegex(), output.ToString());
        }

        [Fact]
        public void TimeStampedWritesStampAnOpenLineWhenAsked()
        {
            // Setup.
            var ioService = CreateIoService(new(), true, () => 80);
            ioService.Write("Waiting...");

            // Action.
            ioService.WriteLine(" done", true);

            // Assert.
            Assert.Equal("Waiting...[ts]  done" + Environment.NewLine, TimeStampsRegex().Replace(output.ToString(), "[ts] "));
        }

        // On a redirected output, so that a progress is a line.
        [Theory]
        [MemberData(nameof(TimeStampedWritesAndTheirStreams))]
        public void TimeStampedWritesStartWithTheUtcTimeStampWhenAsked(
            Action<ConsoleIoService, bool> write,
            string expectedOutput,
            string expectedError)
        {
            // Setup.
            var ioService = CreateIoService(new(), true, () => 80);
            var before = DateTime.UtcNow;

            // Action.
            write(ioService, true);

            // Assert.
            var isWrittenOnOutput = expectedOutput.Length > 0;
            var written = isWrittenOnOutput ? output.ToString() : error.ToString();
            var match = TimeStampRegex().Match(written);
            Assert.True(match.Success, written);
            Assert.Equal(isWrittenOnOutput ? expectedOutput : expectedError, written[match.Length..]);
            Assert.Equal("", isWrittenOnOutput ? error.ToString() : output.ToString());
            var timeStamp = DateTime.ParseExact(
                match.Groups["timeStamp"].Value,
                "yyyy-MM-dd HH:mm:ss.fff",
                CultureInfo.InvariantCulture,
                DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal);
            Assert.InRange(timeStamp, before.AddMilliseconds(-1), DateTime.UtcNow);
        }

        // With the time stamp added by default, which the writes refuse.
        [Theory]
        [MemberData(nameof(TimeStampedWritesAndTheirStreams))]
        public void TimeStampedWritesWriteTheValueAloneWithNoTimeStampAsked(
            Action<ConsoleIoService, bool> write,
            string expectedOutput,
            string expectedError)
        {
            // Setup.
            var ioService = CreateIoService(new() { IsTimeStampAdded = true }, true, () => 80);

            // Action.
            write(ioService, false);

            // Assert.
            Assert.Equal(expectedOutput, output.ToString());
            Assert.Equal(expectedError, error.ToString());
        }

        // The data share the standard output with a log stamping its lines: they start lines, and are never
        // stamped, while a line of data ends its line like a line of the log.
        [Fact]
        public void WriteDataMethodsNeverStartWithTheDefaultTimeStamp()
        {
            // Setup.
            var ioService = CreateIoService(new() { IsTimeStampAdded = true }, true, () => 80);

            // Action.
            ioService.WriteDataLine("first");
            ioService.WriteData("second", Color.Red);
            ioService.WriteDataLine();
            ioService.WriteData("third");
            ioService.WriteDataLine();
            ioService.WriteLine("log");

            // Assert.
            Assert.Equal(
                "first" + Environment.NewLine + "second" + Environment.NewLine + "third" + Environment.NewLine +
                "[ts] log" + Environment.NewLine,
                TimeStampsRegex().Replace(output.ToString(), "[ts] "));
        }

        [Fact]
        public void WriteInAColorClosesTheProgressLineOnATerminal()
        {
            // Setup.
            var ioService = CreateIoService(new(), false, () => 80);
            ioService.WriteProgress("50%");

            // Action.
            ioService.Write("data", Color.Red);

            // Assert.
            Assert.Equal("\r50%" + Environment.NewLine + "data", output.ToString());
        }

        [Theory]
        [MemberData(nameof(WritesAndTheirStreams))]
        public void WriteMethodsCloseTheProgressLineOnATerminal(
            Action<ConsoleIoService> write,
            string expectedOutput,
            string expectedError)
        {
            // Setup.
            var ioService = CreateIoService(new(), false, () => 80);
            ioService.WriteProgress("50%");

            // Action.
            write(ioService);
            ioService.WriteLine("end");

            // Assert.
            Assert.Equal(
                "\r50%" + Environment.NewLine + expectedOutput + "end" + Environment.NewLine,
                output.ToString());
            Assert.Equal(expectedError, error.ToString());
        }

        // With the standard output redirected, and the standard error on a terminal showing the colors of the depth.
        [Theory]
        [MemberData(nameof(LogOnStandardErrorColoredWrites))]
        public void WriteMethodsColorTheStandardErrorWithSequencesWithTheLogThere(
            string colorDepth,
            Action<ConsoleIoService> write,
            string expectedError)
        {
            // Setup.
            var ioService = new ConsoleIoService(
                new() { IsLogOnStandardError = true },
                true,
                false,
                ConsoleColorDepth.None,
                Enum.Parse<ConsoleColorDepth>(colorDepth),
                () => 80);

            // Action.
            write(ioService);

            // Assert.
            Assert.Equal("", output.ToString());
            Assert.Equal(expectedError, error.ToString());
        }

        // A log: a line continued by a later write, an error with the exception explaining it, an empty line.
        [Fact]
        public void WriteMethodsStampByDefaultOnlyTheLinesTheyStart()
        {
            // Setup.
            var ioService = CreateIoService(new() { IsTimeStampAdded = true }, true, () => 80);

            // Action.
            ioService.Write("Waiting...");
            ioService.WriteErrorLine("failure");
            ioService.WriteException(new InvalidOperationException("cause"));
            ioService.WriteLine(" done");
            ioService.WriteLine();
            ioService.WriteSuccessLine("uploaded");

            // Assert.
            Assert.Equal(
                "[ts] Waiting... done" + Environment.NewLine + Environment.NewLine + "[ts] uploaded" + Environment.NewLine,
                TimeStampsRegex().Replace(output.ToString(), "[ts] "));
            Assert.Equal(
                "[ts] failure" + Environment.NewLine + "InvalidOperationException: cause" + Environment.NewLine,
                TimeStampsRegex().Replace(error.ToString(), "[ts] "));
        }

        // On a redirected output, so that a progress is a line.
        [Theory]
        [MemberData(nameof(DefaultTimeStampedWritesAndTheirStreams))]
        public void WriteMethodsStartWithTheDefaultTimeStamp(
            Action<ConsoleIoService> write,
            string expectedOutput,
            string expectedError)
        {
            // Setup.
            var ioService = CreateIoService(new() { IsTimeStampAdded = true }, true, () => 80);

            // Action.
            write(ioService);

            // Assert.
            var isWrittenOnOutput = expectedOutput.Length > 0;
            var written = isWrittenOnOutput ? output.ToString() : error.ToString();
            var match = TimeStampRegex().Match(written);
            Assert.True(match.Success, written);
            Assert.Equal(isWrittenOnOutput ? expectedOutput : expectedError, written[match.Length..]);
            Assert.Equal("", isWrittenOnOutput ? error.ToString() : output.ToString());
        }

        [Theory]
        [MemberData(nameof(WritesAndTheirStreams))]
        public void WriteMethodsWriteOnTheirStandardStream(
            Action<ConsoleIoService> write,
            string expectedOutput,
            string expectedError)
        {
            // Setup.
            var ioService = new ConsoleIoService();

            // Action.
            write(ioService);

            // Assert.
            Assert.Equal(expectedOutput, output.ToString());
            Assert.Equal(expectedError, error.ToString());
        }

        // With the standard output on a terminal, and the standard error redirected, so that a progress is a line.
        [Theory]
        [MemberData(nameof(LogOnStandardErrorWritesAndTheirStreams))]
        public void WriteMethodsWriteTheLogOnTheStandardErrorWhenAsked(
            Action<ConsoleIoService> write,
            string expectedOutput,
            string expectedError)
        {
            // Setup.
            var ioService = new ConsoleIoService(
                new() { IsLogOnStandardError = true },
                false,
                true,
                ConsoleColorDepth.None,
                ConsoleColorDepth.None,
                () => throw new InvalidOperationException("width read"));

            // Action.
            write(ioService);

            // Assert.
            Assert.Equal(expectedOutput, output.ToString());
            Assert.Equal(expectedError, error.ToString());
        }

        [Fact]
        public void WriteProgressEndsTheLineLeftOpen()
        {
            // Setup.
            var ioService = CreateIoService(new(), false, () => 80);
            ioService.Write("Waiting...");

            // Action.
            ioService.WriteProgress("10%");

            // Assert.
            Assert.Equal("Waiting..." + Environment.NewLine + "\r10%", output.ToString());
        }

        [Fact]
        public void WriteProgressKeepsTheTimeStampOnItsLineOnATerminal()
        {
            // Setup.
            var ioService = CreateIoService(new(), false, () => 80);

            // Action.
            ioService.WriteProgress("data", true);

            // Assert.
            var written = output.ToString();
            Assert.StartsWith("\r", written, StringComparison.Ordinal);
            var match = TimeStampRegex().Match(written[1..]);
            Assert.True(match.Success, written);
            Assert.Equal("data", written[(1 + match.Length)..]);
        }

        [Theory]
        [MemberData(nameof(ProgressesAndTheirLine))]
        public void WriteProgressRewritesItsLineOnATerminal(int windowWidth, string[] progresses, string expectedOutput)
        {
            // Setup.
            var ioService = CreateIoService(new(), false, () => windowWidth);

            // Action.
            foreach (var progress in progresses)
                ioService.WriteProgress(progress);

            // Assert.
            Assert.Equal(expectedOutput, output.ToString());
        }

        // With the standard output redirected, and the standard error on a terminal: the progress ends the line
        // the log left open there, and the data end the progress line.
        [Fact]
        public void WriteProgressRewritesItsLineOnTheStandardErrorWithTheLogThere()
        {
            // Setup.
            var ioService = new ConsoleIoService(
                new() { IsLogOnStandardError = true },
                true,
                false,
                ConsoleColorDepth.None,
                ConsoleColorDepth.None,
                () => 80);
            ioService.Write("Waiting...");

            // Action.
            ioService.WriteProgress("10%");
            ioService.WriteProgress("100%");
            ioService.WriteData("data");

            // Assert.
            Assert.Equal("data", output.ToString());
            Assert.Equal("Waiting..." + Environment.NewLine + "\r10%\r100%" + Environment.NewLine, error.ToString());
        }

        [Fact]
        public void WriteProgressWritesALineOnARedirectedOutput()
        {
            // Setup.
            var ioService = CreateIoService(new(), true, () => throw new InvalidOperationException("width read"));

            // Action.
            ioService.WriteProgress("10%");
            ioService.WriteProgress("100%");
            ioService.WriteLine("end");

            // Assert.
            Assert.Equal(
                "10%" + Environment.NewLine + "100%" + Environment.NewLine + "end" + Environment.NewLine,
                output.ToString());
        }

        // Helpers.
        // An io service whose standard output and standard error are both on a terminal showing no color, or both
        // redirected.
        private static ConsoleIoService CreateIoService(IoServiceOptions options, bool isRedirected, Func<int> getWindowWidth) =>
            new(options, isRedirected, isRedirected, ConsoleColorDepth.None, ConsoleColorDepth.None, getWindowWidth);

        [GeneratedRegex(@"^\[(?<timeStamp>\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}\.\d{3})\] ")]
        private static partial Regex TimeStampRegex();

        [GeneratedRegex(@"\[\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}\.\d{3}\] ")]
        private static partial Regex TimeStampsRegex();
    }
}