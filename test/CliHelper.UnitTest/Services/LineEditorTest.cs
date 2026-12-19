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
using Xunit;

namespace Etherna.CliHelper.Services
{
    public sealed class LineEditorTest
    {
        // Data.
        public static TheoryData<ConsoleKeyInfo[], string, int> KeysAndTheirText => new()
        {
            { [Key('a'), Key('b')], "ab", 2 },
            { [Key('a'), Key('\t'), Key('b')], "a\tb", 3 },
            { [Key('a'), Key('@', ConsoleKey.Q, ConsoleModifiers.Control | ConsoleModifiers.Alt)], "a@", 2 },          //typed with AltGr
            { [Key('a'), Key('\u0015', ConsoleKey.U, ConsoleModifiers.Control), Key('\u001b', ConsoleKey.Escape), Key('\0', ConsoleKey.UpArrow)], "a", 1 },
            { [Key('a'), Key('c'), Key('\0', ConsoleKey.LeftArrow), Key('b')], "abc", 2 },
            { [Key('b'), Key('\0', ConsoleKey.Home), Key('a'), Key('\0', ConsoleKey.End), Key('c')], "abc", 3 },
            { [Key('a'), Key('b'), Key('\0', ConsoleKey.Home), Key('\0', ConsoleKey.RightArrow), Key('\0', ConsoleKey.Delete)], "a", 1 },
            { [Key('a'), Key('b'), Key('\0', ConsoleKey.LeftArrow), Key('\u007f', ConsoleKey.Backspace)], "b", 0 },
            { [Key('\0', ConsoleKey.LeftArrow), Key('\0', ConsoleKey.RightArrow), Key('\u007f', ConsoleKey.Backspace), Key('\0', ConsoleKey.Delete)], "", 0 },

            //an emoji is two chars, crossed and removed whole
            { [Key('a'), Key('\ud83d'), Key('\ude00'), Key('\u007f', ConsoleKey.Backspace)], "a", 1 },
            { [Key('\ud83d'), Key('\ude00'), Key('\0', ConsoleKey.LeftArrow), Key('a'), Key('\0', ConsoleKey.RightArrow)], "a\ud83d\ude00", 3 },
            { [Key('\ud83d'), Key('\ude00'), Key('\0', ConsoleKey.Home), Key('\0', ConsoleKey.Delete)], "", 0 }
        };

        // Tests.
        [Theory]
        [MemberData(nameof(KeysAndTheirText))]
        public void PressEditsTheText(ConsoleKeyInfo[] keys, string expectedText, int expectedCursorIndex)
        {
            // Setup.
            var editor = new LineEditor();

            // Action.
            foreach (var key in keys)
                editor.Press(key);

            // Assert.
            Assert.Equal((expectedText, expectedCursorIndex), (editor.Text, editor.CursorIndex));
            Assert.False(editor.IsEnded);
        }

        [Theory]
        [InlineData("a", '\r', ConsoleKey.Enter, false)]
        [InlineData("", '\r', ConsoleKey.Enter, false)]
        [InlineData("a", '\u0004', ConsoleKey.D, false)] //the text typed is the last line
        [InlineData("", '\u0004', ConsoleKey.D, true)]
        [InlineData("", '\u001a', ConsoleKey.Z, true)]
        public void PressEndsTheLine(string text, char keyChar, ConsoleKey consoleKey, bool expectedIsInputEnded)
        {
            // Setup.
            var editor = new LineEditor();
            foreach (var c in text)
                editor.Press(Key(c));

            // Action.
            editor.Press(Key(keyChar, consoleKey));

            // Assert.
            Assert.True(editor.IsEnded);
            Assert.Equal(expectedIsInputEnded, editor.IsInputEnded);
            Assert.Equal(text, editor.Text);
        }

        // Helpers.
        private static ConsoleKeyInfo Key(char keyChar, ConsoleKey key = ConsoleKey.None, ConsoleModifiers modifiers = ConsoleModifiers.None) =>
            new(
                keyChar,
                key,
                modifiers.HasFlag(ConsoleModifiers.Shift),
                modifiers.HasFlag(ConsoleModifiers.Alt),
                modifiers.HasFlag(ConsoleModifiers.Control));
    }
}
