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
        // Two tasks write in turn, each in its own execution context, which is what an async flow carries.
        [Fact]
        public void BeginPrefixFollowsTheExecutionContextThatBeganIt()
        {
            // Setup.
            var ioService = CreateIoService(new(), true, () => 80);
            var encodeTask = BeginTask(ioService, "encode #4").Context;
            var uploadTask = BeginTask(ioService, "upload #3").Context;

            // Action.
            RunIn(encodeTask, () => ioService.WriteLine("Encoding"));
            RunIn(uploadTask, () => ioService.WriteLine("Uploading"));
            RunIn(encodeTask, () =>
            {
                using (ioService.BeginPrefix("720p"))
                    ioService.WriteLine("Encoding a variant");
                ioService.WriteLine("Encoded");
            });
            ioService.WriteLine("Imported");

            // Assert.
            Assert.Equal(
                "[encode #4] Encoding" + Environment.NewLine +
                "[upload #3] Uploading" + Environment.NewLine +
                "[encode #4] [720p] Encoding a variant" + Environment.NewLine +
                "[encode #4] Encoded" + Environment.NewLine +
                "Imported" + Environment.NewLine,
                output.ToString());
        }

        // The tasks run at once, and their lines interleave as they come: each line keeps the prefix of its task,
        // also when the task awaits, and when it writes through a method it calls.
        [Fact]
        public async Task BeginPrefixFollowsTheFlowOfEachTask()
        {
            // Setup.
            var ioService = CreateIoService(new(), true, () => 80);

            // Action.
            await Task.WhenAll(Enumerable.Range(1, 4).Select(i => Task.Run(
                async () =>
                {
                    using var prefix = ioService.BeginPrefix($"task #{i}");
                    for (var line = 1; line <= 3; line++)
                    {
                        await Task.Yield();
                        WriteStep(ioService, i, line);
                    }
                })));
            ioService.WriteLine("Done");

            // Assert.
            var lines = output.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
            Assert.Equal(13, lines.Length);
            Assert.All(lines[..^1], l => Assert.Matches(@"^\[task #(\d)\] task \1 line \d$", l));
            Assert.Equal("Done", lines[^1]);
        }

        // On a redirected output, so that a progress is a line.
        [Fact]
        public void BeginPrefixPrefixesTheLinesOfTheTaskAfterTheTimeStamp()
        {
            // Setup.
            var ioService = CreateIoService(new() { IsTimeStampAdded = true }, true, () => 80);

            // Action.
            using (ioService.BeginPrefix("encode #4"))
            {
                ioService.Write("Waiting...");
                ioService.WriteLine(" done");
                ioService.WriteProgress("10%");
                ioService.WriteLine("final", false);
                ioService.WriteSuccessLine("Encoded");
                ioService.WriteLine();
                ioService.WriteErrorLine("failure");
                ioService.WriteException(new InvalidOperationException("cause"));
                ioService.WriteDataLine("data");
            }
            ioService.WriteLine("Imported");

            // Assert.
            Assert.Equal(
                "[ts] [encode #4] Waiting... done" + Environment.NewLine +
                "[ts] [encode #4] 10%" + Environment.NewLine +
                "[encode #4] final" + Environment.NewLine +
                "[ts] [encode #4] Encoded" + Environment.NewLine +
                Environment.NewLine +
                "data" + Environment.NewLine +
                "[ts] Imported" + Environment.NewLine,
                TimeStampsRegex().Replace(output.ToString(), "[ts] "));
            Assert.Equal(
                "[ts] [encode #4] failure" + Environment.NewLine +
                "[encode #4] InvalidOperationException: cause" + Environment.NewLine,
                TimeStampsRegex().Replace(error.ToString(), "[ts] "));
        }

        [Theory]
        [InlineData("")]
        [InlineData(" ")]
        [InlineData("encode\n#4")]
        public void BeginPrefixRefusesAPrefixNotOnASingleLine(string prefix)
        {
            // Setup.
            var ioService = CreateIoService(new(), true, () => 80);

            // Assert.
            Assert.Throws<ArgumentException>(() => ioService.BeginPrefix(prefix));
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
        [InlineData(0xB8, 0x70, 0x14, ConsoleColor.DarkYellow)]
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
        [InlineData(0xB8, 0x70, 0x14, 130)] //levels 175, 95, 0 of the cube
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

        [Theory]
        [InlineData(true, "xterm-256color", false, false, false)]  //redirected
        [InlineData(false, "xterm-256color", false, false, true)]
        [InlineData(false, "dumb", false, false, false)]
        [InlineData(false, null, false, false, false)]             //no terminal type out of Windows
        [InlineData(false, null, true, true, true)]                //a Windows console interpreting the sequences
        [InlineData(false, "xterm", true, false, false)]           //one not interpreting them
        public void IsVirtualTerminalNeedsATerminalInterpretingTheSequences(
            bool isRedirected,
            string? term,
            bool isWindows,
            bool isVirtualTerminalEnabled,
            bool expected)
        {
            // Action.
            var isVirtualTerminal = ConsoleIoService.IsVirtualTerminal(
                isRedirected,
                name => name == "TERM" ? term : null,
                isWindows,
                () => isVirtualTerminalEnabled);

            // Assert.
            Assert.Equal(expected, isVirtualTerminal);
        }

        // The text answering a question is not shown after the next one.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void ReadKeyAsksAQuestionAfterOneAnsweredWithALine(bool isAreaShown)
        {
            // Setup.
            var ioService = isAreaShown ?
                CreateAreaIoService(new(), () => 80) :
                CreateIoService(new(), false, () => 80);
            var keys = CreateKeys("My title\ry");
            ioService.ReadLine("Title?", false, () => false, keys.Dequeue, () => "input", CancellationToken.None);
            var screenWhileAsked = Array.Empty<string>();

            // Action.
            ioService.ReadKey(
                "Sure?",
                false,
                () => true,
                () =>
                {
                    screenWhileAsked = RenderScreen(output.ToString()).Rows;
                    return keys.Dequeue();
                },
                CancellationToken.None);

            // Assert.
            Assert.Equal(["Title? My title", "Sure? "], screenWhileAsked);
            Assert.Equal(["Title? My title", "Sure? y", ""], RenderScreen(output.ToString()).Rows);
        }

        // The first question waits for its answer while the second one is asked.
        [Fact]
        public async Task ReadKeyAsksAQuestionAfterTheOneWaitingForItsAnswer()
        {
            // Setup.
            var ioService = CreateIoService(new(), false, () => 80);
            using var firstAsked = new ManualResetEventSlim();
            using var firstAnswered = new ManualResetEventSlim();
            var firstQuestion = Task.Run(
                () => ioService.ReadKey(
                    "First?",
                    false,
                    () => true,
                    () =>
                    {
                        firstAsked.Set();
                        firstAnswered.Wait(TimeSpan.FromSeconds(10));
                        return new ConsoleKeyInfo('a', ConsoleKey.A, false, false, false);
                    },
                    CancellationToken.None));
            Assert.True(firstAsked.Wait(TimeSpan.FromSeconds(10)));

            // Action.
            var secondQuestion = Task.Run(
                () => ioService.ReadKey(
                    "Second?",
                    false,
                    () => true,
                    () => new ConsoleKeyInfo('b', ConsoleKey.B, false, false, false),
                    CancellationToken.None));
            await Task.Delay(300);
            var outputWhileFirstWaits = output.ToString();
            firstAnswered.Set();
            await Task.WhenAll(firstQuestion, secondQuestion);

            // Assert.
            Assert.Equal("First? ", outputWhileFirstWaits);
            Assert.Equal("First? a" + Environment.NewLine + "Second? b" + Environment.NewLine, output.ToString());
        }

        // The question is a line of the log, stamped and prefixed, and a key with no character to show, like
        // Enter, ends it as well.
        [Theory]
        [InlineData(false, 'y', ConsoleKey.Y, "y")]
        [InlineData(true, 'y', ConsoleKey.Y, "y")]
        [InlineData(false, '\r', ConsoleKey.Enter, "")]
        public void ReadKeyAsksTheQuestionOnALineEndedByTheAnswer(
            bool isLogOnStandardError,
            char keyChar,
            ConsoleKey consoleKey,
            string expectedAnswer)
        {
            // Setup.
            var ioService = CreateIoService(
                new() { IsLogOnStandardError = isLogOnStandardError, IsTimeStampAdded = true },
                false,
                () => 80);
            var key = new ConsoleKeyInfo(keyChar, consoleKey, false, false, false);

            // Action.
            ConsoleKeyInfo readKey;
            using (ioService.BeginPrefix("upload #3"))
                readKey = ioService.ReadKey("Confirm the purchase? [Y|n]", false, () => true, () => key, CancellationToken.None);

            // Assert.
            Assert.Equal(key, readKey);
            Assert.Equal(
                "[ts] [upload #3] Confirm the purchase? [Y|n] " + expectedAnswer + Environment.NewLine,
                TimeStampsRegex().Replace((isLogOnStandardError ? error : output).ToString(), "[ts] "));
            Assert.Equal("", (isLogOnStandardError ? output : error).ToString());
        }

        // The question is the last line of the area, the cursor after it, while the log of the other tasks goes on
        // above, and the progress of a task changes in its line. The answer takes the question to the log.
        [Fact]
        public void ReadKeyKeepsTheQuestionUnderTheTasksWhileTheLogGoesOn()
        {
            // Setup.
            var ioService = CreateAreaIoService(new(), () => 80);
            var askingTask = BeginTask(ioService, "upload #3").Context;
            var downloadTask = BeginTask(ioService, "download #5").Context;
            var encodeTask = BeginTask(ioService, "encode #4").Context;
            RunIn(downloadTask, () => ioService.WriteProgress("5%"));
            (string[] Rows, int CursorRow, int CursorColumn) screenWhileAsked = ([], 0, 0);

            // Action.
            RunIn(askingTask, () => ioService.ReadKey(
                "Confirm?",
                false,
                () => true,
                () =>
                {
                    RunIn(encodeTask, () => ioService.WriteLine("Encoding"));
                    RunIn(downloadTask, () => ioService.WriteProgress("6%"));
                    screenWhileAsked = RenderScreen(output.ToString());
                    return new ConsoleKeyInfo('y', ConsoleKey.Y, false, false, false);
                },
                CancellationToken.None));

            // Assert.
            Assert.Equal(["[encode #4] Encoding", "[download #5] 6%", "[upload #3] Confirm? "], screenWhileAsked.Rows);
            Assert.Equal((2, "[upload #3] Confirm? ".Length), (screenWhileAsked.CursorRow, screenWhileAsked.CursorColumn));
            Assert.Equal(
                ["[encode #4] Encoding", "[upload #3] Confirm? y", "[download #5] 6%"],
                RenderScreen(output.ToString()).Rows);
        }

        [Fact]
        public void ReadKeyLeavesTheQuestionInTheLogWhenCanceled()
        {
            // Setup.
            var ioService = CreateAreaIoService(new(), () => 80);
            using var cancellation = new CancellationTokenSource();

            // Action.
            Assert.Throws<OperationCanceledException>(() => ioService.ReadKey(
                "Confirm?",
                false,
                () =>
                {
                    cancellation.Cancel();
                    return false;
                },
                () => throw new InvalidOperationException("read"),
                cancellation.Token));

            // Assert.
            Assert.Equal(["Confirm? ", ""], RenderScreen(output.ToString()).Rows);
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

        // With the log redirected, from a terminal and from a redirected input: the question is a line of the log,
        // stamped and prefixed, and an input that has ended gives no answer to show.
        [Theory]
        [InlineData(false, false, "My title")]
        [InlineData(true, false, "My title")]
        [InlineData(false, true, "My title")]
        [InlineData(false, true, null)]
        public void ReadLineAsksTheQuestionOnALineEndedByTheAnswer(
            bool isLogOnStandardError,
            bool isInputRedirected,
            string? answer)
        {
            // Setup.
            var ioService = CreateIoService(
                new() { IsLogOnStandardError = isLogOnStandardError, IsTimeStampAdded = true },
                true,
                () => throw new InvalidOperationException("width read"));
            var keys = CreateKeys(answer + "\r");

            // Action.
            string? line;
            using (ioService.BeginPrefix("video #3"))
                line = ioService.ReadLine("Title?", isInputRedirected, () => false, keys.Dequeue, () => answer, CancellationToken.None);

            // Assert.
            Assert.Equal(answer, line);
            Assert.Equal(
                "[ts] [video #3] Title? " + answer + Environment.NewLine,
                TimeStampsRegex().Replace((isLogOnStandardError ? error : output).ToString(), "[ts] "));
            Assert.Equal("", (isLogOnStandardError ? output : error).ToString());
        }

        // The read of a redirected input can't be stopped: the line it ends with is not lost.
        [Fact]
        public void ReadLineGivesTheLineACanceledQuestionWaitedForToTheNextOne()
        {
            // Setup.
            var ioService = CreateIoService(new(), true, () => 80);
            using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
            using var lineWritten = new ManualResetEventSlim();
            var inputLines = new Queue<string?>(["first", "second"]);
            string? ReadLine(CancellationToken cancellationToken) => ioService.ReadLine(
                "Title?",
                true,
                () => throw new InvalidOperationException("polled"),
                () => throw new InvalidOperationException("key read"),
                () =>
                {
                    lineWritten.Wait(TimeSpan.FromSeconds(10));
                    return inputLines.Dequeue();
                },
                cancellationToken);

            // Action.
            Assert.Throws<OperationCanceledException>(() => ReadLine(cancellation.Token));
            var isLineWrittenWhenCanceled = lineWritten.IsSet;
            lineWritten.Set();
            var lines = (ReadLine(CancellationToken.None), ReadLine(CancellationToken.None));

            // Assert.
            Assert.False(isLineWrittenWhenCanceled);
            Assert.Equal(("first", "second"), lines);
        }

        // The text typed after the question goes on being edited, the cursor where the user moved it, while the log
        // of the other tasks goes on above.
        [Fact]
        public void ReadLineKeepsTheTextUnderTheTasksWhileTheLogGoesOn()
        {
            // Setup.
            var ioService = CreateAreaIoService(new(), () => 80);
            var askingTask = BeginTask(ioService, "video #3").Context;
            var encodeTask = BeginTask(ioService, "encode #4").Context;
            RunIn(encodeTask, () => ioService.WriteProgress("10%"));
            var keys = CreateKeys("ac", ConsoleKey.LeftArrow, "b\r");
            (string[] Rows, int CursorRow, int CursorColumn) screenWhileEdited = ([], 0, 0);
            string? line = null;

            // Action.
            RunIn(askingTask, () => line = ioService.ReadLine(
                "Title?",
                false,
                () => false,
                () =>
                {
                    if (keys.Count == 2)
                    {
                        RunIn(encodeTask, () => ioService.WriteLine("Encoded"));
                        screenWhileEdited = RenderScreen(output.ToString());
                    }
                    return keys.Dequeue();
                },
                () => throw new InvalidOperationException("input read"),
                CancellationToken.None));

            // Assert.
            Assert.Equal("abc", line);
            Assert.Equal(["[encode #4] 10%", "[encode #4] Encoded", "[video #3] Title? ac"], screenWhileEdited.Rows);
            Assert.Equal((2, "[video #3] Title? a".Length), (screenWhileEdited.CursorRow, screenWhileEdited.CursorColumn));
            Assert.Equal(
                ["[encode #4] 10%", "[encode #4] Encoded", "[video #3] Title? abc", ""],
                RenderScreen(output.ToString()).Rows);
        }

        [Theory]
        [InlineData("\u0004", null)]
        [InlineData("ab\u0004", "ab")]
        public void ReadLineReturnsNullWhenTheInputEndsWithNoText(string typedKeys, string? expectedLine)
        {
            // Setup.
            var ioService = CreateAreaIoService(new(), () => 80);
            var keys = CreateKeys(typedKeys);

            // Action.
            var line = ioService.ReadLine("Title?", false, () => false, keys.Dequeue, () => "input", CancellationToken.None);

            // Assert.
            Assert.Equal(expectedLine, line);
            Assert.Equal(["Title? " + expectedLine, ""], RenderScreen(output.ToString()).Rows);
        }

        // On a terminal with no area, the question starts a line, which the text typed rewrites. The line of
        // another task ends it, and the next key draws it again, under the line that task left open.
        [Fact]
        public void ReadLineRewritesTheTextOnATerminalWithNoArea()
        {
            // Setup.
            var ioService = CreateIoService(new(), false, () => 80);
            var encodeTask = BeginTask(ioService, "encode #4").Context;
            ioService.Write("Waiting...");
            var keys = CreateKeys("abc", ConsoleKey.Backspace, ConsoleKey.LeftArrow, "d", ConsoleKey.Backspace, "\r");
            var screensBeforeKeys = new List<(string[] Rows, int CursorRow, int CursorColumn)>();

            // Action.
            var line = ioService.ReadLine(
                "Title?",
                false,
                () => false,
                () =>
                {
                    screensBeforeKeys.Add(RenderScreen(output.ToString()));
                    if (keys.Count == 3)
                        RunIn(encodeTask, () => ioService.Write("Encoding..."));
                    return keys.Dequeue();
                },
                () => throw new InvalidOperationException("input read"),
                CancellationToken.None);

            // Assert.
            Assert.Equal("ab", line);
            Assert.Equal(["Waiting...", "Title? "], screensBeforeKeys[0].Rows);
            Assert.Equal(["Waiting...", "Title? ab "], screensBeforeKeys[5].Rows); //a space covers the character removed
            Assert.Equal((1, "Title? a".Length), (screensBeforeKeys[5].CursorRow, screensBeforeKeys[5].CursorColumn));
            Assert.Equal(
                ["Waiting...", "Title? ab ", "[encode #4] Encoding...", "Title? ab ", ""],
                RenderScreen(output.ToString()).Rows);
        }

        // A terminal of 12 columns shows 11 of them up to the cursor, not starting in the middle of an emoji, and
        // the log takes the whole line.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void ReadLineScrollsATextLongerThanTheTerminal(bool isAreaShown)
        {
            // Setup.
            var ioService = isAreaShown ?
                CreateAreaIoService(new(), () => 12) :
                CreateIoService(new(), false, () => 12);
            var keys = CreateKeys("\ud83d\ude000123456789", ConsoleKey.Home, "\r");
            var screensBeforeKeys = new List<(string[] Rows, int CursorRow, int CursorColumn)>();

            // Action.
            ioService.ReadLine(
                "Title?",
                false,
                () => false,
                () =>
                {
                    screensBeforeKeys.Add(RenderScreen(output.ToString()));
                    return keys.Dequeue();
                },
                () => throw new InvalidOperationException("input read"),
                CancellationToken.None);

            // Assert.
            Assert.Equal("0123456789", screensBeforeKeys[^2].Rows[0].TrimEnd());
            Assert.Equal(10, screensBeforeKeys[^2].CursorColumn);
            Assert.Equal(["Title? \ud83d\ude0001"], screensBeforeKeys[^1].Rows);
            Assert.Equal("Title? ".Length, screensBeforeKeys[^1].CursorColumn);
            Assert.Equal(["Title? \ud83d\ude000123456789", ""], RenderScreen(output.ToString()).Rows);
        }

        // The keys already waiting are read together, up to the end of the line, and the next ones are left for the
        // next question.
        [Fact]
        public void ReadLineShowsAPastedTextAtOnce()
        {
            // Setup.
            var ioService = CreateIoService(new(), false, () => 80);
            var keys = CreateKeys("a\tb\rcd");

            // Action.
            var line = ioService.ReadLine("Title?", false, () => keys.Count > 0, keys.Dequeue, () => "input", CancellationToken.None);

            // Assert.
            Assert.Equal("a\tb", line);
            Assert.Equal(2, keys.Count);
            Assert.Equal("Title? a b" + Environment.NewLine, output.ToString());
        }

        // The question stays in the log with no answer, the text typed so far left out.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void ReadLineThrowsWhenTheTokenIsCanceledWhileTheTextIsTyped(bool isAreaShown)
        {
            // Setup.
            var ioService = isAreaShown ?
                CreateAreaIoService(new(), () => 80) :
                CreateIoService(new(), false, () => 80);
            using var cancellation = new CancellationTokenSource();
            var keys = CreateKeys("ab");
            var screenWhenCanceled = Array.Empty<string>();
            var polls = 0;

            // Action.
            //a key is there every other poll, so each one is shown before the next
            Assert.Throws<OperationCanceledException>(() => ioService.ReadLine(
                "Title?",
                false,
                () =>
                {
                    if (keys.Count > 0)
                        return polls++ % 2 == 0;
                    if (polls++ == 4)
                    {
                        screenWhenCanceled = RenderScreen(output.ToString()).Rows;
                        cancellation.Cancel();
                    }
                    return false;
                },
                keys.Dequeue,
                () => throw new InvalidOperationException("input read"),
                cancellation.Token));

            // Assert.
            Assert.Equal(["Title? ab"], screenWhenCanceled);
            Assert.Equal(["Title?", ""], RenderScreen(output.ToString()).Rows.Select(r => r.TrimEnd()));
        }

        [Fact]
        public async Task RunAsyncWritesTheHelpWithoutTheDefaultTimeStamp()
        {
            // Setup.
            var services = new ServiceCollection();
            services.AddCliHelper(new ConsoleIoService(new IoServiceOptions { IsTimeStampAdded = true }))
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

        // The data go on the standard output, and the log with its area on the standard error of the same terminal.
        [Fact]
        public void WriteDataLineClearsTheAreaOnItsTerminal()
        {
            // Setup.
            Console.SetError(output);
            var ioService = CreateAreaIoService(new() { IsLogOnStandardError = true }, () => 80);
            var encodeTask = BeginTask(ioService, "encode #4").Context;
            RunIn(encodeTask, () => ioService.WriteProgress("10%"));

            // Action.
            ioService.WriteDataLine("{\"video\":1}");

            // Assert.
            Assert.Equal(["{\"video\":1}", "[encode #4] 10%"], RenderScreen(output.ToString()).Rows);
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
                false,
                () => 80,
                () => 24);

            // Action.
            write(ioService);

            // Assert.
            Assert.Equal("", output.ToString());
            Assert.Equal(expectedError, error.ToString());
        }

        // The lines a value ends go in the log, and what follows the last of them is the line of the task in the area.
        [Fact]
        public void WriteMethodsKeepInTheAreaTheLastLineOfAValue()
        {
            // Setup.
            var ioService = CreateAreaIoService(new(), () => 80);
            var uploadTask = BeginTask(ioService, "upload #3").Context;
            var downloadTask = BeginTask(ioService, "download #5").Context;
            RunIn(downloadTask, () => ioService.WriteProgress("5%"));

            // Action.
            RunIn(uploadTask, () => ioService.Write("Batch found\nChunks created\nUploading..."));

            // Assert.
            Assert.Equal(
                ["[upload #3] Batch found", "Chunks created", "[download #5] 5%", "Uploading..."],
                RenderScreen(output.ToString()).Rows);
        }

        // A line a task leaves open is its line of the area, while the lines of the other tasks go in the log, and
        // goes in the log whole when the task ends it.
        [Fact]
        public void WriteMethodsShowInTheAreaTheLineATaskLeftOpen()
        {
            // Setup.
            var ioService = CreateAreaIoService(new(), () => 80);
            var uploadTask = BeginTask(ioService, "upload #3").Context;
            var downloadTask = BeginTask(ioService, "download #5").Context;
            var encodeTask = BeginTask(ioService, "encode #4").Context;
            RunIn(downloadTask, () => ioService.WriteProgress("5%"));

            // Action.
            RunIn(uploadTask, () => ioService.Write("Waiting for the postage batch..."));
            var screenWhileWaiting = RenderScreen(output.ToString()).Rows;
            RunIn(encodeTask, () => ioService.WriteLine("Encoding"));
            RunIn(uploadTask, () => ioService.WriteLine(" done"));

            // Assert.
            Assert.Equal(["[download #5] 5%", "[upload #3] Waiting for the postage batch..."], screenWhileWaiting);
            Assert.Equal(
                ["[encode #4] Encoding", "[upload #3] Waiting for the postage batch... done", "[download #5] 5%"],
                RenderScreen(output.ToString()).Rows);
        }

        // A log: a line continued by a later write, an error with the exception explaining it, an empty line, a
        // value ending its line by itself.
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
            ioService.Write("pinned\n");
            ioService.Write("imported");

            // Assert.
            Assert.Equal(
                "[ts] Waiting... done" + Environment.NewLine + Environment.NewLine + "[ts] uploaded" + Environment.NewLine +
                "[ts] pinned\n[ts] imported",
                TimeStampsRegex().Replace(output.ToString(), "[ts] "));
            Assert.Equal(
                "[ts] failure" + Environment.NewLine + "InvalidOperationException: cause" + Environment.NewLine,
                TimeStampsRegex().Replace(error.ToString(), "[ts] "));
        }

        // A task leaves its line open, another one writes a line, and the first one continues its own.
        [Fact]
        public void WriteMethodsStartALineOfTheirOwnAfterTheLineOfAnotherTask()
        {
            // Setup.
            var ioService = CreateIoService(new() { IsTimeStampAdded = true }, true, () => 80);
            var uploadTask = BeginTask(ioService, "upload #3").Context;
            var encodeTask = BeginTask(ioService, "encode #4").Context;

            // Action.
            RunIn(uploadTask, () => ioService.Write("Waiting for the postage batch..."));
            RunIn(encodeTask, () => ioService.WriteLine("Encoding"));
            RunIn(uploadTask, () => ioService.WriteLine(" done"));
            RunIn(uploadTask, () => ioService.Write("Uploading..."));
            ioService.WriteLine("Imported");

            // Assert.
            Assert.Equal(
                "[ts] [upload #3] Waiting for the postage batch..." + Environment.NewLine +
                "[ts] [encode #4] Encoding" + Environment.NewLine +
                "[ts] [upload #3]  done" + Environment.NewLine +
                "[ts] [upload #3] Uploading..." + Environment.NewLine +
                "[ts] Imported" + Environment.NewLine,
                TimeStampsRegex().Replace(output.ToString(), "[ts] "));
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

        // With no task in the area, a program writes as it does with no area, a line left open included, and its
        // single progress takes a line, left in the log by its next write.
        [Fact]
        public void WriteMethodsWriteDirectlyWithNoTaskInTheArea()
        {
            // Setup.
            var ioService = CreateAreaIoService(new(), () => 80);

            // Action.
            ioService.Write("Waiting...");
            ioService.WriteLine(" done");
            var outputBeforeProgress = output.ToString();
            ioService.WriteProgress("10%");
            ioService.WriteProgress("100%");
            ioService.WriteLine("Uploaded");

            // Assert.
            Assert.Equal("Waiting... done" + Environment.NewLine, outputBeforeProgress);
            Assert.Equal(["Waiting... done", "100%", "Uploaded", ""], RenderScreen(output.ToString()).Rows);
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
                false,
                () => throw new InvalidOperationException("width read"),
                () => 24);

            // Action.
            write(ioService);

            // Assert.
            Assert.Equal(expectedOutput, output.ToString());
            Assert.Equal(expectedError, error.ToString());
        }

        // A terminal narrowed after the area was drawn wraps its lines: clearing the area goes up every row they
        // take now.
        [Fact]
        public void WriteProgressClearsTheAreaWrappedByANarrowerTerminal()
        {
            // Setup.
            var windowWidth = 80;
            var ioService = CreateAreaIoService(new(), () => windowWidth);
            var downloadTask = BeginTask(ioService, "download #5").Context;
            var encodeTask = BeginTask(ioService, "encode #4").Context;
            RunIn(downloadTask, () => ioService.WriteProgress(new string('d', 40)));
            RunIn(encodeTask, () => ioService.WriteProgress(new string('e', 40)));
            var written = output.ToString().Length;
            windowWidth = 30;

            // Action.
            ioService.WriteLine("Imported");

            // Assert.
            //each line of the area, 16 and 40 columns, wraps on 2 rows of 30
            Assert.StartsWith("\r\u001b[3A\u001b[J", output.ToString()[written..], StringComparison.Ordinal);
        }

        // A line of the area is cut to the width of the terminal, less its last column, its color included.
        [Fact]
        public void WriteProgressCutsTheAreaToTheWidthOfTheTerminal()
        {
            // Setup.
            var ioService = new ConsoleIoService(
                new() { IsLogOnStandardError = true },
                false,
                false,
                ConsoleColorDepth.None,
                ConsoleColorDepth.Palette16,
                true,
                () => 12,
                () => 24);
            var downloadTask = BeginTask(ioService, "dl").Context;
            var uploadTask = BeginTask(ioService, "up").Context;

            // Action.
            RunIn(downloadTask, () => ioService.WriteProgress("0123456789"));
            RunIn(uploadTask, () => ioService.WriteError("0123456789"));

            // Assert.
            Assert.Equal(["[dl] 012345", "[up] 012345"], RenderScreen(error.ToString()).Rows);
            Assert.EndsWith("\u001b[31m[up] 012345\u001b[39m", error.ToString(), StringComparison.Ordinal);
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

        // The progress of each task takes its line of the area, and the next write of the task closes it, leaving
        // the last progress in the log, as the end of its prefix does.
        [Fact]
        public void WriteProgressKeepsALineOfTheAreaForEachTask()
        {
            // Setup.
            var ioService = CreateAreaIoService(new(), () => 80);
            var downloadTask = BeginTask(ioService, "download #5");
            var encodeTask = BeginTask(ioService, "encode #4").Context;

            // Action.
            RunIn(encodeTask, () => ioService.WriteProgress("10%"));
            RunIn(downloadTask.Context, () => ioService.WriteProgress("5%"));
            RunIn(encodeTask, () => ioService.WriteProgress("20%"));
            var screenWhileRunning = RenderScreen(output.ToString()).Rows;
            RunIn(encodeTask, () => ioService.WriteSuccessLine("Encoded"));
            downloadTask.Prefix.Dispose();
            ioService.WriteLine("Imported");

            // Assert.
            Assert.Equal(["[encode #4] 20%", "[download #5] 5%"], screenWhileRunning);
            Assert.Equal(
                ["[encode #4] 20%", "[encode #4] Encoded", "[download #5] 5%", "Imported", ""],
                RenderScreen(output.ToString()).Rows);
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
                false,
                () => 80,
                () => 24);
            ioService.Write("Waiting...");

            // Action.
            ioService.WriteProgress("10%");
            ioService.WriteProgress("100%");
            ioService.WriteData("data");

            // Assert.
            Assert.Equal("data", output.ToString());
            Assert.Equal("Waiting..." + Environment.NewLine + "\r10%\r100%" + Environment.NewLine, error.ToString());
        }

        // A terminal of 4 rows leaves 3 to the area, one of them telling how many tasks it leaves out.
        [Fact]
        public void WriteProgressShowsTheTasksThatFitTheTerminal()
        {
            // Setup.
            var ioService = CreateAreaIoService(new(), () => 80, 4);
            var tasks = Enumerable.Range(1, 5).Select(i => BeginTask(ioService, $"task #{i}").Context).ToArray();

            // Action.
            foreach (var task in tasks)
                RunIn(task, () => ioService.WriteProgress("1%"));

            // Assert.
            Assert.Equal(["[task #1] 1%", "[task #2] 1%", "...and 3 more"], RenderScreen(output.ToString()).Rows);
        }

        // A task left its line open with the area empty, and another one begins the area: the area starts on a row
        // of its own, and the first task continues on a new line.
        [Fact]
        public void WriteProgressStartsTheAreaUnderALineLeftOpen()
        {
            // Setup.
            var ioService = CreateAreaIoService(new(), () => 80);
            var uploadTask = BeginTask(ioService, "upload #3").Context;
            var downloadTask = BeginTask(ioService, "download #5").Context;
            RunIn(uploadTask, () => ioService.Write("Waiting..."));

            // Action.
            RunIn(downloadTask, () => ioService.WriteProgress("5%"));
            RunIn(uploadTask, () => ioService.WriteLine("done"));

            // Assert.
            Assert.Equal(["[upload #3] Waiting...", "[upload #3] done", "[download #5] 5%"], RenderScreen(output.ToString()).Rows);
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
        // A task beginning its prefix: the execution context its async flow carries, and the prefix to end. The
        // flow of the test is left as it was.
        private static (ExecutionContext Context, IDisposable Prefix) BeginTask(ConsoleIoService ioService, string prefix)
        {
            ExecutionContext? context = null;
            IDisposable? prefixScope = null;
            ExecutionContext.Run(
                ExecutionContext.Capture()!,
                _ =>
                {
                    prefixScope = ioService.BeginPrefix(prefix);
                    context = ExecutionContext.Capture();
                },
                null);
            return (context!, prefixScope!);
        }

        // An io service whose stream of the log is a terminal interpreting the virtual terminal sequences, so with
        // the area, and with its other stream on the same terminal.
        private static ConsoleIoService CreateAreaIoService(IoServiceOptions options, Func<int> getWindowWidth, int windowHeight = 24) =>
            new(options, false, false, ConsoleColorDepth.None, ConsoleColorDepth.None, true, getWindowWidth, () => windowHeight);

        // An io service whose standard output and standard error are both on a terminal showing no color, or both
        // redirected.
        private static ConsoleIoService CreateIoService(IoServiceOptions options, bool isRedirected, Func<int> getWindowWidth) =>
            new(options, isRedirected, isRedirected, ConsoleColorDepth.None, ConsoleColorDepth.None, false, getWindowWidth, () => 24);

        // The keys typing some texts, between the ones editing them.
        private static Queue<ConsoleKeyInfo> CreateKeys(params object[] textsAndKeys) =>
            new(textsAndKeys.SelectMany(t => t is string text ?
                text.Select(c => new ConsoleKeyInfo(c, c == '\r' ? ConsoleKey.Enter : ConsoleKey.None, false, false, false)) :
                [new ConsoleKeyInfo('\0', (ConsoleKey)t, false, false, false)]));

        // The rows a terminal shows for what it was written, and where its cursor is: the line feed returns the
        // carriage, as a terminal does by default, and the colors are ignored.
        private static (string[] Rows, int CursorRow, int CursorColumn) RenderScreen(string written)
        {
            var rows = new List<System.Text.StringBuilder> { new() };
            var row = 0;
            var column = 0;
            for (var i = 0; i < written.Length; i++)
            {
                if (written[i] == '\u001b' && written[i + 1] == '[')
                {
                    var end = i + 2;
                    while (written[end] is < '@' or > '~')
                        end++;
                    var parameter = written[(i + 2)..end];
                    if (written[end] == 'A')
                        row -= parameter.Length == 0 ? 1 : int.Parse(parameter, CultureInfo.InvariantCulture);
                    else if (written[end] == 'J')
                    {
                        rows[row].Length = Math.Min(rows[row].Length, column);
                        rows.RemoveRange(row + 1, rows.Count - row - 1);
                    }
                    i = end;
                    continue;
                }

                switch (written[i])
                {
                    case '\r':
                        column = 0;
                        break;
                    case '\n':
                        row++;
                        column = 0;
                        if (row == rows.Count)
                            rows.Add(new());
                        break;
                    default:
                        if (rows[row].Length < column)
                            rows[row].Append(' ', column - rows[row].Length);
                        if (column < rows[row].Length)
                            rows[row][column] = written[i];
                        else
                            rows[row].Append(written[i]);
                        column++;
                        break;
                }
            }

            var shownRows = rows.Select(r => r.ToString()).ToList();
            while (shownRows.Count > row + 1 && shownRows[^1].Length == 0)
                shownRows.RemoveAt(shownRows.Count - 1);
            return ([.. shownRows], row, column);
        }

        private static void RunIn(ExecutionContext context, Action action) =>
            ExecutionContext.Run(context, _ => action(), null);

        [GeneratedRegex(@"^\[(?<timeStamp>\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}\.\d{3})\] ")]
        private static partial Regex TimeStampRegex();

        [GeneratedRegex(@"\[\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}\.\d{3}\] ")]
        private static partial Regex TimeStampsRegex();

        private static void WriteStep(IIoService ioService, int task, int line) =>
            ioService.WriteLine($"task {task} line {line}");
    }
}