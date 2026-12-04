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
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Threading.Tasks;

namespace Etherna.CliHelper.AotCompatibility
{
    // Native AOT compatibility probe for CliHelper. The actual compatibility gate is the ILC publish
    // (see the .csproj and CI): publishing this app fails on any trim/AOT warning.
    // This entry point additionally proves, at runtime, that the AOT-sensitive paths work once compiled
    // ahead-of-time: the container building the io service and every command by reflection over their
    // constructors (dependencies included, like the options of the console io service), command names derived
    // from the command type names, command
    // aliases and descriptions read from the attributes of the command types, the arguments and the options
    // a command type declares created through its base class with no instance of the command, their
    // definitions read from the public properties of their classes, in the order of their declarations,
    // option args and command arguments converted to the types of their definitions, or by the application,
    // and the args parsed before the container is built, to configure a service a command depends on.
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
                await CheckAsync("invalid-command", VerifyInvalidCommandAsync).ConfigureAwait(false) +
                await CheckAsync("parsed-command-line", VerifyParsedCommandLineAsync).ConfigureAwait(false) +
                await CheckAsync("parsed-help", VerifyParsedHelpAsync).ConfigureAwait(false) +
                await CheckAsync("generic-registration", VerifyGenericRegistrationAsync).ConfigureAwait(false) +
                await CheckAsync("io-service-options", VerifyIoServiceOptionsAsync).ConfigureAwait(false);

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
            var (_, exception) = await RunAsync("tools", "repeat", "0", "hi").ConfigureAwait(false);
            if (exception is null)
                throw new InvalidOperationException("Invalid arguments were accepted.");
            Require(exception.Message, "TIMES has min value 1.");

            (_, exception) = await RunAsync("tools", "repeat", "two", "hi").ConfigureAwait(false);
            if (exception is not ArgumentException { Message: "root tools repeat: 'two' is not valid for TIMES int32." })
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
            if (exception is not ArgumentException { Message: "root greet: '9' is not valid for --style greetstyle." })
                throw new InvalidOperationException("An enum option arg not defined was accepted.", exception);

            return "converted an enum option arg by its name, and rejected a number not defined";
        }

        private static async Task<string> VerifyGenericRegistrationAsync()
        {
            var (io, exception) = await RunAloneAsync<GreetCommand>("--name", "aot").ConfigureAwait(false);
            ThrowIfFailed(exception);
            if (io.Output != $"Hello aot!{Environment.NewLine}")
                throw new InvalidOperationException($"Unexpected output \"{io.Output}\".");

            return "read what a command declares through a type parameter of the application";
        }

        private static async Task<string> VerifyInvalidCommandAsync()
        {
            var (_, exception) = await RunAsync("unknown").ConfigureAwait(false);
            if (exception is not ArgumentException { Message: "root: 'unknown' is not a valid command." })
                throw new InvalidOperationException("Unknown command was not rejected.", exception);

            return "rejected an unknown command";
        }

        // The console io service has a constructor without the options too: the container must find the one
        // taking them, and give it the options of the registration.
        private static async Task<string> VerifyIoServiceOptionsAsync()
        {
            var services = new ServiceCollection();
            services.AddCliHelper<ConsoleIoService>(ioServiceOptions: new IoServiceOptions { IsTimeStampAdded = true });
            await using var provider = services.BuildServiceProvider();

            var originalOutput = Console.Out;
            using var output = new StringWriter();
            Console.SetOut(output);
            try
            {
                provider.GetRequiredService<IIoService>().WriteLine("data");
            }
            finally
            {
                Console.SetOut(originalOutput);
            }

            var written = output.ToString();
            if (!written.StartsWith('[') || !written.EndsWith($"] data{Environment.NewLine}", StringComparison.Ordinal))
                throw new InvalidOperationException($"Unexpected output \"{written}\".");

            return "built the console io service with the options of its registration";
        }

        private static async Task<string> VerifyOptionErrorsAsync()
        {
            var (_, exception) = await RunAsync("greet", "--name", "aot", "--times", "two").ConfigureAwait(false);
            if (exception is not ArgumentException { Message: "root greet: 'two' is not valid for --times int32." })
                throw new InvalidOperationException("An option arg not convertible was accepted.", exception);

            return "rejected an option arg not convertible";
        }

        private static async Task<string> VerifyOptionRequirementsAsync()
        {
            var (_, exception) = await RunAsync("greet", "--times", "0").ConfigureAwait(false);
            if (exception is null)
                throw new InvalidOperationException("Invalid options were accepted.");

            Require(exception.Message, "--name is required.");
            Require(exception.Message, "--times has min value 1.");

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
            Require(io.Output, "greetstyle: plain, loud"); //the names of the enum, read from its metadata
            Require(io.Output, "--name is required.");
            Require(io.Output, "--times has min value 1.");

            return "printed options help, in the order of their declarations, with arguments, enum values and requirements";
        }

        private static async Task<string> VerifyParsedCommandLineAsync()
        {
            // Parse the args with no container, and configure a service from the option of a command.
            var services = new ServiceCollection();
            var commandLine = AddCommandTree(services)
                .Parse<RootCommand>(["stamp", "print", "-m", "#", "hello"]);
            services.AddSingleton(new StampInk(commandLine.GetOptions<StampCommandOptions>().Mark.Value!));

            await using var provider = services.BuildServiceProvider();
            var commandManager = provider.GetRequiredService<ICommandManager>();
            await commandManager.ExecuteAsync(commandLine).ConfigureAwait(false);

            var output = ((CapturingIoService)commandManager.IoService).Output;
            if (output != $"# hello #{Environment.NewLine}")
                throw new InvalidOperationException($"Unexpected output \"{output}\".");

            return "parsed the args before the container, configured a service from them, and executed the path";
        }

        private static async Task<string> VerifyParsedHelpAsync()
        {
            // The ink the print command depends on is not registered: creating the command would fail.
            var services = new ServiceCollection();
            var commandLine = AddCommandTree(services)
                .Parse<RootCommand>(["stamp", "print", "--help"]);

            await using var provider = services.BuildServiceProvider();
            var commandManager = provider.GetRequiredService<ICommandManager>();
            await commandManager.ExecuteAsync(commandLine).ConfigureAwait(false);

            var output = ((CapturingIoService)commandManager.IoService).Output;
            Require(output, "Print a stamped text");
            Require(output, "Usage:  root stamp print [OPTIONS] TEXT");
            Require(output, "  TEXT string    Text to print");
            Require(output, "Options of root stamp:");
            Require(output, "The mark of the ink comes first, the one of stamp last.");

            return "printed the help of a command from its type, without creating it";
        }

        private static async Task<string> VerifyRootHelpAsync()
        {
            var (io, exception) = await RunAsync().ConfigureAwait(false);
            ThrowIfFailed(exception);

            Require(io.Output, "Usage:  root COMMAND");
            Require(io.Output, "  greet    Greet someone");
            Require(io.Output, "  tools    Group of tools");
            Require(io.Output, "  stamp    Stamp texts");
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
        // The command tree:
        //   root
        //   ├── greet   (options, with requirements)
        //   ├── tools
        //   │   ├── echo     (alias say, constructor dependency resolved by the container)
        //   │   └── repeat   (arguments only, converted and verified)
        //   └── stamp   (options only)
        //       └── print    (arguments only, built with a service configured from the args)
        // None of these types is ever instantiated directly: the library creates them by reflection
        // over their constructors, the path that breaks first when trimming removes metadata.
        private static ICommandManagerConfiguration AddCommandTree(ServiceCollection services)
        {
            services.AddSingleton<EchoFormatter>();
            return services.AddCliHelper<CapturingIoService>()
                .AddCommand<RootCommand>(root => root
                    .AddCommand<GreetCommand>()
                    .AddCommand<ToolsCommand>(tools => tools
                        .AddCommand<EchoCommand>()
                        .AddCommand<RepeatCommand>())
                    .AddCommand<StampCommand>(stamp => stamp
                        .AddCommand<PrintCommand>()));
        }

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

        // Runs a command alone, registered as the root of its own tree through a type parameter: what it
        // declares is read from the type the application gives, not from one the library names.
        private static async Task<(CapturingIoService Io, ArgumentException? Exception)> RunAloneAsync<
            [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TCommand>(
            params string[] args)
            where TCommand : CommandBase
        {
            var services = new ServiceCollection();
            services.AddCliHelper<CapturingIoService>()
                .AddCommand<TCommand>();

            return await RunAsync<TCommand>(services, args).ConfigureAwait(false);
        }

        // Runs the root command on a fresh container, so every check starts with an empty io.
        private static async Task<(CapturingIoService Io, ArgumentException? Exception)> RunAsync(params string[] args)
        {
            var services = new ServiceCollection();
            AddCommandTree(services);

            return await RunAsync<RootCommand>(services, args).ConfigureAwait(false);
        }

        private static async Task<(CapturingIoService Io, ArgumentException? Exception)> RunAsync<TCommand>(
            ServiceCollection services,
            string[] args)
            where TCommand : CommandBase
        {
            await using var provider = services.BuildServiceProvider();
            var commandManager = provider.GetRequiredService<ICommandManager>();
            var io = (CapturingIoService)commandManager.IoService;

            try
            {
                await commandManager.CreateCommand<TCommand>().RunAsync(args).ConfigureAwait(false);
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
