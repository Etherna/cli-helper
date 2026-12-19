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

using Etherna.CliHelper.Commands;
using Etherna.CliHelper.Commands.Models;
using Etherna.CliHelper.Services;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Drawing;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Etherna.CliHelper
{
    public class ServiceCollectionExtensionsTest
    {
        // Internal classes.
        // The command tree:
        //   tool    writes a line
        private sealed class CapturingIoService : IIoService
        {
            private readonly StringBuilder output = new();

            public event ConsoleCancelEventHandler? CancelKeyPress
            {
                add => throw new NotSupportedException();
                remove => throw new NotSupportedException();
            }

            public string Output => output.ToString();

            public IDisposable BeginPrefix(string prefix) => throw new NotSupportedException();
            public ConsoleKeyInfo ReadKey(string question, CancellationToken cancellationToken = default) => throw new NotSupportedException();
            public string? ReadLine(string question, CancellationToken cancellationToken = default) => throw new NotSupportedException();
            public void Write(string? value) => throw new NotSupportedException();
            public void Write(string? value, bool addTimeStamp) => throw new NotSupportedException();
            public void Write(string? value, Color foregroundColor) => throw new NotSupportedException();
            public void WriteData(string? value) => throw new NotSupportedException();
            public void WriteData(string? value, Color foregroundColor) => throw new NotSupportedException();
            public void WriteDataLine(string? value = null) => throw new NotSupportedException();
            public void WriteError(string value) => throw new NotSupportedException();
            public void WriteError(string value, bool addTimeStamp) => throw new NotSupportedException();
            public void WriteErrorLine(string value) => throw new NotSupportedException();
            public void WriteErrorLine(string value, bool addTimeStamp) => throw new NotSupportedException();
            public void WriteException(Exception exception) => throw new NotSupportedException();
            public void WriteLine(string? value = null) => output.AppendLine(value);
            public void WriteLine(string? value, bool addTimeStamp) => throw new NotSupportedException();
            public void WriteProgress(string value) => throw new NotSupportedException();
            public void WriteProgress(string value, bool addTimeStamp) => throw new NotSupportedException();
            public void WriteSuccess(string value) => throw new NotSupportedException();
            public void WriteSuccess(string value, bool addTimeStamp) => throw new NotSupportedException();
            public void WriteSuccessLine(string value) => throw new NotSupportedException();
            public void WriteSuccessLine(string value, bool addTimeStamp) => throw new NotSupportedException();
        }

        [CommandDescription("A tool", PrintHelpWithNoArgs = false)]
        private sealed class ToolCommand : CommandBase
        {
            protected override Task ExecuteAsync(string[] commandArgs, CancellationToken cancellationToken)
            {
                IoService.WriteLine("Done");
                return Task.CompletedTask;
            }
        }

        // Tests.
        [Fact]
        public async Task AddCliHelperRegistersTheIoServiceGiven()
        {
            // Setup.
            //the program creates it before the container, to write the errors of the parse
            var ioService = new CapturingIoService();
            var services = new ServiceCollection();
            var commandLine = services.AddCliHelper(ioService)
                .AddCommand<ToolCommand>()
                .Parse<ToolCommand>([]);
            await using var provider = services.BuildServiceProvider();

            // Action.
            await provider.GetRequiredService<ICommandManager>().ExecuteAsync(commandLine);

            // Assert.
            //the commands, and the services receiving it from the container, write through it
            Assert.Equal("Done" + Environment.NewLine, ioService.Output);
            Assert.Same(ioService, provider.GetRequiredService<IIoService>());
        }
    }
}
