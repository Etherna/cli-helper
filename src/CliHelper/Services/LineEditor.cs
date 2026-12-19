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
using System.Globalization;

namespace Etherna.CliHelper.Services
{
    /// <summary>
    /// The line of text a user types in answer to a question, edited by the keys it is given one at a time. The
    /// cursor moves by the characters the user sees, so one made of more chars, like an emoji, is crossed and
    /// removed whole.
    /// </summary>
    internal sealed class LineEditor
    {
        // Properties.
        /// <summary>
        /// The index in the text where the next character goes.
        /// </summary>
        public int CursorIndex { get; private set; }

        /// <summary>
        /// Whether the line is over: Enter is pressed, or the key ending the input.
        /// </summary>
        public bool IsEnded { get; private set; }

        /// <summary>
        /// Whether the line is over with the key ending the input, pressed with no text: there is no line.
        /// </summary>
        public bool IsInputEnded { get; private set; }

        public string Text { get; private set; } = "";

        // Methods.
        /// <summary>
        /// Press a key on the line. A key neither editing the line nor giving a character is ignored.
        /// </summary>
        /// <param name="key">The key pressed</param>
        public void Press(ConsoleKeyInfo key)
        {
            switch (key)
            {
                case { Key: ConsoleKey.Enter }:
                    IsEnded = true;
                    break;

                //Ctrl+D, and Ctrl+Z on Windows
                case { KeyChar: '\u0004' or '\u001a' }:
                    IsEnded = true;
                    IsInputEnded = Text.Length == 0;
                    break;

                case { Key: ConsoleKey.Backspace }:
                    var previousIndex = GetPreviousIndex();
                    Text = Text.Remove(previousIndex, CursorIndex - previousIndex);
                    CursorIndex = previousIndex;
                    break;

                case { Key: ConsoleKey.Delete }:
                    Text = Text.Remove(CursorIndex, GetNextIndex() - CursorIndex);
                    break;

                case { Key: ConsoleKey.End }:
                    CursorIndex = Text.Length;
                    break;

                case { Key: ConsoleKey.Home }:
                    CursorIndex = 0;
                    break;

                case { Key: ConsoleKey.LeftArrow }:
                    CursorIndex = GetPreviousIndex();
                    break;

                case { Key: ConsoleKey.RightArrow }:
                    CursorIndex = GetNextIndex();
                    break;

                case { KeyChar: var keyChar } when keyChar == '\t' || !char.IsControl(keyChar):
                    Text = Text.Insert(CursorIndex, keyChar.ToString());
                    CursorIndex++;
                    break;
            }
        }

        // Helpers.
        private int GetNextIndex() =>
            CursorIndex + StringInfo.GetNextTextElementLength(Text, CursorIndex);

        private int GetPreviousIndex() =>
            Array.FindLast(StringInfo.ParseCombiningCharacters(Text), i => i < CursorIndex);
    }
}
