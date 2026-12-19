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

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Etherna.CliHelper.Services
{
    /// <summary>
    /// The <see cref="IIoService"/> on the system console. The log is written to the standard output, and the
    /// errors to the standard error, so a redirected or piped output carries no error. With
    /// <see cref="IoServiceOptions.IsLogOnStandardError"/> the log is written to the standard error too, leaving
    /// the standard output to the data of the program, like the help: the data are always written to the standard
    /// output.
    /// The errors are in dark red on a terminal, while the standard output is not redirected: the console sets its
    /// colors through it. With the log on the standard error, the colors of the log and of the errors are written
    /// there, as sequences, and follow the standard error.
    /// A colored value is written in its exact color where the terminal declares it can (<c>COLORTERM</c> set to
    /// <c>truecolor</c> or <c>24bit</c>, or a Windows console interpreting the virtual terminal sequences), in the
    /// nearest of the 256 colors where <c>TERM</c> names them, and in the nearest <see cref="ConsoleColor"/>
    /// elsewhere. It is written in no color on a redirected stream, and when <c>NO_COLOR</c> is set or
    /// <c>TERM</c> is <c>dumb</c>; on the standard error, neither on a Windows console not interpreting the virtual
    /// terminal sequences.
    /// The answer to a question is read waiting for the token it is given, which <see cref="Console.ReadKey()"/> and
    /// <see cref="Console.ReadLine()"/> take none of: the keys are awaited polling the console, and a line of text
    /// is edited here as they come.
    /// The successes are in dark green, as the errors are in dark red, and an exception is written on the
    /// standard error, uncolored. The state of the lines and the lock serializing the writes are of the instance:
    /// the program creates a single one, and gives it to <see cref="ServiceCollectionExtensions.AddCliHelper"/> for
    /// the commands and the services.
    /// A write that doesn't say whether it starts with the time stamp follows
    /// <see cref="IoServiceOptions.IsTimeStampAdded"/>, stamping a value that starts a line of its stream, the
    /// standard output or the standard error, and not one continuing the line an earlier write on that stream left
    /// open. A progress is a line of its own: it ends the line an earlier write left open.
    /// The prefix of a task follows the async flow that began it: see <see cref="BeginPrefix(string)"/>. A line
    /// another task left open is ended before a write of a task starts its own, and the task continuing it later
    /// starts a new line, with its prefix.
    /// While the stream of the log is a terminal interpreting the virtual terminal sequences, an area is kept at its
    /// bottom, under the log that scrolls: a line for each task writing a progress, or leaving a line open, and the
    /// question waiting for its answer, last. A write of the log clears the area, writes its lines above it, and
    /// draws the area again, so the log of the other tasks goes on while a question waits. The progress of a task is
    /// its line of the area, which the next write of the task closes, leaving the last progress in the log; a line a
    /// task leaves open stays in the area until the task ends it, and goes in the log whole. The area is cut to the
    /// width of the terminal, and to its height less a row, telling how many lines it leaves out. Elsewhere there is
    /// no area: on a terminal a progress rewrites a single line in place, cut to the width of the terminal, and the
    /// next write of any kind closes the line, leaving the last progress on it; on a redirected stream each
    /// progress is a line, so a log keeps them all.
    /// </summary>
    public class ConsoleIoService : IIoService
    {
        // Internal classes.
        /// <summary>
        /// A line of the area: the progress of a task, or the line it left open.
        /// </summary>
        private sealed class AreaLine(PrefixScope? scope)
        {
            public bool IsProgress { get; set; }
            public PrefixScope? Scope { get; } = scope;
            public string Text { get; set; } = "";
        }

        /// <summary>
        /// The prefix of the lines a task writes, from its beginning to its disposal. A prefix begun inside the
        /// scope of another one follows it.
        /// </summary>
        private sealed class PrefixScope(ConsoleIoService ioService, PrefixScope? parent, string prefix)
            : IDisposable
        {
            public PrefixScope? Parent { get; } = parent;
            public string Text { get; } = $"{parent?.Text}[{prefix}] ";

            public void Dispose() => ioService.EndPrefix(this);
        }

        // Consts.
        // .NET sets the console colors writing on the standard output, and only while it isn't redirected: with
        // the output redirected, the errors still reach the terminal through the standard error, uncolored. With
        // the log on the standard error, its colors are written there as sequences instead.
        private const ConsoleColor ErrorForegroundColor = ConsoleColor.DarkRed;
        private const ConsoleColor SuccessForegroundColor = ConsoleColor.DarkGreen;

        // Fields.
        private readonly List<AreaLine> areaLines = []; //the lines of the tasks in the area, in the order they came
        private string? askedQuestion; //the question waiting for its answer, the last line of the area
        private (string Text, int CursorIndex) askedQuestionText = ("", 0); //the text typed so far after the question, and the cursor in it

        // The codes of the sequences setting the foreground to a ConsoleColor, by its value: the ones .NET writes
        // on a terminal of 256 colors, 30 to 37 for the dark colors and 90 to 97 for the bright ones.
        private static readonly int[] consoleColorCodes = [30, 34, 32, 36, 31, 35, 33, 37, 90, 94, 92, 96, 91, 95, 93, 97];

        // The colors of the Windows console, its Campbell scheme, by ConsoleColor value: the 16 colors serve
        // mostly a Windows console not interpreting the virtual terminal sequences.
        private static readonly Color[] consoleColorValues =
        [
            Color.FromArgb(0x0C, 0x0C, 0x0C), //Black
            Color.FromArgb(0x00, 0x37, 0xDA), //DarkBlue
            Color.FromArgb(0x13, 0xA1, 0x0E), //DarkGreen
            Color.FromArgb(0x3A, 0x96, 0xDD), //DarkCyan
            Color.FromArgb(0xC5, 0x0F, 0x1F), //DarkRed
            Color.FromArgb(0x88, 0x17, 0x98), //DarkMagenta
            Color.FromArgb(0xC1, 0x9C, 0x00), //DarkYellow
            Color.FromArgb(0xCC, 0xCC, 0xCC), //Gray
            Color.FromArgb(0x76, 0x76, 0x76), //DarkGray
            Color.FromArgb(0x3B, 0x78, 0xFF), //Blue
            Color.FromArgb(0x16, 0xC6, 0x0C), //Green
            Color.FromArgb(0x61, 0xD6, 0xD6), //Cyan
            Color.FromArgb(0xE7, 0x48, 0x56), //Red
            Color.FromArgb(0xB4, 0x00, 0x9E), //Magenta
            Color.FromArgb(0xF9, 0xF1, 0xA5), //Yellow
            Color.FromArgb(0xF2, 0xF2, 0xF2)  //White
        ];

        private readonly AsyncLocal<PrefixScope?> currentPrefixScope = new();
        private readonly List<int> drawnAreaLengths = []; //the columns of each line of the area drawn, none when it isn't
        private int drawnAreaWidth; //the width of the terminal when the area was drawn
        private int drawnQuestionLength; //the length of the question drawn again with its text on a terminal with no area, 0 when it isn't
        private readonly ConsoleColorDepth errorColorDepth;
        private PrefixScope? errorLineScope; //the prefix scope of the write that left open the line of the standard error
        private readonly Func<int> getWindowHeight;
        private readonly Func<int> getWindowWidth;
        private readonly bool isAreaShown; //whether the stream of the log is a terminal keeping the area
        private bool isErrorLineOpen; //whether the last write on the standard error left its line open, a progress apart
        private readonly bool isErrorRedirected;
        private readonly bool isLogRedirected;
        private bool isOutputLineOpen; //whether the last write on the standard output left its line open, a progress apart
        private readonly bool isOutputRedirected;
        private bool isQuestionAsked; //whether a question waits for its answer
        private static readonly TimeSpan keyPollInterval = TimeSpan.FromMilliseconds(50);
        private readonly IoServiceOptions options;
        private readonly ConsoleColorDepth outputColorDepth;
        private PrefixScope? outputLineScope; //the prefix scope of the write that left open the line of the standard output
        private Task<string?>? pendingInputLine; //the read of a redirected input a canceled question left waiting, for the next one
        private int? progressLength; //the length of the progress line open on a terminal with no area, null with none open

        private static readonly Lazy<ConsoleColorDepth> standardErrorColorDepth = new(() => GetColorDepth(
            true,
            Console.IsErrorRedirected,
            Environment.GetEnvironmentVariable,
            OperatingSystem.IsWindows(),
            () => OperatingSystem.IsWindows() && NativeMethods.IsVirtualTerminalEnabled(true)));

        private static readonly Lazy<bool> standardErrorVirtualTerminal = new(() => IsVirtualTerminal(
            Console.IsErrorRedirected,
            Environment.GetEnvironmentVariable,
            OperatingSystem.IsWindows(),
            () => OperatingSystem.IsWindows() && NativeMethods.IsVirtualTerminalEnabled(true)));

        private static readonly Lazy<ConsoleColorDepth> standardOutputColorDepth = new(() => GetColorDepth(
            false,
            Console.IsOutputRedirected,
            Environment.GetEnvironmentVariable,
            OperatingSystem.IsWindows(),
            () => OperatingSystem.IsWindows() && NativeMethods.IsVirtualTerminalEnabled(false)));

        private static readonly Lazy<bool> standardOutputVirtualTerminal = new(() => IsVirtualTerminal(
            Console.IsOutputRedirected,
            Environment.GetEnvironmentVariable,
            OperatingSystem.IsWindows(),
            () => OperatingSystem.IsWindows() && NativeMethods.IsVirtualTerminalEnabled(false)));

        // The tasks write at once, and a progress can come from a task in the background: the writes are
        // serialized, so that one never splits a colored write, the closing of the progress line or the area.
        private readonly object writeLock = new();

        // Constructors.
        /// <summary>
        /// Create the io service on the system console, with the default options: a write starts with the time
        /// stamp only when it asks for it, and the log is written on the standard output.
        /// </summary>
        public ConsoleIoService()
            : this(new IoServiceOptions())
        { }

        /// <summary>
        /// Create the io service on the system console, with its options. The end of the process leaves the cursor
        /// under the area, also when the cancel key ends it.
        /// </summary>
        /// <param name="options">The options of the io service</param>
        public ConsoleIoService(IoServiceOptions options)
            : this(
                options,
                Console.IsOutputRedirected,
                Console.IsErrorRedirected,
                standardOutputColorDepth.Value,
                standardErrorColorDepth.Value,
                options?.IsLogOnStandardError == true
                    ? standardErrorVirtualTerminal.Value
                    : standardOutputVirtualTerminal.Value,
                () => Console.WindowWidth,
                () => Console.WindowHeight)
        {
            AppDomain.CurrentDomain.ProcessExit += (_, _) => EndArea();
        }

        /// <summary>
        /// Create the io service on the system console, with its options and the terminal its streams are on.
        /// </summary>
        /// <param name="options">The options of the io service</param>
        /// <param name="isOutputRedirected">Whether the standard output is redirected</param>
        /// <param name="isErrorRedirected">Whether the standard error is redirected</param>
        /// <param name="outputColorDepth">The colors the standard output shows</param>
        /// <param name="errorColorDepth">The colors the standard error shows</param>
        /// <param name="isLogVirtualTerminal">Whether the stream of the log is a terminal interpreting the virtual
        /// terminal sequences, which keeps the area</param>
        /// <param name="getWindowWidth">Reads the width of the terminal, in columns</param>
        /// <param name="getWindowHeight">Reads the height of the terminal, in rows</param>
        internal ConsoleIoService(
            IoServiceOptions options,
            bool isOutputRedirected,
            bool isErrorRedirected,
            ConsoleColorDepth outputColorDepth,
            ConsoleColorDepth errorColorDepth,
            bool isLogVirtualTerminal,
            Func<int> getWindowWidth,
            Func<int> getWindowHeight)
        {
            ArgumentNullException.ThrowIfNull(options);

            this.errorColorDepth = errorColorDepth;
            this.getWindowHeight = getWindowHeight;
            this.getWindowWidth = getWindowWidth;
            isLogRedirected = options.IsLogOnStandardError ? isErrorRedirected : isOutputRedirected;
            isAreaShown = isLogVirtualTerminal;
            this.isErrorRedirected = isErrorRedirected;
            this.isOutputRedirected = isOutputRedirected;
            this.options = options;
            this.outputColorDepth = outputColorDepth;
        }

        // Events.
        /// <summary>
        /// Raised when the user presses Ctrl+C or Ctrl+Break on the console: a handler is added to
        /// <see cref="Console.CancelKeyPress"/>. When no handler sets <see cref="ConsoleCancelEventArgs.Cancel"/>,
        /// the key ends the process.
        /// </summary>
        public event ConsoleCancelEventHandler? CancelKeyPress
        {
            add => Console.CancelKeyPress += value;
            remove => Console.CancelKeyPress -= value;
        }

        // Methods.
        /// <inheritdoc />
        public IDisposable BeginPrefix(string prefix)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(prefix);
            if (prefix.AsSpan().IndexOfAny('\r', '\n') >= 0)
                throw new ArgumentException("A prefix is on a single line.", nameof(prefix));

            var scope = new PrefixScope(this, currentPrefixScope.Value, prefix);
            currentPrefixScope.Value = scope;
            return scope;
        }

        /// <summary>
        /// Ask a question on the stream of the log, and read the key answering it. The question starts a line, with
        /// the time stamp and the prefix as a line of the log does, and the key is written after it, the line ending
        /// with the answer. With the area, the question is its last line until the answer, while the log of the
        /// other tasks goes on above it, and then it goes in the log with its answer. The key is read without the
        /// echo of the console, which would go on the standard output whatever the stream of the log. While the
        /// token can be canceled, the console is polled for the key, since <see cref="Console.ReadKey()"/> takes no
        /// token.
        /// </summary>
        /// <param name="question">The question, which the answer follows on its line</param>
        /// <param name="cancellationToken">Stops the wait for the key, like the token of the run a command
        /// asks it in, and the wait for a question asked before to be answered</param>
        /// <returns>The pressed key</returns>
        /// <exception cref="InvalidOperationException">The input is redirected, so it has no keys</exception>
        /// <exception cref="OperationCanceledException">The token is canceled before a key is
        /// pressed</exception>
        public ConsoleKeyInfo ReadKey(string question, CancellationToken cancellationToken = default) =>
            ReadKey(
                question,
                Console.IsInputRedirected,
                () => Console.KeyAvailable,
                () => Console.ReadKey(true),
                cancellationToken);

        /// <summary>
        /// Ask a question on the stream of the log, and read the line of text answering it. The question is written
        /// as the one of <see cref="ReadKey(string, CancellationToken)"/>, in the area too, and the text is shown
        /// after it as the user types it, scrolling the line when it is longer than the terminal. The keys are read
        /// one at a time, without the echo of the console, since <see cref="Console.ReadLine()"/> takes no token:
        /// the text is edited with the arrows, Home, End, Backspace and Delete, and Enter ends it. With the log
        /// redirected, the text isn't shown while it is typed.
        /// On a redirected input the answer is its next line. A read that a canceled question leaves waiting there
        /// can't be stopped: the next question takes its line, so none is lost.
        /// </summary>
        /// <param name="question">The question, which the answer follows on its line</param>
        /// <param name="cancellationToken">Stops the wait for the line, like the token of the run a command
        /// asks it in, and the wait for a question asked before to be answered</param>
        /// <returns>The line read, or null when the input has ended: a redirected one with no more lines, or Ctrl+D
        /// (Ctrl+Z on Windows) pressed with no text</returns>
        /// <exception cref="OperationCanceledException">The token is canceled before the line is ended</exception>
        public string? ReadLine(string question, CancellationToken cancellationToken = default) =>
            ReadLine(
                question,
                Console.IsInputRedirected,
                () => Console.KeyAvailable,
                () => Console.ReadKey(true),
                Console.ReadLine,
                cancellationToken);

        /// <inheritdoc />
        public void Write(string? value) =>
            WriteOnStream(options.IsLogOnStandardError, value, null, null, false, false);

        /// <inheritdoc />
        public void Write(string? value, bool addTimeStamp) =>
            WriteOnStream(options.IsLogOnStandardError, value, addTimeStamp, null, false, false);

        /// <summary>
        /// Write a value to the stream of the log in a color, as the terminal can show it: see
        /// <see cref="ConsoleIoService"/>. It is never stamped.
        /// </summary>
        /// <param name="value">The value to write</param>
        /// <param name="foregroundColor">The color of the value. Its alpha is ignored</param>
        public void Write(string? value, Color foregroundColor) =>
            WriteInColor(options.IsLogOnStandardError, value, foregroundColor, false);

        /// <summary>
        /// Write data of the program, like the help or a result for a script to read, on the standard output,
        /// wherever the log goes. They are never stamped.
        /// </summary>
        /// <param name="value">The data to write</param>
        public void WriteData(string? value) =>
            WriteOnStream(false, value, false, null, false, true);

        /// <summary>
        /// Write data of the program on the standard output in a color, as the terminal can show it: see
        /// <see cref="ConsoleIoService"/>. They are never stamped.
        /// </summary>
        /// <param name="value">The data to write</param>
        /// <param name="foregroundColor">The color of the data. Its alpha is ignored</param>
        public void WriteData(string? value, Color foregroundColor) =>
            WriteInColor(false, value, foregroundColor, true);

        /// <summary>
        /// Write data of the program on the standard output, wherever the log goes, followed by a line terminator.
        /// They are never stamped.
        /// </summary>
        /// <param name="value">The data to write, null for the line terminator alone</param>
        public void WriteDataLine(string? value = null) =>
            WriteOnStream(false, value, false, null, true, true);

        /// <inheritdoc />
        public void WriteError(string value) =>
            WriteOnStream(true, value, null, ErrorForegroundColor, false, false);

        /// <inheritdoc />
        public void WriteError(string value, bool addTimeStamp) =>
            WriteOnStream(true, value, addTimeStamp, ErrorForegroundColor, false, false);

        /// <inheritdoc />
        public void WriteErrorLine(string value) =>
            WriteOnStream(true, value, null, ErrorForegroundColor, true, false);

        /// <inheritdoc />
        public void WriteErrorLine(string value, bool addTimeStamp) =>
            WriteOnStream(true, value, addTimeStamp, ErrorForegroundColor, true, false);

        /// <summary>
        /// Write an exception explaining the error just written, as its type and its message
        /// (<c>InvalidOperationException: message</c>), on the standard error, uncolored. It is never stamped.
        /// </summary>
        /// <param name="exception">The exception to write</param>
        public void WriteException(Exception exception)
        {
            ArgumentNullException.ThrowIfNull(exception);

            lock (writeLock)
            {
                var scope = currentPrefixScope.Value;
                var value = $"{exception.GetType().Name}: {exception.Message}";
                if (IsWrittenInArea(true))
                {
                    WriteInArea(scope, value, false, v => v, true);
                    return;
                }

                ClearAreaUnder(true);
                CloseProgress();
                EndLineOfAnotherScope(Console.Error, ref isErrorLineOpen, errorLineScope, scope);
                Console.Error.WriteLine((isErrorLineOpen ? null : scope?.Text) + value);
                isErrorLineOpen = false;
                DrawArea();
            }
        }

        /// <inheritdoc />
        public void WriteLine(string? value = null) =>
            WriteOnStream(options.IsLogOnStandardError, value, null, null, true, false);

        /// <inheritdoc />
        public void WriteLine(string? value, bool addTimeStamp) =>
            WriteOnStream(options.IsLogOnStandardError, value, addTimeStamp, null, true, false);

        /// <summary>
        /// Write the progress of a long task on the stream of the log. With the area, the progress is the line of
        /// its task in the area, which the next write of the task closes, leaving the last progress in the log.
        /// On a terminal with no area, the progress replaces the one written before on the same line, which it
        /// takes from its start, and the next write of any kind ends the line, leaving the last progress on it.
        /// Either way it is cut to the width of the terminal, since a line wrapping on more rows can't be
        /// rewritten. On a redirected stream each progress is written as a line. A progress is a line of its own:
        /// the line an earlier write left open is ended first, and it starts with the time stamp when the io
        /// service adds it by default, and with the prefix of its task.
        /// </summary>
        /// <param name="value">The progress to write, on a single line</param>
        public void WriteProgress(string value) =>
            WriteProgress(value, options.IsTimeStampAdded && !string.IsNullOrEmpty(value));

        /// <summary>
        /// Write the progress of a long task, starting with the time stamp when asked: see
        /// <see cref="WriteProgress(string)"/>.
        /// </summary>
        /// <param name="value">The progress to write, on a single line</param>
        /// <param name="addTimeStamp">Whether the progress starts with the time stamp</param>
        public void WriteProgress(string value, bool addTimeStamp)
        {
            ArgumentNullException.ThrowIfNull(value);

            lock (writeLock)
            {
                var scope = currentPrefixScope.Value;
                if (value.Length > 0)
                    value = scope?.Text + value;
                if (addTimeStamp)
                    value = AddTimeStamp(value);

                if (isAreaShown)
                {
                    WriteProgressInArea(scope, value);
                    return;
                }

                var writer = GetWriter(options.IsLogOnStandardError);
                ref var isLineOpen = ref options.IsLogOnStandardError ? ref isErrorLineOpen : ref isOutputLineOpen;
                if (isLineOpen)
                {
                    writer.WriteLine();
                    isLineOpen = false;
                }

                if (isLogRedirected)
                {
                    writer.WriteLine(value);
                    return;
                }

                //the last column is left free: a terminal can wrap a line filling it
                var windowWidth = getWindowWidth();
                var shownValue = windowWidth > 1 && value.Length >= windowWidth ? value[..(windowWidth - 1)] : value;
                writer.Write("\r" + shownValue + new string(' ', Math.Max(0, (progressLength ?? 0) - shownValue.Length)));
                progressLength = shownValue.Length;
            }
        }

        /// <summary>
        /// Write a success to the stream of the log, in dark green as the stream shows colors, starting with the
        /// time stamp as the io service does by default: see <see cref="ConsoleIoService"/>.
        /// </summary>
        /// <param name="value">The success to write</param>
        public void WriteSuccess(string value) =>
            WriteOnStream(options.IsLogOnStandardError, value, null, SuccessForegroundColor, false, false);

        /// <summary>
        /// Write a success to the stream of the log, in dark green as the stream shows colors, starting with the
        /// time stamp when asked: see <see cref="WriteLine(string?, bool)"/>.
        /// </summary>
        /// <param name="value">The success to write</param>
        /// <param name="addTimeStamp">Whether the success starts with the time stamp</param>
        public void WriteSuccess(string value, bool addTimeStamp) =>
            WriteOnStream(options.IsLogOnStandardError, value, addTimeStamp, SuccessForegroundColor, false, false);

        /// <summary>
        /// Write a success to the stream of the log, in dark green as the stream shows colors, followed by a line
        /// terminator, and starting with the time stamp as the io service does by default: see
        /// <see cref="ConsoleIoService"/>.
        /// </summary>
        /// <param name="value">The success to write</param>
        public void WriteSuccessLine(string value) =>
            WriteOnStream(options.IsLogOnStandardError, value, null, SuccessForegroundColor, true, false);

        /// <summary>
        /// Write a success to the stream of the log, in dark green as the stream shows colors, followed by a line
        /// terminator, and starting with the time stamp when asked: see <see cref="WriteLine(string?, bool)"/>.
        /// </summary>
        /// <param name="value">The success to write</param>
        /// <param name="addTimeStamp">Whether the line starts with the time stamp</param>
        public void WriteSuccessLine(string value, bool addTimeStamp) =>
            WriteOnStream(options.IsLogOnStandardError, value, addTimeStamp, SuccessForegroundColor, true, false);

        // Helpers.
        /// <summary>
        /// Get the colors a stream of the console shows. The terms on which .NET colors the console through
        /// <see cref="Console.ForegroundColor"/> hold for the sequences written here too: no color on a redirected
        /// stream unless DOTNET_SYSTEM_CONSOLE_ALLOW_ANSI_COLOR_REDIRECTION asks for it, and none when NO_COLOR is
        /// set (https://no-color.org), whatever its value. A Windows console not interpreting the virtual terminal
        /// sequences is colored by the runtime, which sets the colors through the standard output only: it shows
        /// none on the standard error.
        /// </summary>
        /// <param name="isStandardError">Whether the stream is the standard error, or the standard output</param>
        /// <param name="isRedirected">Whether the stream is redirected</param>
        /// <param name="getEnvironmentVariable">Reads an environment variable, null when it is not set</param>
        /// <param name="isWindows">Whether the process runs on Windows</param>
        /// <param name="isVirtualTerminalEnabled">Reads whether the Windows console of the stream interprets the
        /// virtual terminal sequences</param>
        internal static ConsoleColorDepth GetColorDepth(
            bool isStandardError,
            bool isRedirected,
            Func<string, string?> getEnvironmentVariable,
            bool isWindows,
            Func<bool> isVirtualTerminalEnabled)
        {
            var isColorShown = isRedirected
                ? getEnvironmentVariable("DOTNET_SYSTEM_CONSOLE_ALLOW_ANSI_COLOR_REDIRECTION") is { } allowRedirection &&
                  (allowRedirection == "1" || allowRedirection.Equals("true", StringComparison.OrdinalIgnoreCase))
                : getEnvironmentVariable("NO_COLOR") is null;
            var term = getEnvironmentVariable("TERM");
            if (!isColorShown || term == "dumb")
                return ConsoleColorDepth.None;

            if (isWindows)
                return isVirtualTerminalEnabled() ? ConsoleColorDepth.TrueColor :
                    isStandardError ? ConsoleColorDepth.None : ConsoleColorDepth.Palette16;

            if (getEnvironmentVariable("COLORTERM") is "truecolor" or "24bit")
                return ConsoleColorDepth.TrueColor;
            if (term?.Contains("256color", StringComparison.Ordinal) == true)
                return ConsoleColorDepth.Palette256;
            return ConsoleColorDepth.Palette16;
        }

        /// <summary>
        /// Get the <see cref="ConsoleColor"/> nearest to a color, measured on the Campbell scheme of the Windows
        /// console.
        /// </summary>
        internal static ConsoleColor GetNearestConsoleColor(Color color) =>
            (ConsoleColor)Enumerable.Range(0, consoleColorValues.Length)
                .MinBy(i => GetSquaredDistance(consoleColorValues[i], color));

        /// <summary>
        /// Get the index of the nearest color in the palette of 256 colors. The palette holds a cube of six levels
        /// for each channel (0, 95, 135, 175, 215, 255) at the indexes from 16 to 231, and a ramp of 24 grays (8 to
        /// 238, by 10) from 232 to 255: the color takes the nearest of the two.
        /// </summary>
        internal static int GetPalette256Index(Color color)
        {
            int[] levelValues = [0, 95, 135, 175, 215, 255];
            int[] levels = [.. new[] { color.R, color.G, color.B }.Select(v => v < 48 ? 0 : v < 115 ? 1 : (v - 35) / 40)];
            var cubeColor = Color.FromArgb(levelValues[levels[0]], levelValues[levels[1]], levelValues[levels[2]]);

            var grayLevel = Math.Clamp(((color.R + color.G + color.B) / 3 - 3) / 10, 0, 23);
            var grayValue = 8 + grayLevel * 10;
            var grayColor = Color.FromArgb(grayValue, grayValue, grayValue);

            return GetSquaredDistance(cubeColor, color) <= GetSquaredDistance(grayColor, color)
                ? 16 + levels[0] * 36 + levels[1] * 6 + levels[2]
                : 232 + grayLevel;
        }

        /// <summary>
        /// Whether a stream of the console is a terminal interpreting the virtual terminal sequences that move the
        /// cursor and clear the screen, which the area is drawn with: not a redirected stream; on Windows, a console
        /// interpreting them; elsewhere, a terminal naming its type in <c>TERM</c>, unless it is <c>dumb</c>.
        /// </summary>
        /// <param name="isRedirected">Whether the stream is redirected</param>
        /// <param name="getEnvironmentVariable">Reads an environment variable, null when it is not set</param>
        /// <param name="isWindows">Whether the process runs on Windows</param>
        /// <param name="isVirtualTerminalEnabled">Reads whether the Windows console of the stream interprets the
        /// virtual terminal sequences</param>
        internal static bool IsVirtualTerminal(
            bool isRedirected,
            Func<string, string?> getEnvironmentVariable,
            bool isWindows,
            Func<bool> isVirtualTerminalEnabled) =>
            !isRedirected &&
            (isWindows
                ? isVirtualTerminalEnabled()
                : getEnvironmentVariable("TERM") is { Length: > 0 } term && term != "dumb");

        /// <summary>
        /// Read a key, waiting for it while the token can be canceled: the console is polled for the key, and read
        /// once the key is there. A redirected input has no keys to wait for: the read throws at once.
        /// </summary>
        /// <param name="isInputRedirected">Whether the standard input is redirected</param>
        /// <param name="isKeyAvailable">Reads whether a key is waiting to be read</param>
        /// <param name="readKey">Reads the key, waiting for it</param>
        /// <param name="cancellationToken">Stops the wait for the key</param>
        internal static ConsoleKeyInfo ReadKey(
            bool isInputRedirected,
            Func<bool> isKeyAvailable,
            Func<ConsoleKeyInfo> readKey,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (cancellationToken.CanBeCanceled && !isInputRedirected)
            {
                while (!isKeyAvailable())
                {
                    cancellationToken.WaitHandle.WaitOne(keyPollInterval);
                    cancellationToken.ThrowIfCancellationRequested();
                }
            }

            return readKey();
        }

        /// <summary>
        /// Ask a question, and read the key answering it: see <see cref="ReadKey(string, CancellationToken)"/>.
        /// </summary>
        /// <param name="question">The question</param>
        /// <param name="isInputRedirected">Whether the standard input is redirected</param>
        /// <param name="isKeyAvailable">Reads whether a key is waiting to be read</param>
        /// <param name="readKey">Reads the key, waiting for it, without echoing it</param>
        /// <param name="cancellationToken">Stops the wait for the key, and for the question asked before</param>
        internal ConsoleKeyInfo ReadKey(
            string question,
            bool isInputRedirected,
            Func<bool> isKeyAvailable,
            Func<ConsoleKeyInfo> readKey,
            CancellationToken cancellationToken) =>
            AskQuestion(
                question,
                _ => ReadKey(isInputRedirected, isKeyAvailable, readKey, cancellationToken),
                key => char.IsControl(key.KeyChar) ? null : key.KeyChar.ToString(),
                cancellationToken);

        /// <summary>
        /// Ask a question, and read the line of text answering it: see
        /// <see cref="ReadLine(string, CancellationToken)"/>.
        /// </summary>
        /// <param name="question">The question</param>
        /// <param name="isInputRedirected">Whether the standard input is redirected</param>
        /// <param name="isKeyAvailable">Reads whether a key is waiting to be read</param>
        /// <param name="readKey">Reads a key, waiting for it, without echoing it</param>
        /// <param name="readInputLine">Reads the next line of a redirected input, waiting for it</param>
        /// <param name="cancellationToken">Stops the wait for the line, and for the question asked before</param>
        internal string? ReadLine(
            string question,
            bool isInputRedirected,
            Func<bool> isKeyAvailable,
            Func<ConsoleKeyInfo> readKey,
            Func<string?> readInputLine,
            CancellationToken cancellationToken) =>
            AskQuestion(
                question,
                scope =>
                {
                    if (isInputRedirected)
                    {
                        pendingInputLine ??= Task.Run(readInputLine, CancellationToken.None);
                        Task.WaitAny([pendingInputLine], cancellationToken);
                        var inputLine = pendingInputLine;
                        pendingInputLine = null;
                        return inputLine.GetAwaiter().GetResult();
                    }

                    var editor = new LineEditor();
                    while (true)
                    {
                        editor.Press(ReadKey(false, isKeyAvailable, readKey, cancellationToken));

                        //the keys already there, like the ones of a pasted text, are shown at once
                        while (!editor.IsEnded && isKeyAvailable())
                            editor.Press(readKey());

                        if (editor.IsEnded)
                            return editor.IsInputEnded ? null : editor.Text;

                        lock (writeLock)
                        {
                            askedQuestionText = (GetShownText(editor.Text), editor.CursorIndex);
                            RedrawQuestion(scope);
                        }
                    }
                },
                line => line is null ? null : GetShownText(line),
                cancellationToken);

        private static string AddTimeStamp(string? value) =>
            string.Create(CultureInfo.InvariantCulture, $"[{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss.fff}] {value}");

        /// <summary>
        /// Ask a question, and read its answer. The question starts a line of the log, ended by the answer, or by
        /// nothing when the read gives none. A question asked while another one waits for its answer is asked after
        /// it.
        /// </summary>
        /// <param name="question">The question</param>
        /// <param name="readAnswer">Reads the answer, waiting for it, given the prefix scope of the
        /// question</param>
        /// <param name="getShownAnswer">Gets the answer as the log shows it</param>
        /// <param name="cancellationToken">Stops the wait for the question asked before</param>
        private TAnswer AskQuestion<TAnswer>(
            string question,
            Func<PrefixScope?, TAnswer> readAnswer,
            Func<TAnswer, string?> getShownAnswer,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(question);

            var scope = currentPrefixScope.Value;
            lock (writeLock)
            {
                while (isQuestionAsked)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    Monitor.Wait(writeLock, keyPollInterval);
                }
                cancellationToken.ThrowIfCancellationRequested();

                askedQuestion = scope?.Text + question + " ";
                if (options.IsTimeStampAdded)
                    askedQuestion = AddTimeStamp(askedQuestion);

                //the question starts a line: it ends the line its task left open
                if (isAreaShown)
                {
                    ClearArea();
                    var areaLine = areaLines.Find(l => l.Scope == scope);
                    if (areaLine is { IsProgress: false })
                    {
                        WriteLogLine(areaLine.Text);
                        areaLines.Remove(areaLine);
                    }
                    DrawArea();
                }
                else
                {
                    ref var isLineOpen = ref options.IsLogOnStandardError ? ref isErrorLineOpen : ref isOutputLineOpen;
                    if (isLineOpen)
                    {
                        GetWriter(options.IsLogOnStandardError).WriteLine();
                        isLineOpen = false;
                    }
                    WriteQuestionDirectly(scope, askedQuestion);
                }

                isQuestionAsked = true;
            }

            string? shownAnswer = null;
            try
            {
                var answer = readAnswer(scope);
                shownAnswer = getShownAnswer(answer);
                return answer;
            }
            finally
            {
                lock (writeLock)
                {
                    if (isAreaShown)
                    {
                        ClearArea();
                        WriteLogLine(askedQuestion + shownAnswer);
                    }
                    else
                    {
                        //a text shown while it was typed is written again, whole
                        if (drawnQuestionLength > 0)
                        {
                            var line = askedQuestion + shownAnswer;
                            WriteQuestionDirectly(scope, "\r" + line.PadRight(drawnQuestionLength));
                            shownAnswer = null;
                        }
                        WriteOnStreamDirectly(scope, options.IsLogOnStandardError, shownAnswer, false, null, true, false);
                    }

                    askedQuestion = null;
                    askedQuestionText = ("", 0);
                    drawnQuestionLength = 0;
                    isQuestionAsked = false;
                    DrawArea();
                    Monitor.PulseAll(writeLock);
                }
            }
        }

        /// <summary>
        /// Clear the area from the terminal, leaving the cursor at the start of its first row, where the next line
        /// of the log goes. A terminal narrowed since the area was drawn wraps each line on more rows. Called
        /// holding the write lock.
        /// </summary>
        private void ClearArea()
        {
            if (drawnAreaLengths.Count == 0)
                return;

            var width = getWindowWidth();
            var rows = width > 0 && width < drawnAreaWidth
                ? drawnAreaLengths.Sum(length => Math.Max(1, (length + width - 1) / width))
                : drawnAreaLengths.Count;
            GetWriter(options.IsLogOnStandardError).Write(rows > 1
                ? string.Create(CultureInfo.InvariantCulture, $"\r\u001b[{rows - 1}A\u001b[J")
                : "\r\u001b[J");
            drawnAreaLengths.Clear();
        }

        /// <summary>
        /// Clear the area before a write on a stream shown on its terminal: the stream of the log, or the other
        /// one when it isn't redirected. Called holding the write lock.
        /// </summary>
        /// <param name="isOnStandardError">Whether the write is on the standard error</param>
        private void ClearAreaUnder(bool isOnStandardError)
        {
            if (IsOnAreaTerminal(isOnStandardError))
                ClearArea();
        }

        /// <summary>
        /// End the progress line open on a terminal with no area, leaving the last progress on it, so that the next
        /// write starts on a new line. Called holding the write lock.
        /// </summary>
        private void CloseProgress()
        {
            if (progressLength is null)
                return;

            GetWriter(options.IsLogOnStandardError).WriteLine();
            progressLength = null;
        }

        /// <summary>
        /// Cut a line to the width of the terminal, less its last column, which would wrap the line: the sequences
        /// of the colors take no column, and a color cut is reset.
        /// </summary>
        /// <param name="line">The line, with the sequences of its colors</param>
        /// <param name="width">The width of the terminal, 0 when it isn't known</param>
        /// <returns>The line cut, and the columns it takes</returns>
        private static (string Line, int Length) CutToWidth(string line, int width)
        {
            var maxLength = width > 1 ? width - 1 : int.MaxValue;
            var builder = new StringBuilder(line.Length);
            var length = 0;
            for (var i = 0; i < line.Length; i++)
            {
                if (line[i] == '\u001b' && i + 1 < line.Length && line[i + 1] == '[')
                {
                    var sequenceEnd = i + 2;
                    while (sequenceEnd < line.Length - 1 && line[sequenceEnd] is < '@' or > '~')
                        sequenceEnd++;
                    builder.Append(line, i, sequenceEnd - i + 1);
                    i = sequenceEnd;
                    continue;
                }

                if (length == maxLength)
                {
                    if (line.Contains('\u001b', StringComparison.Ordinal))
                        builder.Append("\u001b[39m");
                    break;
                }

                builder.Append(line[i]);
                length++;
            }

            return (builder.ToString(), length);
        }

        /// <summary>
        /// Draw the area at the bottom of the terminal, when it has lines and it isn't drawn: the tasks in the order
        /// they came, as many as the height of the terminal leaves after a row for the log, a line telling how many
        /// are left out, and the question last. The cursor stays at the end of the last line, after the question, or
        /// where the user is editing the text answering it. A line left open on the terminal is ended first. Called
        /// holding the write lock.
        /// </summary>
        private void DrawArea()
        {
            if (!isAreaShown || drawnAreaLengths.Count > 0)
                return;

            var lines = areaLines.Select(l => l.Text).ToList();
            var height = getWindowHeight();
            var maxLineCount = height > 1 ? height - 1 : int.MaxValue;
            var questionLineCount = askedQuestion is null ? 0 : 1;
            if (lines.Count + questionLineCount > maxLineCount)
            {
                var shownLineCount = Math.Max(0, maxLineCount - questionLineCount - 1);
                lines =
                [
                    .. lines.Take(shownLineCount),
                    string.Create(CultureInfo.InvariantCulture, $"...and {lines.Count - shownLineCount} more")
                ];
            }
            if (lines.Count + questionLineCount == 0)
                return;

            EndOpenLines();
            var writer = GetWriter(options.IsLogOnStandardError);
            var width = getWindowWidth();
            string? questionToCursor = null;
            if (askedQuestion is not null)
            {
                (var question, questionToCursor) = GetShownQuestion(width);
                lines.Add(question);
            }
            for (var i = 0; i < lines.Count; i++)
            {
                if (i > 0)
                    writer.WriteLine();
                var (shownLine, length) = CutToWidth(lines[i], width);
                writer.Write(shownLine);
                drawnAreaLengths.Add(length);
            }
            if (questionToCursor is not null)
                writer.Write("\r" + questionToCursor);
            drawnAreaWidth = width;
        }

        /// <summary>
        /// Leave the cursor under the area at the end of the process, which leaves the area drawn. A write still
        /// holding the lock is not waited for long.
        /// </summary>
        private void EndArea()
        {
            if (!Monitor.TryEnter(writeLock, TimeSpan.FromSeconds(1)))
                return;
            try
            {
                if (drawnAreaLengths.Count == 0)
                    return;

                GetWriter(options.IsLogOnStandardError).WriteLine();
                drawnAreaLengths.Clear();
            }
            finally
            {
                Monitor.Exit(writeLock);
            }
        }

        /// <summary>
        /// End the line a write of another prefix scope left open: the line of a task starts on a line of its own,
        /// and what continues the line of another task is not taken for a line of this one. Called holding the write
        /// lock.
        /// </summary>
        /// <param name="writer">The stream of the line</param>
        /// <param name="isLineOpen">Whether the stream has a line open, closed here when it is ended</param>
        /// <param name="lineScope">The prefix scope of the write that left the line open</param>
        /// <param name="scope">The prefix scope of the write to make</param>
        private static void EndLineOfAnotherScope(
            TextWriter writer,
            ref bool isLineOpen,
            PrefixScope? lineScope,
            PrefixScope? scope)
        {
            if (!isLineOpen || lineScope == scope)
                return;

            writer.WriteLine();
            isLineOpen = false;
        }

        /// <summary>
        /// End the lines left open on the streams shown on the terminal of the area, so that the area, and the log
        /// above it, start on lines of their own. Called holding the write lock.
        /// </summary>
        private void EndOpenLines()
        {
            if (isOutputLineOpen && IsOnAreaTerminal(false))
            {
                Console.Out.WriteLine();
                isOutputLineOpen = false;
            }
            if (isErrorLineOpen && IsOnAreaTerminal(true))
            {
                Console.Error.WriteLine();
                isErrorLineOpen = false;
            }
        }

        /// <summary>
        /// End the prefix of a task, restoring the one it was begun in. The last progress of the task, or the line
        /// it left open, leave the area for the log.
        /// </summary>
        /// <param name="scope">The prefix scope ending</param>
        private void EndPrefix(PrefixScope scope)
        {
            currentPrefixScope.Value = scope.Parent;

            lock (writeLock)
            {
                var areaLine = areaLines.Find(l => l.Scope == scope);
                if (areaLine is null)
                    return;

                ClearArea();
                WriteLogLine(areaLine.Text);
                areaLines.Remove(areaLine);
                DrawArea();
            }
        }

        /// <summary>
        /// Get the question with the text typed after it, as the width of the terminal shows it: a text longer than
        /// the terminal scrolls the line, so that the cursor stays in view.
        /// </summary>
        /// <param name="width">The width of the terminal, 0 when it isn't known</param>
        /// <returns>The line shown, and its part before the cursor, null with the cursor at its end</returns>
        private (string Line, string? LineToCursor) GetShownQuestion(int width)
        {
            var (text, textCursorIndex) = askedQuestionText;
            var line = askedQuestion + text;
            var cursorIndex = line.Length - text.Length + textCursorIndex;

            var start = width > 1 && text.Length > 0 ? Math.Max(0, cursorIndex - (width - 1)) : 0;
            if (start > 0 && char.IsLowSurrogate(line[start]))
                start++;

            return (
                CutToWidth(line[start..], width).Line,
                cursorIndex < line.Length ? line[start..cursorIndex] : null);
        }

        /// <summary>
        /// Get a text as the log shows it on a line: a control character, like a tab, is shown as a space.
        /// </summary>
        private static string GetShownText(string text) =>
            string.Concat(text.Select(c => char.IsControl(c) ? ' ' : c));

        private static int GetSquaredDistance(Color color, Color otherColor) =>
            (color.R - otherColor.R) * (color.R - otherColor.R) +
            (color.G - otherColor.G) * (color.G - otherColor.G) +
            (color.B - otherColor.B) * (color.B - otherColor.B);

        /// <summary>
        /// Get a value in a color, as sequences the terminal of a stream can show: the exact color, the nearest of
        /// the 256 colors or of the 16 ones, or no color.
        /// </summary>
        private static string? GetValueInColor(string? value, Color color, ConsoleColorDepth colorDepth) =>
            colorDepth switch
            {
                ConsoleColorDepth.TrueColor => string.Create(
                    CultureInfo.InvariantCulture,
                    $"\u001b[38;2;{color.R};{color.G};{color.B}m{value}\u001b[39m"),
                ConsoleColorDepth.Palette256 => string.Create(
                    CultureInfo.InvariantCulture,
                    $"\u001b[38;5;{GetPalette256Index(color)}m{value}\u001b[39m"),
                ConsoleColorDepth.Palette16 => GetValueInConsoleColor(value, GetNearestConsoleColor(color)),
                _ => value
            };

        /// <summary>
        /// Get a value in a <see cref="ConsoleColor"/>, between the sequences setting it and resetting the
        /// foreground.
        /// </summary>
        private static string GetValueInConsoleColor(string? value, ConsoleColor color) =>
            string.Create(CultureInfo.InvariantCulture, $"\u001b[{consoleColorCodes[(int)color]}m{value}\u001b[39m");

        private static TextWriter GetWriter(bool isOnStandardError) =>
            isOnStandardError ? Console.Error : Console.Out;

        /// <summary>
        /// Whether a line is left open after writing a value without a line terminator: a value ending with one
        /// closes it, and an empty one leaves it as it was.
        /// </summary>
        private static bool IsLineLeftOpen(string? value, bool wasLineOpen) =>
            string.IsNullOrEmpty(value) ? wasLineOpen : value[^1] != '\n';

        /// <summary>
        /// Whether a stream is shown on the terminal of the area: the stream of the log, or the other one when it
        /// isn't redirected.
        /// </summary>
        private bool IsOnAreaTerminal(bool isOnStandardError) =>
            isAreaShown &&
            (isOnStandardError == options.IsLogOnStandardError ||
             !(isOnStandardError ? isErrorRedirected : isOutputRedirected));

        /// <summary>
        /// Whether a write of the log goes through the area: on the stream of the log, while the area has lines.
        /// </summary>
        private bool IsWrittenInArea(bool isOnStandardError) =>
            isAreaShown &&
            isOnStandardError == options.IsLogOnStandardError &&
            (areaLines.Count > 0 || askedQuestion is not null);

        /// <summary>
        /// Draw the question again, with the text the user is typing. A terminal with no area has its line
        /// rewritten in place, as a progress does, and a redirected log takes the text only once it is the answer.
        /// Called holding the write lock.
        /// </summary>
        /// <param name="scope">The prefix scope of the question</param>
        private void RedrawQuestion(PrefixScope? scope)
        {
            if (isAreaShown)
            {
                ClearArea();
                DrawArea();
            }
            else if (!isLogRedirected)
            {
                var (line, lineToCursor) = GetShownQuestion(getWindowWidth());
                WriteQuestionDirectly(scope, "\r" + line.PadRight(drawnQuestionLength) + "\r" + (lineToCursor ?? line));
                drawnQuestionLength = line.Length;
            }
        }

        /// <summary>
        /// Write a value of the log through the area: its complete lines go in the log, above the area, and what
        /// is left open is the line of its task in the area, until the task ends it. The next write of a task
        /// closes its progress first, leaving it in the log. A value starting the line of its task starts with the
        /// prefix and, as asked or by default, with the time stamp. Called holding the write lock.
        /// </summary>
        /// <param name="scope">The prefix scope of the write</param>
        /// <param name="value">The value to write</param>
        /// <param name="addTimeStamp">Whether the value starts with the time stamp, null to follow the default</param>
        /// <param name="colorize">Colors the value, as sequences</param>
        /// <param name="isLineEnded">Whether the value is followed by a line terminator</param>
        private void WriteInArea(
            PrefixScope? scope,
            string? value,
            bool? addTimeStamp,
            Func<string?, string?> colorize,
            bool isLineEnded)
        {
            ClearArea();

            var areaLine = areaLines.Find(l => l.Scope == scope);
            if (areaLine is { IsProgress: true })
            {
                WriteLogLine(areaLine.Text);
                areaLines.Remove(areaLine);
                areaLine = null;
            }

            var isLineStarted = areaLine is null && !string.IsNullOrEmpty(value);
            if (isLineStarted)
                value = scope?.Text + value;
            if (addTimeStamp ?? (options.IsTimeStampAdded && isLineStarted))
                value = AddTimeStamp(value);

            var text = areaLine?.Text + colorize(value) + (isLineEnded ? "\n" : null);
            var lineEnd = text.AsSpan().LastIndexOf('\n');
            if (lineEnd >= 0)
                WriteLogLine(text[..lineEnd]);

            var openText = text[(lineEnd + 1)..];
            if (openText.Length == 0)
            {
                if (areaLine is not null)
                    areaLines.Remove(areaLine);
            }
            else
            {
                if (areaLine is null)
                {
                    areaLine = new AreaLine(scope);
                    areaLines.Add(areaLine);
                }
                areaLine.Text = openText;
            }

            DrawArea();
        }

        /// <summary>
        /// Write a value on the standard output or error in a color, as the stream shows colors. A value of the log
        /// starting a line starts with the prefix, uncolored.
        /// </summary>
        /// <param name="isOnStandardError">Whether the value is written on the standard error</param>
        /// <param name="value">The value to write</param>
        /// <param name="foregroundColor">The color of the value</param>
        /// <param name="isData">Whether the value is data of the program, which never has the prefix</param>
        private void WriteInColor(bool isOnStandardError, string? value, Color foregroundColor, bool isData)
        {
            lock (writeLock)
            {
                var scope = currentPrefixScope.Value;
                var colorDepth = isOnStandardError ? errorColorDepth : outputColorDepth;
                if (!isData && IsWrittenInArea(isOnStandardError))
                {
                    WriteInArea(scope, value, false, v => GetValueInColor(v, foregroundColor, colorDepth), false);
                    return;
                }

                ClearAreaUnder(isOnStandardError);
                CloseProgress();

                var writer = GetWriter(isOnStandardError);
                ref var isLineOpen = ref isOnStandardError ? ref isErrorLineOpen : ref isOutputLineOpen;
                ref var lineScope = ref isOnStandardError ? ref errorLineScope : ref outputLineScope;
                EndLineOfAnotherScope(writer, ref isLineOpen, lineScope, scope);

                if (!isData && !isLineOpen && !string.IsNullOrEmpty(value))
                    writer.Write(scope?.Text);

                switch (colorDepth)
                {
                    //the runtime sets the console colors through the standard output only
                    case ConsoleColorDepth.Palette16 when !isOnStandardError:
                        Console.ForegroundColor = GetNearestConsoleColor(foregroundColor);
                        writer.Write(value);
                        Console.ResetColor();
                        break;
                    default:
                        writer.Write(GetValueInColor(value, foregroundColor, colorDepth));
                        break;
                }

                isLineOpen = IsLineLeftOpen(value, isLineOpen);
                lineScope = scope;
                DrawArea();
            }
        }

        /// <summary>
        /// Write a line of the log on its stream, with the area cleared. Called holding the write lock.
        /// </summary>
        /// <param name="line">The line, with the sequences of its colors</param>
        private void WriteLogLine(string line)
        {
            EndOpenLines();
            GetWriter(options.IsLogOnStandardError).WriteLine(line);
        }

        /// <summary>
        /// Write a value on the standard output or error, through the area or directly on the stream.
        /// </summary>
        /// <param name="isOnStandardError">Whether the value is written on the standard error</param>
        /// <param name="value">The value to write</param>
        /// <param name="addTimeStamp">Whether the value starts with the time stamp, null to follow the default</param>
        /// <param name="foregroundColor">The color of the value, null for the color of the terminal</param>
        /// <param name="isLineEnded">Whether the value is followed by a line terminator</param>
        /// <param name="isData">Whether the value is data of the program, which never has the prefix</param>
        private void WriteOnStream(
            bool isOnStandardError,
            string? value,
            bool? addTimeStamp,
            ConsoleColor? foregroundColor,
            bool isLineEnded,
            bool isData)
        {
            lock (writeLock)
            {
                var scope = currentPrefixScope.Value;
                if (!isData && IsWrittenInArea(isOnStandardError))
                {
                    var colorDepth = isOnStandardError ? errorColorDepth : outputColorDepth;
                    WriteInArea(
                        scope,
                        value,
                        addTimeStamp,
                        v => foregroundColor is null || colorDepth == ConsoleColorDepth.None
                            ? v
                            : GetValueInConsoleColor(v, foregroundColor.Value),
                        isLineEnded);
                    return;
                }

                ClearAreaUnder(isOnStandardError);
                WriteOnStreamDirectly(scope, isOnStandardError, value, addTimeStamp, foregroundColor, isLineEnded, isData);
                DrawArea();
            }
        }

        /// <summary>
        /// Write a value directly on the standard output or error, ending the progress line first. A value of the
        /// log starting a line, with something to write, starts with the prefix. With no time stamp asked or
        /// refused, the value starts with it when the io service adds it by default, it has something to write, and
        /// its stream has no line left open by an earlier write. Called holding the write lock.
        /// </summary>
        /// <param name="scope">The prefix scope of the write</param>
        /// <param name="isOnStandardError">Whether the value is written on the standard error</param>
        /// <param name="value">The value to write</param>
        /// <param name="addTimeStamp">Whether the value starts with the time stamp, null to follow the default</param>
        /// <param name="foregroundColor">The color of the value, null for the color of the terminal</param>
        /// <param name="isLineEnded">Whether the value is followed by a line terminator</param>
        /// <param name="isData">Whether the value is data of the program, which never has the prefix</param>
        private void WriteOnStreamDirectly(
            PrefixScope? scope,
            bool isOnStandardError,
            string? value,
            bool? addTimeStamp,
            ConsoleColor? foregroundColor,
            bool isLineEnded,
            bool isData)
        {
            CloseProgress();

            var writer = GetWriter(isOnStandardError);
            ref var isLineOpen = ref isOnStandardError ? ref isErrorLineOpen : ref isOutputLineOpen;
            ref var lineScope = ref isOnStandardError ? ref errorLineScope : ref outputLineScope;
            EndLineOfAnotherScope(writer, ref isLineOpen, lineScope, scope);

            var isLineStarted = !isLineOpen && !string.IsNullOrEmpty(value);
            if (!isData && isLineStarted)
                value = scope?.Text + value;
            if (addTimeStamp ?? (options.IsTimeStampAdded && isLineStarted))
                value = AddTimeStamp(value);

            //with the log on the standard error, the colors are written there as sequences: the runtime sets
            //them through the standard output
            var isColorWrittenAsSequence = isOnStandardError && options.IsLogOnStandardError;
            var runtimeColor = isColorWrittenAsSequence ? null : foregroundColor;
            var shownValue = isColorWrittenAsSequence && foregroundColor is not null &&
                             errorColorDepth != ConsoleColorDepth.None
                ? GetValueInConsoleColor(value, foregroundColor.Value)
                : value;

            if (runtimeColor is not null)
                Console.ForegroundColor = runtimeColor.Value;
            if (isLineEnded)
                writer.WriteLine(shownValue);
            else
                writer.Write(shownValue);
            if (runtimeColor is not null)
                Console.ResetColor();

            isLineOpen = !isLineEnded && IsLineLeftOpen(value, isLineOpen);
            lineScope = scope;
        }

        /// <summary>
        /// Write a progress as the line of its task in the area, ending first the line the task left open there.
        /// Called holding the write lock.
        /// </summary>
        /// <param name="scope">The prefix scope of the progress</param>
        /// <param name="value">The progress, with its time stamp and its prefix</param>
        private void WriteProgressInArea(PrefixScope? scope, string value)
        {
            ClearArea();

            var areaLine = areaLines.Find(l => l.Scope == scope);
            if (areaLine is { IsProgress: false })
                WriteLogLine(areaLine.Text);
            if (areaLine is null)
            {
                areaLine = new AreaLine(scope);
                areaLines.Add(areaLine);
            }
            areaLine.IsProgress = true;
            areaLine.Text = value;

            DrawArea();
        }

        /// <summary>
        /// Write the question directly on the stream of the log, leaving its line open. Called holding the write
        /// lock.
        /// </summary>
        /// <param name="scope">The prefix scope of the question</param>
        /// <param name="value">The question, with its time stamp and its prefix</param>
        private void WriteQuestionDirectly(PrefixScope? scope, string value)
        {
            CloseProgress();

            var writer = GetWriter(options.IsLogOnStandardError);
            ref var isLineOpen = ref options.IsLogOnStandardError ? ref isErrorLineOpen : ref isOutputLineOpen;
            ref var lineScope = ref options.IsLogOnStandardError ? ref errorLineScope : ref outputLineScope;
            EndLineOfAnotherScope(writer, ref isLineOpen, lineScope, scope);

            writer.Write(value);
            isLineOpen = true;
            lineScope = scope;
        }
    }
}
