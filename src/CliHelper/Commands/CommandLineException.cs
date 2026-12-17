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

namespace Etherna.CliHelper.Commands
{
    /// <summary>
    /// A mistake of the user in the command line: an unknown command or option, a duplicated option, missing or
    /// not convertible option args, a missing, unexpected or not convertible argument, violated requirements, or
    /// args selecting no command. The message is meant for the user, and starts with the commands path resolved
    /// from the args. A program throws it from its own command too, for a mistake of the args it finds when the
    /// command runs.
    /// </summary>
    public sealed class CommandLineException : Exception
    {
        // Constructors.
        /// <summary>
        /// Create the exception with no message.
        /// </summary>
        public CommandLineException() { }

        /// <summary>
        /// Create the exception with the message for the user.
        /// </summary>
        /// <param name="message">The message for the user</param>
        public CommandLineException(string message)
            : base(message) { }

        /// <summary>
        /// Create the exception with the message for the user, and the exception it comes from, like the one of a
        /// conversion of the application refusing a value.
        /// </summary>
        /// <param name="message">The message for the user</param>
        /// <param name="innerException">The exception it comes from</param>
        public CommandLineException(string message, Exception innerException)
            : base(message, innerException) { }
    }
}
