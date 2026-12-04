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
    public class CommandArgumentTest
    {
        // Tests.
        [Theory]
        [InlineData("N")]
        [InlineData("OUTPUT_DIR")]
        [InlineData("FILE2")]
        public void ConstructorAcceptsUppercaseNames(string name)
        {
            // Action.
            var argument = new CommandArgument<int>(name, "Description");

            // Assert.
            Assert.Equal(name, argument.Name);
            Assert.Equal(typeof(int), argument.ValueType);
            Assert.False(argument.IsOptional);
            Assert.False(argument.IsVariadic);
        }

        [Theory]
        [InlineData("")]
        [InlineData("name")]
        [InlineData("Name")]
        [InlineData("1NAME")]
        [InlineData("_NAME")]
        [InlineData("OUTPUT-DIR")]
        [InlineData("OUTPUT DIR")]
        public void ConstructorRejectsInvalidNames(string name)
        {
            // Action and assert.
            Assert.Throws<ArgumentException>(() => new CommandArgument<string>(name, "Description"));
        }

        [Theory]
        [InlineData("x")]
        [InlineData("reference")]
        [InlineData("file-path")]
        [InlineData("h264")]
        public void ValueNameAcceptsLowercaseNames(string valueName)
        {
            // Action.
            var argument = new CommandArgument<string>("NAME", "Description") { ValueName = valueName };

            // Assert.
            Assert.Equal(valueName, argument.ValueName);
        }

        [Theory]
        [InlineData("")]
        [InlineData("Reference")]
        [InlineData("1st")]
        [InlineData("-path")]
        [InlineData("file_path")]
        [InlineData("file path")]
        public void ValueNameRejectsInvalidNames(string valueName)
        {
            // Action and assert.
            Assert.Throws<ArgumentException>(() => new CommandArgument<string>("NAME", "Description") { ValueName = valueName });
        }
    }
}
