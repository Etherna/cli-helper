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

using System.Drawing;

namespace Etherna.CliHelper.Commands
{
    /// <summary>
    /// The colors of the help: its title, the section headers, and the names the user types. The rest of the help
    /// is in the color of the terminal. A property left out keeps its default color, and a null one writes its
    /// text in the color of the terminal. The io service shows the colors only where the output does, see
    /// <see cref="Services.ConsoleIoService"/>.
    /// </summary>
    public sealed class HelpColors
    {
        // Fields.
        private readonly Color? _title;
        private readonly bool isTitleSet;

        // Properties.
        /// <summary>
        /// The colors of the library: the title and the headers the Etherna cyan, and the names amber, of a
        /// luminance that reads on a light background and on a dark one, and of a hue far from the cyan, also for
        /// a color blind user.
        /// </summary>
        public static HelpColors Default { get; } = new();
        /// <summary>
        /// The color of the section headers, like <c>Usage:</c> and <c>Options:</c>. Etherna cyan
        /// #00AABE by default.
        /// </summary>
        public Color? Header { get; init; } = Color.FromArgb(0x00, 0xAA, 0xBE);
        /// <summary>
        /// The color of the names the user types: the sub commands, the aliases and the options. Amber #B87014
        /// by default.
        /// </summary>
        public Color? Name { get; init; } = Color.FromArgb(0xB8, 0x70, 0x14);
        /// <summary>
        /// No color: the whole help in the color of the terminal.
        /// </summary>
        public static HelpColors None { get; } = new() { Header = null, Name = null };
        /// <summary>
        /// The color of the title of the help, the commands path heading it, like <c>tool greet</c>. The color
        /// of <see cref="Header"/> by default, whatever that one is set to.
        /// </summary>
        public Color? Title
        {
            get => isTitleSet ? _title : Header;
            init
            {
                _title = value;
                isTitleSet = true;
            }
        }
    }
}
