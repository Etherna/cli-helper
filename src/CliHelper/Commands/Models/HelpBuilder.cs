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

using Etherna.CliHelper.Services;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Etherna.CliHelper.Commands.Models
{
    /// <summary>
    /// Builds the help of a command, knowing what each piece of its text is: its title, a section header, a name
    /// the user types, or plain text. The help is written in the <see cref="HelpColors"/> of the command manager,
    /// which color the title, the headers and the names.
    /// </summary>
    public sealed class HelpBuilder
    {
        // Internal classes.
        private enum TextKind
        {
            Header,
            Name,
            Plain,
            Title
        }

        // Fields.
        private readonly List<(string Text, TextKind Kind)> parts = [];

        // Methods.
        /// <summary>
        /// Append plain text, in the color of the terminal.
        /// </summary>
        /// <param name="value">The text, or null to append nothing</param>
        /// <returns>This builder</returns>
        public HelpBuilder Append(string? value)
        {
            if (!string.IsNullOrEmpty(value))
                parts.Add((value, TextKind.Plain));
            return this;
        }

        /// <summary>
        /// Append a section header, like <c>Options:</c>, in the header color.
        /// </summary>
        /// <param name="value">The header</param>
        /// <returns>This builder</returns>
        public HelpBuilder AppendHeader(string value)
        {
            ArgumentNullException.ThrowIfNull(value);

            parts.Add((value, TextKind.Header));
            return this;
        }

        /// <summary>
        /// Append plain text, in the color of the terminal, followed by a line terminator.
        /// </summary>
        /// <param name="value">The text, or null to append the line terminator alone</param>
        /// <returns>This builder</returns>
        public HelpBuilder AppendLine(string? value = null) =>
            Append(value).Append(Environment.NewLine);

        /// <summary>
        /// Append a name the user types, like a sub command or an option, in the name color.
        /// </summary>
        /// <param name="value">The name</param>
        /// <returns>This builder</returns>
        public HelpBuilder AppendName(string value)
        {
            ArgumentNullException.ThrowIfNull(value);

            parts.Add((value, TextKind.Name));
            return this;
        }

        /// <summary>
        /// The text of the help, with no color.
        /// </summary>
        /// <returns>The text</returns>
        public override string ToString() => string.Concat(parts.Select(p => p.Text));

        // Helpers.
        /// <summary>
        /// Append the title of the help, the commands path heading it, in the title color.
        /// </summary>
        internal HelpBuilder AppendTitle(string value)
        {
            parts.Add((value, TextKind.Title));
            return this;
        }

        /// <summary>
        /// Write the help on an io service as data of the program, the output asked with <c>--help</c>, coloring
        /// the title, the headers and the names. The data are never stamped.
        /// </summary>
        internal void WriteTo(IIoService ioService, HelpColors colors)
        {
            foreach (var (text, kind) in parts)
            {
                var color = kind switch
                {
                    TextKind.Header => colors.Header,
                    TextKind.Name => colors.Name,
                    TextKind.Title => colors.Title,
                    _ => null
                };

                if (color is null)
                    ioService.WriteData(text);
                else
                    ioService.WriteData(text, color.Value);
            }
        }
    }
}
