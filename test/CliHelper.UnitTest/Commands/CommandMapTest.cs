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


using Etherna.CliHelper.Commands.Models;
using Etherna.CliHelper.Services;
using Microsoft.Extensions.DependencyInjection;
using System;
using Xunit;

namespace Etherna.CliHelper.Commands
{
    public class CommandMapTest
    {
        // Internal classes.
        [CommandAlias("-r")]
        [CommandDescription("Root with an invalid alias")]
        private sealed class BadRootCommand : CommandBase;

        [CommandDescription("Batches")]
        private sealed class BatchCommand : CommandBase;

        [CommandAlias("-x")]
        [CommandDescription("Alias starting with a dash")]
        private sealed class DashCommand : CommandBase;

        [CommandAlias("ls")]
        [CommandDescription("Alias of list")]
        private sealed class DirCommand : CommandBase;

        [CommandAlias("")]
        [CommandDescription("Empty alias")]
        private sealed class EmptyCommand : CommandBase;

        [CommandAlias("ls")]
        [CommandDescription("List")]
        private sealed class ListCommand : CommandBase;

        [CommandDescription("Name of an alias of list")]
        private sealed class LsCommand : CommandBase;

        private static class OtherCommands
        {
            [CommandDescription("Another list")]
            public sealed class ListCommand : CommandBase;

            [CommandDescription("Another ls")]
            public sealed class LsCommand : CommandBase;
        }

        [CommandDescription("Pins")]
        private sealed class PinCommand : CommandBase;

        private sealed class PlainCommand : CommandBase;

        [CommandDescription("Root")]
        private sealed class RootCommand : CommandBase;

        [CommandAlias("self")]
        [CommandDescription("Alias equal to its name")]
        private sealed class SelfCommand : CommandBase;

        [CommandAlias("list")]
        [CommandDescription("Alias equal to the name of list")]
        private sealed class ShowCommand : CommandBase;

        [CommandAlias("a b")]
        [CommandDescription("Alias with a space")]
        private sealed class SpaceCommand : CommandBase;

        [CommandAlias("tw")]
        [CommandAlias("tw")]
        [CommandDescription("Alias declared twice")]
        private sealed class TwiceCommand : CommandBase;

        [CommandDescription("""
            Description
            on two lines
            """)]
        private sealed class TwoLinesCommand : CommandBase;

        [CommandAlias("Up")]
        [CommandDescription("Uppercase alias")]
        private sealed class UpperCommand : CommandBase;

        // Tests.
        // Names and aliases are verified among the sub commands of the same command only.
        [Fact]
        public void AddCommandAcceptsANameUsedUnderAnotherCommand()
        {
            // Setup.
            var services = new ServiceCollection();

            // Action.
            var exception = Record.Exception(() => services.AddCliHelper(new ConsoleIoService())
                .AddCommand<RootCommand>(root => root
                    .AddCommand<ListCommand>()                       //root list, alias ls
                    .AddCommand<BatchCommand>(batch => batch
                        .AddCommand<LsCommand>())                    //root batch ls
                    .AddCommand<PinCommand>(pin => pin
                        .AddCommand<OtherCommands.LsCommand>()       //root pin ls
                        .AddCommand<OtherCommands.ListCommand>()))); //root pin list

            // Assert.
            Assert.Null(exception);
        }

        [Fact]
        public void AddCommandRejectsACommandDeclaringNoDescription()
        {
            // Setup.
            var configuration = new ServiceCollection().AddCliHelper(new ConsoleIoService());

            // Action and assert.
            var exception = Assert.Throws<InvalidOperationException>(
                () => configuration.AddCommand<RootCommand>(root => root.AddCommand<PlainCommand>()));
            Assert.Equal(
                "Command 'root plain' declares no description: add [CommandDescription(\"...\")] to PlainCommand",
                exception.Message);
        }

        // The description is also the line of the command in the help of its parent.
        [Fact]
        public void AddCommandRejectsADescriptionOfMoreThanOneLine()
        {
            // Setup.
            var configuration = new ServiceCollection().AddCliHelper(new ConsoleIoService());

            // Action and assert.
            var exception = Assert.Throws<InvalidOperationException>(
                () => configuration.AddCommand<RootCommand>(root => root.AddCommand<TwoLinesCommand>()));
            Assert.Equal(
                "Command 'root twolines' declares a description of more than one line: keep one, and move the rest to [CommandDescription(\"...\", Details = \"...\")] on TwoLinesCommand",
                exception.Message);
        }

        [Fact]
        public void AddCommandRejectsAnInvalidAliasOfARootCommand()
        {
            // Setup.
            var configuration = new ServiceCollection().AddCliHelper(new ConsoleIoService());

            // Action and assert.
            var exception = Assert.Throws<InvalidOperationException>(() => configuration.AddCommand<BadRootCommand>());
            Assert.Equal(
                "Alias '-r' of command 'badroot' is not valid: use lowercase letters, digits and dashes, not starting with a dash",
                exception.Message);
        }

        [Theory]
        [InlineData("dash", "-x")]
        [InlineData("empty", "")]
        [InlineData("space", "a b")]
        [InlineData("upper", "Up")]
        public void AddCommandRejectsInvalidAliases(string command, string expectedAlias)
        {
            // Setup.
            var configuration = new ServiceCollection().AddCliHelper(new ConsoleIoService());
            Action<ICommandManagerConfiguration> addSubCommands = command switch
            {
                "dash" => root => root.AddCommand<DashCommand>(),
                "empty" => root => root.AddCommand<EmptyCommand>(),
                "space" => root => root.AddCommand<SpaceCommand>(),
                "upper" => root => root.AddCommand<UpperCommand>(),
                _ => throw new ArgumentOutOfRangeException(nameof(command))
            };

            // Action and assert.
            var exception = Assert.Throws<InvalidOperationException>(
                () => configuration.AddCommand<RootCommand>(addSubCommands));
            Assert.Equal(
                $"Alias '{expectedAlias}' of command 'root {command}' is not valid: use lowercase letters, digits and dashes, not starting with a dash",
                exception.Message);
        }

        // Every name and alias selects one command among its siblings.
        [Theory]
        [InlineData("self", "Command 'root self' declares 'self' more than once, as its name or an alias")]
        [InlineData("twice", "Command 'root twice' declares 'tw' more than once, as its name or an alias")]
        [InlineData("show", "Name or alias 'list' of command 'root show' is already used by command 'root list'")]
        [InlineData("ls", "Name or alias 'ls' of command 'root ls' is already used by command 'root list'")]
        [InlineData("dir", "Name or alias 'ls' of command 'root dir' is already used by command 'root list'")]
        [InlineData("other-list", "Name or alias 'list' of command 'root list' is already used by command 'root list'")]
        public void AddCommandRejectsNamesSelectingTwoCommands(string command, string expectedMessage)
        {
            // Setup.
            var configuration = new ServiceCollection().AddCliHelper(new ConsoleIoService());
            Action<ICommandManagerConfiguration> addSubCommands = command switch
            {
                "dir" => root => root.AddCommand<ListCommand>().AddCommand<DirCommand>(),
                "ls" => root => root.AddCommand<ListCommand>().AddCommand<LsCommand>(),
                "other-list" => root => root.AddCommand<ListCommand>().AddCommand<OtherCommands.ListCommand>(),
                "self" => root => root.AddCommand<SelfCommand>(),
                "show" => root => root.AddCommand<ListCommand>().AddCommand<ShowCommand>(),
                "twice" => root => root.AddCommand<TwiceCommand>(),
                _ => throw new ArgumentOutOfRangeException(nameof(command))
            };

            // Action and assert.
            var exception = Assert.Throws<InvalidOperationException>(
                () => configuration.AddCommand<RootCommand>(addSubCommands));
            Assert.Equal(expectedMessage, exception.Message);
        }

        [Fact]
        public void ParseRejectsACommandOutOfItsSubTree()
        {
            // Setup.
            var batchConfiguration = BuildBatchConfiguration();

            // Action and assert.
            var exception = Assert.Throws<InvalidOperationException>(
                () => batchConfiguration.Parse<PinCommand>([]));
            Assert.Equal(
                "Command type PinCommand is neither command 'root batch' nor one of the commands below it",
                exception.Message);
        }

        [Fact]
        public void ParseStartsFromACommandOfItsSubTree()
        {
            // Setup.
            var batchConfiguration = BuildBatchConfiguration();

            // Action.
            var fromBatch = batchConfiguration.Parse<BatchCommand>(["ls"]);
            var fromLs = batchConfiguration.Parse<LsCommand>([]);

            // Assert.
            Assert.Equal([typeof(BatchCommand), typeof(LsCommand)], fromBatch.CommandPathTypes);
            Assert.Equal([typeof(LsCommand)], fromLs.CommandPathTypes);
        }

        // Helpers.
        // The configuration of the sub commands of a command is its map: root batch, with ls below it.
        private static ICommandManagerConfiguration BuildBatchConfiguration()
        {
            ICommandManagerConfiguration batchConfiguration = null!;
            new ServiceCollection().AddCliHelper(new ConsoleIoService())
                .AddCommand<RootCommand>(root => root
                    .AddCommand<BatchCommand>(batch =>
                    {
                        batchConfiguration = batch;
                        batch.AddCommand<LsCommand>();
                    })
                    .AddCommand<PinCommand>());

            return batchConfiguration;
        }
    }
}
