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
    /// </summary>
    public class ConsoleIoService : IIoService
    {
        // Consts.
        // .NET sets the console colors writing on the standard output, and only while it isn't redirected: with
        // the output redirected, the errors still reach the terminal through the standard error, uncolored.
        private const ConsoleColor ErrorForegroundColor = ConsoleColor.DarkRed;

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

        private static readonly TimeSpan keyPollInterval = TimeSpan.FromMilliseconds(50);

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
        public void Write(string? value) => Console.Write(value);

        /// <summary>
        /// Write a value to the standard output in a color, as the terminal can show it: see
        /// <see cref="ConsoleIoService"/>.
        /// </summary>
        /// <param name="value">The value to write</param>
        /// <param name="foregroundColor">The color of the value. Its alpha is ignored</param>
        public void Write(string? value, Color foregroundColor)
        {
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
        }

        /// <inheritdoc />
        public void WriteError(string value)
        {
            Console.ForegroundColor = ErrorForegroundColor;
            Console.Error.Write(value);
            Console.ResetColor();
        }

        /// <inheritdoc />
        public void WriteErrorLine(string value)
        {
            Console.ForegroundColor = ErrorForegroundColor;
            Console.Error.WriteLine(value);
            Console.ResetColor();
        }

        /// <inheritdoc />
        public void WriteLine(string? value = null) => Console.WriteLine(value);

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

        private static int GetSquaredDistance(Color color, Color otherColor) =>
            (color.R - otherColor.R) * (color.R - otherColor.R) +
            (color.G - otherColor.G) * (color.G - otherColor.G) +
            (color.B - otherColor.B) * (color.B - otherColor.B);
    }
}
