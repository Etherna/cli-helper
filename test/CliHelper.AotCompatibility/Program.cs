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
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Threading.Tasks;

namespace Etherna.CliHelper.AotCompatibility
{
    // Native AOT compatibility probe for CliHelper. The actual compatibility gate is the ILC publish
    // (see the .csproj and CI): publishing this app fails on any trim/AOT warning.
    // This entry point additionally proves, at runtime, that the AOT-sensitive paths work once compiled
    // ahead-of-time: the container building the io service and every command by reflection over their
    // constructors (dependencies included), command names derived from the command type names, command
    // aliases read from the attributes of the command types, the definitions of the options and of the
    // arguments read from the public properties of their classes, in the order of their declarations, and
    // option args and command arguments converted to the types of their definitions, or by the application.
    internal static class Program
    {
        // Methods.
        public static async Task<int> Main()
        {
            var failures =
                await CheckAsync("help", VerifyRootHelpAsync).ConfigureAwait(false) +
                await CheckAsync("options", VerifyOptionsAsync).ConfigureAwait(false) +
                await CheckAsync("options-help", VerifyOptionsHelpAsync).ConfigureAwait(false) +
                await CheckAsync("option-errors", VerifyOptionErrorsAsync).ConfigureAwait(false) +
                await CheckAsync("converted-options", VerifyConvertedOptionsAsync).ConfigureAwait(false) +
                await CheckAsync("enum-options", VerifyEnumOptionsAsync).ConfigureAwait(false) +
                await CheckAsync("option-requirements", VerifyOptionRequirementsAsync).ConfigureAwait(false) +
                await CheckAsync("sub-commands", VerifySubCommandWithDependencyAsync).ConfigureAwait(false) +
                await CheckAsync("aliases", VerifyAliasAsync).ConfigureAwait(false) +
                await CheckAsync("arguments", VerifyArgumentsAsync).ConfigureAwait(false) +
                await CheckAsync("arguments-help", VerifyArgumentsHelpAsync).ConfigureAwait(false) +
                await CheckAsync("argument-errors", VerifyArgumentErrorsAsync).ConfigureAwait(false) +
                await CheckAsync("invalid-command", VerifyInvalidCommandAsync).ConfigureAwait(false);

            Console.WriteLine(failures == 0 ? "AOT smoke test PASSED" : $"AOT smoke test FAILED ({failures})");
            return failures;
        }

        // Checks.
        private static async Task<string> VerifyAliasAsync()
        {
            var (io, exception) = await RunAsync("tools", "say", "a", "b").ConfigureAwait(false);
            ThrowIfFailed(exception);

            var expected = $"root tools echo: a b{Environment.NewLine}";
            if (io.Output != expected)
                throw new InvalidOperationException($"Unexpected output \"{io.Output}\".");

            return "dispatched a command by its alias";
        }

        private static async Task<string> VerifyArgumentErrorsAsync()
        {
            var (io, exception) = await RunAsync("tools", "repeat", "0", "hi").ConfigureAwait(false);
            if (exception is not ArgumentException { Message: "Errors with command arguments" })
                throw new InvalidOperationException("Invalid arguments were accepted.", exception);
            Require(io.Error, "TIMES has min value 1.");

            (_, exception) = await RunAsync("tools", "repeat", "two", "hi").ConfigureAwait(false);
            if (exception is not ArgumentException { Message: "root tools repeat: 'two' is not a valid int32 for TIMES." })
                throw new InvalidOperationException("An argument not convertible was accepted.", exception);

            return "rejected an argument violating its requirement, and one not convertible";
        }

        private static async Task<string> VerifyArgumentsAsync()
        {
            var (io, exception) = await RunAsync("tools", "repeat", "2", "hi", "there").ConfigureAwait(false);
            ThrowIfFailed(exception);

            var expected = $"hi there{Environment.NewLine}hi there{Environment.NewLine}";
            if (io.Output != expected)
                throw new InvalidOperationException($"Unexpected output \"{io.Output}\".");

            return "converted the arguments, and ran the command";
        }

        private static async Task<string> VerifyArgumentsHelpAsync()
        {
            var (io, exception) = await RunAsync("tools", "repeat", "--help").ConfigureAwait(false);
            ThrowIfFailed(exception);

            Require(io.Output, "Usage:  root tools repeat TIMES WORD [WORD ...]");
            Require(io.Output, "  TIMES int32    How many times to repeat");
            Require(io.Output, "  WORD string    Words to repeat");
            Require(io.Output, "TIMES has min value 1.");

            return "printed arguments help, with types and requirements";
        }

        private static async Task<string> VerifyConvertedOptionsAsync()
        {
            var (io, exception) = await RunAsync("greet", "--name", "aot", "--mark", "?").ConfigureAwait(false);
            ThrowIfFailed(exception);
            if (io.Output != $"Hello aot?{Environment.NewLine}")
                throw new InvalidOperationException($"Unexpected output \"{io.Output}\".");

            (_, exception) = await RunAsync("greet", "--name", "aot", "--mark", "x").ConfigureAwait(false);
            if (exception is not ArgumentException { Message: "root greet: 'x' is not a punctuation mark." })
                throw new InvalidOperationException("An option arg the application can't convert was accepted.", exception);

            return "converted an option arg by the application, and rejected one it can't convert";
        }

        private static async Task<string> VerifyEnumOptionsAsync()
        {
            var (io, exception) = await RunAsync("greet", "--name", "aot", "--style", "loud").ConfigureAwait(false);
            ThrowIfFailed(exception);
            if (io.Output != $"HELLO AOT!{Environment.NewLine}")
                throw new InvalidOperationException($"Unexpected output \"{io.Output}\".");

            (_, exception) = await RunAsync("greet", "--name", "aot", "--style", "9").ConfigureAwait(false);
            if (exception is not ArgumentException { Message: "root greet: '9' is not a valid greetstyle for --style." })
                throw new InvalidOperationException("An enum option arg not defined was accepted.", exception);

            return "converted an enum option arg by its name, and rejected a number not defined";
        }

        private static async Task<string> VerifyInvalidCommandAsync()
        {
            var (_, exception) = await RunAsync("unknown").ConfigureAwait(false);
            if (exception is not ArgumentException { Message: "root: 'unknown' is not a valid command." })
                throw new InvalidOperationException("Unknown command was not rejected.", exception);

            return "rejected an unknown command";
        }

        private static async Task<string> VerifyOptionErrorsAsync()
        {
            var (_, exception) = await RunAsync("greet", "--name", "aot", "--times", "two").ConfigureAwait(false);
            if (exception is not ArgumentException { Message: "root greet: 'two' is not a valid int32 for --times." })
                throw new InvalidOperationException("An option arg not convertible was accepted.", exception);

            return "rejected an option arg not convertible";
        }

        private static async Task<string> VerifyOptionRequirementsAsync()
        {
            var (io, exception) = await RunAsync("greet", "--times", "0").ConfigureAwait(false);
            if (exception is not ArgumentException { Message: "Errors with command options" })
                throw new InvalidOperationException("Invalid options were accepted.", exception);

            Require(io.Error, "--name is required.");
            Require(io.Error, "--times has min value 1.");

            return "rejected invalid options, reporting every requirement violated";
        }

        private static async Task<string> VerifyOptionsAsync()
        {
            var (io, exception) = await RunAsync("greet", "--name", "aot", "--times", "2").ConfigureAwait(false);
            ThrowIfFailed(exception);

            var expected = $"Hello aot!{Environment.NewLine}Hello aot!{Environment.NewLine}";
            if (io.Output != expected)
                throw new InvalidOperationException($"Unexpected output \"{io.Output}\".");

            return "parsed options and ran the command";
        }

        private static async Task<string> VerifyOptionsHelpAsync()
        {
            var (io, exception) = await RunAsync("greet", "--help").ConfigureAwait(false);
            ThrowIfFailed(exception);

            Require(io.Output, "Usage:  root greet OPTIONS");
            Require(io.Output, "-n, --name string");
            Require(io.Output, "    --times int32");
            if (io.Output.IndexOf("--times", StringComparison.Ordinal) > io.Output.IndexOf("--style", StringComparison.Ordinal))
                throw new InvalidOperationException($"Options not in the order of their declarations:{Environment.NewLine}{io.Output}");
            Require(io.Output, "--name is required.");
            Require(io.Output, "--times has min value 1.");

            return "printed options help, in the order of their declarations, with arguments and requirements";
        }

        private static async Task<string> VerifyRootHelpAsync()
        {
            var (io, exception) = await RunAsync().ConfigureAwait(false);
            ThrowIfFailed(exception);

            Require(io.Output, "Usage:  root COMMAND");
            Require(io.Output, "  greet    Greet someone");
            Require(io.Output, "  tools    Group of tools");
            Require(io.Output, "Run 'root COMMAND -h'");

            return "printed root help, listing the sub commands";
        }

        private static async Task<string> VerifySubCommandWithDependencyAsync()
        {
            var (io, exception) = await RunAsync("tools", "echo", "a", "b").ConfigureAwait(false);
            ThrowIfFailed(exception);

            var expected = $"root tools echo: a b{Environment.NewLine}";
            if (io.Output != expected)
                throw new InvalidOperationException($"Unexpected output \"{io.Output}\".");

            return "dispatched a nested command built with a constructor dependency";
        }

        // Helpers.
        private static async Task<int> CheckAsync(string name, Func<Task<string>> check)
        {
            try
            {
                var result = await check().ConfigureAwait(false);
                Console.WriteLine($"[ok] {name}: {result}");
                return 0;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[FAIL] {name}: {ex.GetType().Name}: {ex.Message}");
                return 1;
            }
        }

        private static void Require(string text, string expected)
        {
            if (!text.Contains(expected, StringComparison.Ordinal))
                throw new InvalidOperationException($"Missing \"{expected}\" in:{Environment.NewLine}{text}");
        }

        // Runs the root command on a fresh container, so every check starts with an empty io.
        // The command tree:
        //   root
        //   ├── greet   (options, with requirements)
        //   └── tools
        //       ├── echo     (alias say, constructor dependency resolved by the container)
        //       └── repeat   (arguments only, converted and verified)
        // None of these types is ever instantiated directly: the library creates them by reflection
        // over their constructors, the path that breaks first when trimming removes metadata.
        private static async Task<(CapturingIoService Io, ArgumentException? Exception)> RunAsync(params string[] args)
        {
            var services = new ServiceCollection();
            services.AddSingleton<EchoFormatter>();
            services.AddCliHelper<CapturingIoService>()
                .AddCommand<RootCommand>(root => root
                    .AddCommand<GreetCommand>()
                    .AddCommand<ToolsCommand>(tools => tools
                        .AddCommand<EchoCommand>()
                        .AddCommand<RepeatCommand>()));

            await using var provider = services.BuildServiceProvider();
            var commandManager = provider.GetRequiredService<ICommandManager>();
            var io = (CapturingIoService)commandManager.IoService;

            try
            {
                await commandManager.CreateCommand<RootCommand>().RunAsync(args).ConfigureAwait(false);
                return (io, null);
            }
            catch (ArgumentException ex)
            {
                return (io, ex);
            }
        }

        private static void ThrowIfFailed(ArgumentException? exception)
        {
            if (exception is not null)
                throw new InvalidOperationException($"Command failed: {exception.Message}", exception);
        }
    }
}
