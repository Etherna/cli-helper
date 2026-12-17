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

namespace Etherna.CliHelper.Commands.Models
{
    public class CommandOptionTest
    {
        // Tests.
        // A dash followed by a digit is a value, like the negative number -3.
        [Fact]
        public void ConstructorRejectsADigitAsShortName()
        {
            // Action and assert.
            Assert.Throws<ArgumentException>(() => new CommandOption("-1", "--one", "One"));
        }

        [Theory]
        [InlineData("x")]
        [InlineData("count")]
        [InlineData("file-path")]
        [InlineData("h264")]
        public void ValueNameAcceptsLowercaseNames(string valueName)
        {
            // Action.
            var option = new CommandOption<int>(null, "--times", "Times") { ValueName = valueName };

            // Assert.
            Assert.Equal(valueName, option.ValueName);
        }

        [Theory]
        [InlineData("")]
        [InlineData("Count")]
        [InlineData("1st")]
        [InlineData("-count")]
        [InlineData("file_path")]
        [InlineData("file path")]
        public void ValueNameRejectsInvalidNames(string valueName)
        {
            // Action and assert.
            Assert.Throws<ArgumentException>(() => new CommandOption<int>(null, "--times", "Times") { ValueName = valueName });
        }

        // The help and the errors read the names of the args.
        [Fact]
        public void ValueNamesNameTheArgsInTheirOrder()
        {
            // Action.
            var two = new CommandOption<int, int>(null, "--two", "Two") { ValueNames = ("a", "b") };
            var three = new CommandOption<int, int, int>(null, "--three", "Three") { ValueNames = ("a", "b", "c") };
            var four = new CommandOption<int, int, int, int>(null, "--four", "Four") { ValueNames = ("a", "b", "c", "d") };
            var five = new CommandOption<int, int, int, int, int>(null, "--five", "Five")
            {
                ValueNames = ("a", "b", "c", "d", "e")
            };

            // Assert.
            Assert.Equal(("a", "b"), two.ValueNames);
            Assert.Equal(["a", "b"], two.ArgNames);
            Assert.Equal(("a", "b", "c"), three.ValueNames);
            Assert.Equal(["a", "b", "c"], three.ArgNames);
            Assert.Equal(("a", "b", "c", "d"), four.ValueNames);
            Assert.Equal(["a", "b", "c", "d"], four.ArgNames);
            Assert.Equal(("a", "b", "c", "d", "e"), five.ValueNames);
            Assert.Equal(["a", "b", "c", "d", "e"], five.ArgNames);
        }
    }
}
