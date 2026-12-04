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
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Etherna.CliHelper.Services
{
    /// <summary>
    /// The functions of the Windows console that the runtime doesn't expose.
    /// </summary>
    [SupportedOSPlatform("windows")]
    internal static class NativeMethods
    {
        // Consts.
        private const uint EnableVirtualTerminalProcessing = 0x0004;
        private const int StdErrorHandle = -12;
        private const int StdOutputHandle = -11;

        // Methods.
        /// <summary>
        /// Whether the console of the standard output, or of the standard error, interprets the virtual terminal
        /// sequences, like the ones setting a color. The mode is read, never changed: the console is shared with
        /// the shell that started the process.
        /// </summary>
        /// <param name="isStandardError">Whether the console is the one of the standard error, or of the standard
        /// output</param>
        /// <returns>False also when the stream is not a console</returns>
        public static bool IsVirtualTerminalEnabled(bool isStandardError) =>
            GetConsoleMode(GetStdHandle(isStandardError ? StdErrorHandle : StdOutputHandle), out var mode) != 0 &&
            (mode & EnableVirtualTerminalProcessing) != 0;

        // Helpers.
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("kernel32.dll")]
        private static extern int GetConsoleMode(IntPtr consoleHandle, out uint mode);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("kernel32.dll")]
        private static extern IntPtr GetStdHandle(int standardHandle);
    }
}
