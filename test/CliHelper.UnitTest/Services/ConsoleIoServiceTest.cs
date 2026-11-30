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
using System.IO;
using Xunit;

namespace Etherna.CliHelper.Services
{
    // Console.Out and Console.Error are shared by the whole process: the tests redirecting them run alone.
    [Collection(nameof(ConsoleIoServiceTest))]
    [CollectionDefinition(nameof(ConsoleIoServiceTest), DisableParallelization = true)]
    public sealed class ConsoleIoServiceTest : IDisposable
    {
        // Fields.
        private readonly StringWriter error = new();
        private readonly TextWriter originalError = Console.Error;
        private readonly TextWriter originalOutput = Console.Out;
        private readonly StringWriter output = new();

        // Constructor.
        public ConsoleIoServiceTest()
        {
            Console.SetError(error);
            Console.SetOut(output);
        }

        // Data.
        public static TheoryData<Action<ConsoleIoService>, string, string> WritesAndTheirStreams => new()
        {
            { io => io.Write("data"), "data", "" },
            { io => io.WriteLine("data"), "data" + Environment.NewLine, "" },
            { io => io.WriteError("failure"), "", "failure" },
            { io => io.WriteErrorLine("failure"), "", "failure" + Environment.NewLine }
        };

        // Methods.
        public void Dispose()
        {
            Console.SetError(originalError);
            Console.SetOut(originalOutput);
            error.Dispose();
            output.Dispose();
        }

        // Tests.
        [Theory]
        [MemberData(nameof(WritesAndTheirStreams))]
        public void WriteMethodsWriteOnTheirStandardStream(
            Action<ConsoleIoService> write,
            string expectedOutput,
            string expectedError)
        {
            // Setup.
            var ioService = new ConsoleIoService();

            // Action.
            write(ioService);

            // Assert.
            Assert.Equal(expectedOutput, output.ToString());
            Assert.Equal(expectedError, error.ToString());
        }
    }
}