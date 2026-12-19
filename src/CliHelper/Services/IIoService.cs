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
using System.Threading;

namespace Etherna.CliHelper.Services
{
    /// <summary>
    /// The input and output of the commands. Commands read and write through it in place of the console,
    /// so their io can be redirected, and the program reacts to the cancel key through it, so a test can press it.
    /// A long run can write a log through it: its lines can start with a time stamp, the successes are
    /// distinguished as the errors are, an exception follows the error it explains, and a progress takes a line
    /// the next progress replaces. The data of the program, like the help, are written apart from the log, through
    /// <see cref="WriteData(string?)"/>, so they can be kept apart from it, as <see cref="ConsoleIoService"/> does
    /// with <see cref="IoServiceOptions.IsLogOnStandardError"/>.
    /// A write asks for the time stamp, or refuses it, through the overloads taking <c>addTimeStamp</c>, while the
    /// overloads without it follow the default of the io service (<see cref="IoServiceOptions.IsTimeStampAdded"/>
    /// for <see cref="ConsoleIoService"/>): the default stamps a value starting a line of its stream, not one
    /// continuing the line an earlier write on that stream left open, nor an empty one. The colored write and the
    /// exception are never stamped.
    /// A program running more tasks at once tells their lines apart with a prefix for each task, which the task
    /// declares once (<see cref="BeginPrefix(string)"/>), and asks a question with the call reading its answer, a
    /// key (<see cref="ReadKey(string, CancellationToken)"/>) or a line of text
    /// (<see cref="ReadLine(string, CancellationToken)"/>), so the io service can keep it in view while the other
    /// tasks write, as <see cref="ConsoleIoService"/> does on a terminal.
    /// </summary>
    public interface IIoService
    {
        // Events.
        /// <summary>
        /// Raised when the user presses the cancel key, Ctrl+C or Ctrl+Break. A handler setting
        /// <see cref="ConsoleCancelEventArgs.Cancel"/> keeps the process running, and can turn the key into the
        /// cancellation of the run, whose token source the application owns.
        /// </summary>
        event ConsoleCancelEventHandler? CancelKeyPress;

        // Methods.
        /// <summary>
        /// Begin the prefix of the lines a task writes, until the returned scope is disposed. Every line the task
        /// writes starts with it, between brackets and after the time stamp (<c>[encode #4] Encoding...</c>): the
        /// lines of the log, the errors, the successes, the exceptions and the progress, and not the data of the
        /// program. The prefix follows the async flow that began it, the calls it makes included, as a logging scope
        /// does: the code writing doesn't know it, and the other tasks don't have it. A prefix begun inside the
        /// scope of another one follows it (<c>[video #4] [encode] ...</c>).
        /// </summary>
        /// <param name="prefix">The prefix, on a single line</param>
        /// <returns>The scope of the prefix, ending it when disposed</returns>
        /// <exception cref="ArgumentException">The prefix is empty, or on more lines</exception>
        IDisposable BeginPrefix(string prefix);

        /// <summary>
        /// Ask a question, and read the key pressed by the user to answer it. The question is a line of the log,
        /// ended by the answer, and the io service knows it waits, to keep it in view while the other tasks write.
        /// A question asked while another one waits is asked after it.
        /// </summary>
        /// <param name="question">The question, which the answer follows on its line</param>
        /// <param name="cancellationToken">Stops the wait for the key, like the token of the run a command
        /// asks it in</param>
        /// <returns>The pressed key</returns>
        /// <exception cref="OperationCanceledException">The token is canceled before a key is
        /// pressed</exception>
        ConsoleKeyInfo ReadKey(string question, CancellationToken cancellationToken = default);

        /// <summary>
        /// Ask a question, and read the line of text the user answers it with. The question is a line of the log,
        /// ended by the answer, and the io service knows it waits, to keep it in view while the other tasks write.
        /// A question asked while another one waits is asked after it.
        /// </summary>
        /// <param name="question">The question, which the answer follows on its line</param>
        /// <param name="cancellationToken">Stops the wait for the line, like the token of the run a command
        /// asks it in</param>
        /// <returns>The line read, or null when no more input is available</returns>
        /// <exception cref="OperationCanceledException">The token is canceled before the line is
        /// ended</exception>
        string? ReadLine(string question, CancellationToken cancellationToken = default);

        /// <summary>
        /// Write a value to the output, starting with the time stamp as the io service does by default: see
        /// <see cref="IIoService"/>.
        /// </summary>
        /// <param name="value">The value to write</param>
        void Write(string? value);

        /// <summary>
        /// Write a value to the output, starting with the time stamp when asked, whatever the default: see
        /// <see cref="WriteLine(string?, bool)"/>.
        /// </summary>
        /// <param name="value">The value to write</param>
        /// <param name="addTimeStamp">Whether the value starts with the time stamp</param>
        void Write(string? value, bool addTimeStamp);

        /// <summary>
        /// Write a value to the output in a color, where the output shows colors. It is never stamped.
        /// </summary>
        /// <param name="value">The value to write</param>
        /// <param name="foregroundColor">The color of the value. Its alpha is ignored</param>
        void Write(string? value, Color foregroundColor);

        /// <summary>
        /// Write data of the program, like the help asked with <c>--help</c> or a result for a script to read, on
        /// the output of the data, which can be kept apart from the log. They are never stamped.
        /// </summary>
        /// <param name="value">The data to write</param>
        void WriteData(string? value);

        /// <summary>
        /// Write data of the program in a color, where the output of the data shows colors: see
        /// <see cref="WriteData(string?)"/>. They are never stamped.
        /// </summary>
        /// <param name="value">The data to write</param>
        /// <param name="foregroundColor">The color of the data. Its alpha is ignored</param>
        void WriteData(string? value, Color foregroundColor);

        /// <summary>
        /// Write data of the program followed by a line terminator, like a JSON line for each result a script
        /// reads: see <see cref="WriteData(string?)"/>. They are never stamped.
        /// </summary>
        /// <param name="value">The data to write, null for the line terminator alone</param>
        void WriteDataLine(string? value = null);

        /// <summary>
        /// Write an error to the output, distinguished from the regular output, starting with the time stamp as the
        /// io service does by default: see <see cref="IIoService"/>.
        /// </summary>
        /// <param name="value">The error to write</param>
        void WriteError(string value);

        /// <summary>
        /// Write an error to the output, distinguished from the regular output, starting with the time stamp when
        /// asked, whatever the default: see <see cref="WriteLine(string?, bool)"/>.
        /// </summary>
        /// <param name="value">The error to write</param>
        /// <param name="addTimeStamp">Whether the error starts with the time stamp</param>
        void WriteError(string value, bool addTimeStamp);

        /// <summary>
        /// Write an error to the output, distinguished from the regular output, followed by a line terminator, and
        /// starting with the time stamp as the io service does by default: see <see cref="IIoService"/>.
        /// </summary>
        /// <param name="value">The error to write</param>
        void WriteErrorLine(string value);

        /// <summary>
        /// Write an error to the output, distinguished from the regular output, followed by a line terminator, and
        /// starting with the time stamp when asked, whatever the default: see
        /// <see cref="WriteLine(string?, bool)"/>.
        /// </summary>
        /// <param name="value">The error to write</param>
        /// <param name="addTimeStamp">Whether the line starts with the time stamp</param>
        void WriteErrorLine(string value, bool addTimeStamp);

        /// <summary>
        /// Write an exception explaining the error just written, as its type and its message
        /// (<c>InvalidOperationException: message</c>), followed by a line terminator. It is never stamped.
        /// </summary>
        /// <param name="exception">The exception to write</param>
        void WriteException(Exception exception);

        /// <summary>
        /// Write a value to the output, followed by a line terminator, and starting with the time stamp as the io
        /// service does by default: see <see cref="IIoService"/>.
        /// </summary>
        /// <param name="value">The value to write, or null to write the line terminator alone</param>
        void WriteLine(string? value = null);

        /// <summary>
        /// Write a value to the output, followed by a line terminator, and starting with the time stamp when asked,
        /// whatever the default: the UTC time of the write, as <c>[yyyy-MM-dd HH:mm:ss.fff]</c> followed by a
        /// space. The lines of a log take it, while the help, the messages of the commands and a line ending one
        /// started with <see cref="Write(string?)"/> are written without it.
        /// </summary>
        /// <param name="value">The value to write, or null to write only the time stamp asked and the line
        /// terminator</param>
        /// <param name="addTimeStamp">Whether the line starts with the time stamp</param>
        void WriteLine(string? value, bool addTimeStamp);

        /// <summary>
        /// Write the progress of a long task, on a line of its own that the next progress replaces where the
        /// output can rewrite a line, and as a line where it can't, so that a log keeps every progress. The task
        /// reports its last state too, like a 100%: the progress is never completed by itself. It starts with the
        /// time stamp as the io service does by default: see <see cref="IIoService"/>.
        /// </summary>
        /// <param name="value">The progress to write, on a single line</param>
        void WriteProgress(string value);

        /// <summary>
        /// Write the progress of a long task, starting with the time stamp when asked, whatever the default: see
        /// <see cref="WriteProgress(string)"/> and <see cref="WriteLine(string?, bool)"/>.
        /// </summary>
        /// <param name="value">The progress to write, on a single line</param>
        /// <param name="addTimeStamp">Whether the progress starts with the time stamp</param>
        void WriteProgress(string value, bool addTimeStamp);

        /// <summary>
        /// Write a success to the output, distinguished from the regular output where the output shows colors,
        /// starting with the time stamp as the io service does by default: see <see cref="IIoService"/>.
        /// </summary>
        /// <param name="value">The success to write</param>
        void WriteSuccess(string value);

        /// <summary>
        /// Write a success to the output, starting with the time stamp when asked, whatever the default: see
        /// <see cref="WriteSuccess(string)"/> and <see cref="WriteLine(string?, bool)"/>.
        /// </summary>
        /// <param name="value">The success to write</param>
        /// <param name="addTimeStamp">Whether the success starts with the time stamp</param>
        void WriteSuccess(string value, bool addTimeStamp);

        /// <summary>
        /// Write a success to the output, distinguished from the regular output where the output shows colors,
        /// followed by a line terminator, and starting with the time stamp as the io service does by default: see
        /// <see cref="IIoService"/>.
        /// </summary>
        /// <param name="value">The success to write</param>
        void WriteSuccessLine(string value);

        /// <summary>
        /// Write a success to the output, followed by a line terminator, and starting with the time stamp when
        /// asked, whatever the default: see <see cref="WriteSuccessLine(string)"/> and
        /// <see cref="WriteLine(string?, bool)"/>.
        /// </summary>
        /// <param name="value">The success to write</param>
        /// <param name="addTimeStamp">Whether the line starts with the time stamp</param>
        void WriteSuccessLine(string value, bool addTimeStamp);
    }
}
