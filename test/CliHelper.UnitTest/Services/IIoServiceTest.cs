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
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Threading;
using Xunit;

namespace Etherna.CliHelper.Services
{
    public sealed partial class IIoServiceTest
    {
        // Internal classes.
        // Implements only the members the interface doesn't, as an io service not writing on a terminal.
        private sealed class RecordingIoService : IIoService
        {
            public List<string> Writes { get; } = [];

            public ConsoleKeyInfo ReadKey(CancellationToken cancellationToken = default) => throw new NotSupportedException();
            public string? ReadLine() => throw new NotSupportedException();
            public void Write(string? value) => Writes.Add($"{nameof(Write)} {value}");
            public void WriteError(string value) => Writes.Add($"{nameof(WriteError)} {value}");
            public void WriteErrorLine(string value) => Writes.Add($"{nameof(WriteErrorLine)} {value}");
            public void WriteLine(string? value = null) => Writes.Add($"{nameof(WriteLine)} {value}");
        }

        // Data.
        public static TheoryData<Action<IIoService>, string> DefaultWrites => new()
        {
            { io => io.WriteException(new InvalidOperationException("failure")), "WriteErrorLine InvalidOperationException: failure" },
            { io => io.WriteProgress("50%"), "WriteLine 50%" },
            { io => io.WriteSuccess("data"), "Write data" },
            { io => io.WriteSuccessLine("data"), "WriteLine data" }
        };

        public static TheoryData<Action<IIoService, bool>, string> TimeStampedWrites => new()
        {
            { (io, addTimeStamp) => io.Write("data", addTimeStamp), "Write" },
            { (io, addTimeStamp) => io.WriteError("data", addTimeStamp), "WriteError" },
            { (io, addTimeStamp) => io.WriteErrorLine("data", addTimeStamp), "WriteErrorLine" },
            { (io, addTimeStamp) => io.WriteLine("data", addTimeStamp), "WriteLine" },
            { (io, addTimeStamp) => io.WriteProgress("data", addTimeStamp), "WriteLine" },
            { (io, addTimeStamp) => io.WriteSuccess("data", addTimeStamp), "Write" },
            { (io, addTimeStamp) => io.WriteSuccessLine("data", addTimeStamp), "WriteLine" }
        };

        // Tests.
        [Theory]
        [MemberData(nameof(DefaultWrites))]
        public void WritesDefaultToTheMembersEveryIoServiceImplements(Action<IIoService> write, string expectedWrite)
        {
            // Setup.
            var ioService = new RecordingIoService();

            // Action.
            write(ioService);

            // Assert.
            Assert.Equal([expectedWrite], ioService.Writes);
        }

        [Theory]
        [MemberData(nameof(TimeStampedWrites))]
        public void WritesStartWithTheUtcTimeStampWhenAsked(Action<IIoService, bool> write, string expectedMember)
        {
            // Setup.
            var ioService = new RecordingIoService();
            var before = DateTime.UtcNow;

            // Action.
            write(ioService, true);

            // Assert.
            var match = TimeStampedWriteRegex().Match(Assert.Single(ioService.Writes));
            Assert.True(match.Success, ioService.Writes[0]);
            Assert.Equal(expectedMember, match.Groups["member"].Value);
            var timeStamp = DateTime.ParseExact(
                match.Groups["timeStamp"].Value,
                "yyyy-MM-dd HH:mm:ss.fff",
                CultureInfo.InvariantCulture,
                DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal);
            Assert.InRange(timeStamp, before.AddMilliseconds(-1), DateTime.UtcNow);
        }

        [Theory]
        [MemberData(nameof(TimeStampedWrites))]
        public void WritesWriteTheValueAloneWithNoTimeStampAsked(Action<IIoService, bool> write, string expectedMember)
        {
            // Setup.
            var ioService = new RecordingIoService();

            // Action.
            write(ioService, false);

            // Assert.
            Assert.Equal([$"{expectedMember} data"], ioService.Writes);
        }

        // Helpers.
        [GeneratedRegex(@"^(?<member>\w+) \[(?<timeStamp>\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}\.\d{3})\] data$")]
        private static partial Regex TimeStampedWriteRegex();
    }
}
