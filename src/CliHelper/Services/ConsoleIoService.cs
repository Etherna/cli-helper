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
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Threading;

namespace Etherna.CliHelper.Services
{
    /// <summary>
    /// The <see cref="IIoService"/> on the system console. The output is written to the standard output, and the
    /// errors to the standard error, so a redirected or piped output carries no error. The errors are in dark red
    /// on a terminal, while the standard output is not redirected: the console sets its colors through it.
    /// A colored value is written in its exact color where the terminal declares it can (<c>COLORTERM</c> set to
    /// <c>truecolor</c> or <c>24bit</c>, or a Windows console interpreting the virtual terminal sequences), in the
    /// nearest of the 256 colors where <c>TERM</c> names them, and in the nearest <see cref="ConsoleColor"/>
    /// elsewhere. It is written in no color on a redirected output, and when <c>NO_COLOR</c> is set or
    /// <c>TERM</c> is <c>dumb</c>.
    /// A key is read waiting for the token it is given, which <see cref="Console.ReadKey()"/> takes none of: the
    /// key is awaited polling the console.
    /// The successes are in dark green, as the errors are in dark red, and an exception is written on the
    /// standard error, uncolored. A progress rewrites its line in place on a terminal, cut to its width, and the
    /// next write of any kind closes the line, leaving the last progress on it; on a redirected output each
    /// progress is a line, so a log keeps them all. The open progress line and the lock serializing the writes
    /// are of the instance: the container of <see cref="ServiceCollectionExtensions.AddCliHelper{TIoService}"/>
    /// holds a single one.
    /// A write that doesn't say whether it starts with the time stamp follows
    /// <see cref="IoServiceOptions.IsTimeStampAdded"/>, stamping a value that starts a line of its stream, the
    /// standard output or the standard error, and not one continuing the line an earlier write on that stream left
    /// open. A progress is a line of its own: it ends the line an earlier write left open.
    /// </summary>
    public class ConsoleIoService : IIoService
    {
        // Consts.
        // .NET sets the console colors writing on the standard output, and only while it isn't redirected: with
        // the output redirected, the errors still reach the terminal through the standard error, uncolored.
        private const ConsoleColor ErrorForegroundColor = ConsoleColor.DarkRed;
        private const ConsoleColor SuccessForegroundColor = ConsoleColor.DarkGreen;

        // Fields.
        private static readonly Lazy<ConsoleColorDepth> colorDepth = new(() => GetColorDepth(
            Console.IsOutputRedirected,
            Environment.GetEnvironmentVariable,
            OperatingSystem.IsWindows(),
            () => OperatingSystem.IsWindows() && NativeMethods.IsVirtualTerminalEnabled()));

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

        private readonly Func<int> getWindowWidth;
        private bool isErrorLineOpen; //whether the last write on the standard error left its line open
        private bool isOutputLineOpen; //whether the last write on the standard output left its line open, a progress apart
        private readonly bool isOutputRedirected;
        private static readonly TimeSpan keyPollInterval = TimeSpan.FromMilliseconds(50);
        private readonly IoServiceOptions options;
        private int? progressLength; //the length of the progress line open on the terminal, null with none open

        // A progress can be written by a task in the background while the run writes its lines: the writes are
        // serialized, so that one never splits a colored write or the closing of the progress line.
        private readonly object writeLock = new();

        // Constructors.
        /// <summary>
        /// Create the io service on the system console, with the default options: a write starts with the time
        /// stamp only when it asks for it.
        /// </summary>
        public ConsoleIoService()
            : this(new IoServiceOptions())
        { }

        /// <summary>
        /// Create the io service on the system console, with its options. The container of
        /// <see cref="ServiceCollectionExtensions.AddCliHelper{TIoService}"/> creates it with this constructor,
        /// giving it the options registered there.
        /// </summary>
        /// <param name="options">The options of the io service</param>
        public ConsoleIoService(IoServiceOptions options)
            : this(options, Console.IsOutputRedirected, () => Console.WindowWidth)
        { }

        /// <summary>
        /// Create the io service on the system console, with its options and the terminal it writes the progress
        /// on.
        /// </summary>
        /// <param name="options">The options of the io service</param>
        /// <param name="isOutputRedirected">Whether the standard output is redirected</param>
        /// <param name="getWindowWidth">Reads the width of the terminal, in columns</param>
        internal ConsoleIoService(IoServiceOptions options, bool isOutputRedirected, Func<int> getWindowWidth)
        {
            ArgumentNullException.ThrowIfNull(options);

            this.getWindowWidth = getWindowWidth;
            this.isOutputRedirected = isOutputRedirected;
            this.options = options;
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
        /// <summary>
        /// Read the next key pressed by the user, echoed on the console. While the token can be canceled, the
        /// console is polled for the key, since <see cref="Console.ReadKey()"/> takes no token.
        /// </summary>
        /// <param name="cancellationToken">Stops the wait for the key, like the token of the run a command
        /// asks it in</param>
        /// <returns>The pressed key</returns>
        /// <exception cref="InvalidOperationException">The input is redirected, so it has no keys</exception>
        /// <exception cref="OperationCanceledException">The token is canceled before a key is
        /// pressed</exception>
        public ConsoleKeyInfo ReadKey(CancellationToken cancellationToken = default) =>
            ReadKey(Console.IsInputRedirected, () => Console.KeyAvailable, () => Console.ReadKey(), cancellationToken);

        /// <inheritdoc />
        public string? ReadLine() => Console.ReadLine();

        /// <inheritdoc />
        public void Write(string? value) =>
            WriteOnStream(false, value, null, null, false);

        /// <inheritdoc />
        public void Write(string? value, bool addTimeStamp) =>
            WriteOnStream(false, value, addTimeStamp, null, false);

        /// <summary>
        /// Write a value to the standard output in a color, as the terminal can show it: see
        /// <see cref="ConsoleIoService"/>. It is never stamped.
        /// </summary>
        /// <param name="value">The value to write</param>
        /// <param name="foregroundColor">The color of the value. Its alpha is ignored</param>
        public void Write(string? value, Color foregroundColor)
        {
            lock (writeLock)
            {
                CloseProgress();
                switch (colorDepth.Value)
                {
                    case ConsoleColorDepth.TrueColor:
                        Console.Write(string.Create(
                            CultureInfo.InvariantCulture,
                            $"\u001b[38;2;{foregroundColor.R};{foregroundColor.G};{foregroundColor.B}m{value}\u001b[39m"));
                        break;
                    case ConsoleColorDepth.Palette256:
                        Console.Write(string.Create(
                            CultureInfo.InvariantCulture,
                            $"\u001b[38;5;{GetPalette256Index(foregroundColor)}m{value}\u001b[39m"));
                        break;
                    case ConsoleColorDepth.Palette16:
                        Console.ForegroundColor = GetNearestConsoleColor(foregroundColor);
                        Console.Write(value);
                        Console.ResetColor();
                        break;
                    default:
                        Console.Write(value);
                        break;
                }
                isOutputLineOpen = IsLineLeftOpen(value, isOutputLineOpen);
            }
        }

        /// <inheritdoc />
        public void WriteError(string value) =>
            WriteOnStream(true, value, null, ErrorForegroundColor, false);

        /// <inheritdoc />
        public void WriteError(string value, bool addTimeStamp) =>
            WriteOnStream(true, value, addTimeStamp, ErrorForegroundColor, false);

        /// <inheritdoc />
        public void WriteErrorLine(string value) =>
            WriteOnStream(true, value, null, ErrorForegroundColor, true);

        /// <inheritdoc />
        public void WriteErrorLine(string value, bool addTimeStamp) =>
            WriteOnStream(true, value, addTimeStamp, ErrorForegroundColor, true);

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
                CloseProgress();
                Console.Error.WriteLine($"{exception.GetType().Name}: {exception.Message}");
                isErrorLineOpen = false;
            }
        }

        /// <inheritdoc />
        public void WriteLine(string? value = null) =>
            WriteOnStream(false, value, null, null, true);

        /// <inheritdoc />
        public void WriteLine(string? value, bool addTimeStamp) =>
            WriteOnStream(false, value, addTimeStamp, null, true);

        /// <summary>
        /// Write the progress of a long task. On a terminal it replaces the progress written before on the same
        /// line, which it takes from its start: it is cut to the width of the terminal, since a line wrapping on
        /// more rows can't be rewritten, and spaces cover what the previous progress leaves. The next write of
        /// any kind ends the line, leaving the last progress on it. On a redirected output each progress is
        /// written as a line. A progress is a line of its own: the line an earlier write left open is ended
        /// first, and it starts with the time stamp when the io service adds it by default.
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
                if (isOutputLineOpen)
                {
                    Console.WriteLine();
                    isOutputLineOpen = false;
                }

                if (addTimeStamp)
                    value = AddTimeStamp(value);

                if (isOutputRedirected)
                {
                    Console.WriteLine(value);
                    return;
                }

                //the last column is left free: a terminal can wrap a line filling it
                var windowWidth = getWindowWidth();
                var shownValue = windowWidth > 1 && value.Length >= windowWidth ? value[..(windowWidth - 1)] : value;
                Console.Write("\r" + shownValue + new string(' ', Math.Max(0, (progressLength ?? 0) - shownValue.Length)));
                progressLength = shownValue.Length;
            }
        }

        /// <summary>
        /// Write a success to the standard output, in dark green while the output isn't redirected, starting with
        /// the time stamp as the io service does by default: see <see cref="ConsoleIoService"/>.
        /// </summary>
        /// <param name="value">The success to write</param>
        public void WriteSuccess(string value) =>
            WriteOnStream(false, value, null, SuccessForegroundColor, false);

        /// <summary>
        /// Write a success to the standard output, in dark green while the output isn't redirected, starting with
        /// the time stamp when asked: see <see cref="WriteLine(string?, bool)"/>.
        /// </summary>
        /// <param name="value">The success to write</param>
        /// <param name="addTimeStamp">Whether the success starts with the time stamp</param>
        public void WriteSuccess(string value, bool addTimeStamp) =>
            WriteOnStream(false, value, addTimeStamp, SuccessForegroundColor, false);

        /// <summary>
        /// Write a success to the standard output, in dark green while the output isn't redirected, followed by a
        /// line terminator, and starting with the time stamp as the io service does by default: see
        /// <see cref="ConsoleIoService"/>.
        /// </summary>
        /// <param name="value">The success to write</param>
        public void WriteSuccessLine(string value) =>
            WriteOnStream(false, value, null, SuccessForegroundColor, true);

        /// <summary>
        /// Write a success to the standard output, in dark green while the output isn't redirected, followed by a
        /// line terminator, and starting with the time stamp when asked: see
        /// <see cref="WriteLine(string?, bool)"/>.
        /// </summary>
        /// <param name="value">The success to write</param>
        /// <param name="addTimeStamp">Whether the line starts with the time stamp</param>
        public void WriteSuccessLine(string value, bool addTimeStamp) =>
            WriteOnStream(false, value, addTimeStamp, SuccessForegroundColor, true);

        // Helpers.
        /// <summary>
        /// Get the colors the console shows. The terms on which .NET colors the console through
        /// <see cref="Console.ForegroundColor"/> hold for the sequences written here too: no color on a redirected
        /// output unless DOTNET_SYSTEM_CONSOLE_ALLOW_ANSI_COLOR_REDIRECTION asks for it, and none when NO_COLOR is
        /// set (https://no-color.org), whatever its value.
        /// </summary>
        /// <param name="isOutputRedirected">Whether the standard output is redirected</param>
        /// <param name="getEnvironmentVariable">Reads an environment variable, null when it is not set</param>
        /// <param name="isWindows">Whether the process runs on Windows</param>
        /// <param name="isVirtualTerminalEnabled">Reads whether the Windows console interprets the virtual
        /// terminal sequences</param>
        internal static ConsoleColorDepth GetColorDepth(
            bool isOutputRedirected,
            Func<string, string?> getEnvironmentVariable,
            bool isWindows,
            Func<bool> isVirtualTerminalEnabled)
        {
            var isColorShown = isOutputRedirected
                ? getEnvironmentVariable("DOTNET_SYSTEM_CONSOLE_ALLOW_ANSI_COLOR_REDIRECTION") is { } allowRedirection &&
                  (allowRedirection == "1" || allowRedirection.Equals("true", StringComparison.OrdinalIgnoreCase))
                : getEnvironmentVariable("NO_COLOR") is null;
            var term = getEnvironmentVariable("TERM");
            if (!isColorShown || term == "dumb")
                return ConsoleColorDepth.None;

            if (isWindows)
                return isVirtualTerminalEnabled() ? ConsoleColorDepth.TrueColor : ConsoleColorDepth.Palette16;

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

        private static string AddTimeStamp(string? value) =>
            string.Create(CultureInfo.InvariantCulture, $"[{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss.fff}] {value}");

        /// <summary>
        /// End the progress line open on the terminal, leaving the last progress on it, so that the next write
        /// starts on a new line. Called holding the write lock.
        /// </summary>
        private void CloseProgress()
        {
            if (progressLength is null)
                return;

            Console.WriteLine();
            progressLength = null;
        }

        private static int GetSquaredDistance(Color color, Color otherColor) =>
            (color.R - otherColor.R) * (color.R - otherColor.R) +
            (color.G - otherColor.G) * (color.G - otherColor.G) +
            (color.B - otherColor.B) * (color.B - otherColor.B);

        /// <summary>
        /// Whether a line is left open after writing a value without a line terminator: a value ending with one
        /// closes it, and an empty one leaves it as it was.
        /// </summary>
        private static bool IsLineLeftOpen(string? value, bool wasLineOpen) =>
            string.IsNullOrEmpty(value) ? wasLineOpen : !value.EndsWith('\n');

        /// <summary>
        /// Write a value on the standard output or error, ending the progress line first. With no time stamp asked
        /// or refused, the value starts with it when the io service adds it by default, it has something to write,
        /// and its stream has no line left open by an earlier write. Called for every write but the progress, the
        /// colored one and the exception.
        /// </summary>
        /// <param name="isError">Whether the value is written on the standard error</param>
        /// <param name="value">The value to write</param>
        /// <param name="addTimeStamp">Whether the value starts with the time stamp, null to follow the default</param>
        /// <param name="foregroundColor">The color of the value, null for the color of the terminal</param>
        /// <param name="isLineEnded">Whether the value is followed by a line terminator</param>
        private void WriteOnStream(
            bool isError,
            string? value,
            bool? addTimeStamp,
            ConsoleColor? foregroundColor,
            bool isLineEnded)
        {
            lock (writeLock)
            {
                CloseProgress();

                ref var isLineOpen = ref isError ? ref isErrorLineOpen : ref isOutputLineOpen;
                if (addTimeStamp ?? (options.IsTimeStampAdded && !isLineOpen && !string.IsNullOrEmpty(value)))
                    value = AddTimeStamp(value);

                var writer = isError ? Console.Error : Console.Out;
                if (foregroundColor is not null)
                    Console.ForegroundColor = foregroundColor.Value;
                if (isLineEnded)
                    writer.WriteLine(value);
                else
                    writer.Write(value);
                if (foregroundColor is not null)
                    Console.ResetColor();

                isLineOpen = !isLineEnded && IsLineLeftOpen(value, isLineOpen);
            }
        }
    }
}
