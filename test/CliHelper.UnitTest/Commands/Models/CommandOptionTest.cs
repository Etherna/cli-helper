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
        [Theory]
        [InlineData("x")]
        [InlineData("count")]
        [InlineData("file-path")]
        [InlineData("h264")]
        public void ArgNamesAcceptsLowercaseNames(string argName)
        {
            // Action.
            var option = new CommandOption<int>(null, "--times", "Times") { ArgNames = [argName] };

            // Assert.
            Assert.Equal([argName], option.ArgNames);
        }

        [Fact]
        public void ArgNamesRejectsANameCountOtherThanTheArgs()
        {
            // Action and assert.
            var exception = Assert.Throws<ArgumentException>(
                () => new CommandOption<int, int>(null, "--range", "Range") { ArgNames = ["min"] });
            Assert.Equal("Option --range requires 2 args, not 1 arg names", exception.Message);
        }

        [Theory]
        [InlineData("")]
        [InlineData("Count")]
        [InlineData("1st")]
        [InlineData("-count")]
        [InlineData("file_path")]
        [InlineData("file path")]
        public void ArgNamesRejectsInvalidNames(string argName)
        {
            // Action and assert.
            Assert.Throws<ArgumentException>(() => new CommandOption<int>(null, "--times", "Times") { ArgNames = [argName] });
        }

        // A dash followed by a digit is a value, like the negative number -3.
        [Fact]
        public void ConstructorRejectsADigitAsShortName()
        {
            // Action and assert.
            Assert.Throws<ArgumentException>(() => new CommandOption("-1", "--one", "One"));
        }
    }
}
