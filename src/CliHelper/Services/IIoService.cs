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
using System.Threading;

namespace Etherna.CliHelper.Services
{
    /// <summary>
    /// The input and output of the commands. Commands read and write through it in place of the console,
    /// so their io can be redirected.
    /// A long run can write a log through it: its lines can start with a time stamp, the successes are
    /// distinguished as the errors are, an exception follows the error it explains, and a progress takes a line
    /// the next progress replaces. The interface implements what an io service not writing on a terminal needs
    /// of them.
    /// </summary>
    public interface IIoService
    {
        // Methods.
        /// <summary>
        /// Read the next key pressed by the user.
        /// </summary>
        /// <param name="cancellationToken">Stops the wait for the key, like the token of the run a command
        /// asks it in</param>
        /// <returns>The pressed key</returns>
        /// <exception cref="OperationCanceledException">The token is canceled before a key is
        /// pressed</exception>
        ConsoleKeyInfo ReadKey(CancellationToken cancellationToken = default);

        /// <summary>
        /// Read the next line of input.
        /// </summary>
        /// <returns>The line read, or null when no more input is available</returns>
        string? ReadLine();

        /// <summary>
        /// Write a value to the output.
        /// </summary>
        /// <param name="value">The value to write</param>
        void Write(string? value);

        /// <summary>
        /// Write a value to the output, starting with the time stamp when asked: see
        /// <see cref="WriteLine(string?, bool)"/>.
        /// </summary>
        /// <param name="value">The value to write</param>
        /// <param name="addTimeStamp">Whether the value starts with the time stamp</param>
        void Write(string? value, bool addTimeStamp) => Write(addTimeStamp ? AddTimeStamp(value) : value);

        /// <summary>
        /// Write a value to the output in a color, where the output shows colors. By default the value is written
        /// with <see cref="Write(string?)"/>, in no color: an implementation writing on a terminal overrides it.
        /// </summary>
        /// <param name="value">The value to write</param>
        /// <param name="foregroundColor">The color of the value. Its alpha is ignored</param>
        void Write(string? value, Color foregroundColor) => Write(value);

        /// <summary>
        /// Write an error to the output, distinguished from the regular output.
        /// </summary>
        /// <param name="value">The error to write</param>
        void WriteError(string value);

        /// <summary>
        /// Write an error to the output, distinguished from the regular output, starting with the time stamp when
        /// asked: see <see cref="WriteLine(string?, bool)"/>.
        /// </summary>
        /// <param name="value">The error to write</param>
        /// <param name="addTimeStamp">Whether the error starts with the time stamp</param>
        void WriteError(string value, bool addTimeStamp) =>
            WriteError(addTimeStamp ? AddTimeStamp(value) : value);

        /// <summary>
        /// Write an error to the output, distinguished from the regular output, followed by a line terminator.
        /// </summary>
        /// <param name="value">The error to write</param>
        void WriteErrorLine(string value);

        /// <summary>
        /// Write an error to the output, distinguished from the regular output, followed by a line terminator, and
        /// starting with the time stamp when asked: see <see cref="WriteLine(string?, bool)"/>.
        /// </summary>
        /// <param name="value">The error to write</param>
        /// <param name="addTimeStamp">Whether the line starts with the time stamp</param>
        void WriteErrorLine(string value, bool addTimeStamp) =>
            WriteErrorLine(addTimeStamp ? AddTimeStamp(value) : value);

        /// <summary>
        /// Write an exception explaining the error just written, as its type and its message
        /// (<c>InvalidOperationException: message</c>), followed by a line terminator. By default it is written
        /// with <see cref="WriteErrorLine(string)"/>.
        /// </summary>
        /// <param name="exception">The exception to write</param>
        void WriteException(Exception exception)
        {
            ArgumentNullException.ThrowIfNull(exception);

            WriteErrorLine($"{exception.GetType().Name}: {exception.Message}");
        }

        /// <summary>
        /// Write a value to the output, followed by a line terminator.
        /// </summary>
        /// <param name="value">The value to write, or null to write the line terminator alone</param>
        void WriteLine(string? value = null);

        /// <summary>
        /// Write a value to the output, followed by a line terminator, and starting with the time stamp when asked:
        /// the UTC time of the write, as <c>[yyyy-MM-dd HH:mm:ss.fff]</c> followed by a space. The lines of a log
        /// take it, while the help, the messages of the commands and a line ending one started with
        /// <see cref="Write(string?)"/> are written without it.
        /// </summary>
        /// <param name="value">The value to write, or null to write only the time stamp asked and the line
        /// terminator</param>
        /// <param name="addTimeStamp">Whether the line starts with the time stamp</param>
        void WriteLine(string? value, bool addTimeStamp) => WriteLine(addTimeStamp ? AddTimeStamp(value) : value);

        /// <summary>
        /// Write the progress of a long task, on a line of its own that the next progress replaces, where the
        /// output can rewrite a line. The task reports its last state too, like a 100%: the progress is never
        /// completed by itself. By default the progress is written as a line, with
        /// <see cref="WriteLine(string?)"/>, as a log keeps it: an implementation writing on a terminal overrides
        /// it.
        /// </summary>
        /// <param name="value">The progress to write, on a single line</param>
        void WriteProgress(string value) => WriteLine(value);

        /// <summary>
        /// Write the progress of a long task, starting with the time stamp when asked: see
        /// <see cref="WriteProgress(string)"/> and <see cref="WriteLine(string?, bool)"/>.
        /// </summary>
        /// <param name="value">The progress to write, on a single line</param>
        /// <param name="addTimeStamp">Whether the progress starts with the time stamp</param>
        void WriteProgress(string value, bool addTimeStamp) =>
            WriteProgress(addTimeStamp ? AddTimeStamp(value) : value);

        /// <summary>
        /// Write a success to the output, distinguished from the regular output where the output shows colors. By
        /// default it is written with <see cref="Write(string?)"/>.
        /// </summary>
        /// <param name="value">The success to write</param>
        void WriteSuccess(string value) => Write(value);

        /// <summary>
        /// Write a success to the output, starting with the time stamp when asked: see
        /// <see cref="WriteSuccess(string)"/> and <see cref="WriteLine(string?, bool)"/>.
        /// </summary>
        /// <param name="value">The success to write</param>
        /// <param name="addTimeStamp">Whether the success starts with the time stamp</param>
        void WriteSuccess(string value, bool addTimeStamp) =>
            WriteSuccess(addTimeStamp ? AddTimeStamp(value) : value);

        /// <summary>
        /// Write a success to the output, distinguished from the regular output where the output shows colors,
        /// followed by a line terminator. By default it is written with <see cref="WriteLine(string?)"/>.
        /// </summary>
        /// <param name="value">The success to write</param>
        void WriteSuccessLine(string value) => WriteLine(value);

        /// <summary>
        /// Write a success to the output, followed by a line terminator, and starting with the time stamp when
        /// asked: see <see cref="WriteSuccessLine(string)"/> and <see cref="WriteLine(string?, bool)"/>.
        /// </summary>
        /// <param name="value">The success to write</param>
        /// <param name="addTimeStamp">Whether the line starts with the time stamp</param>
        void WriteSuccessLine(string value, bool addTimeStamp) =>
            WriteSuccessLine(addTimeStamp ? AddTimeStamp(value) : value);

        // Helpers.
        private static string AddTimeStamp(string? value) =>
            string.Create(CultureInfo.InvariantCulture, $"[{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss.fff}] {value}");
    }
}
