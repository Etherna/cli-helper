# Cli Helper

Cli Helper is a **.NET library** to build command line applications: a tree of commands registered in the dependency injection container, option parsing POSIX style and typed arguments, both with declarative requirements, the args parsed before any command is created, and help generated from what the commands declare. It is a library, not a runnable application, published as the single NuGet package `Etherna.CliHelper` and consumed by the Etherna command line tools (e.g. `etherna-gateway-cli`).

## Build, run, test

The library multi-targets **net8.0, net9.0 and net10.0**; the test and AOT probe projects target **net10.0 only**. The root `Directory.Build.props` holds only the path of the GitVersion version file (below): every `.csproj` carries its own property block. The library sets `TreatWarningsAsErrors=true`, `AnalysisMode=AllEnabledByDefault`, `Nullable=enable`, `EnableNETAnalyzers=true` and `IsAotCompatible=true` — warnings break the build, on every target framework.

```bash
dotnet restore CliHelper.sln
dotnet build CliHelper.sln -c Release                 # compiles every target framework
dotnet test  CliHelper.sln -c Release                 # runs the xUnit test project
dotnet test --filter "FullyQualifiedName~CommandBaseTest"                                        # single class
dotnet test --filter "FullyQualifiedName~CommandOptionsBaseTest.ParseArgsKeepsParsingSingleOptions" # single test
dotnet publish test/CliHelper.AotCompatibility/CliHelper.AotCompatibility.csproj -c Release -r linux-x64   # Native AOT gate
./test/CliHelper.AotCompatibility/bin/Release/net10.0/linux-x64/publish/CliHelper.AotCompatibility       # then run the probe
```

Because the library compiles against the lowest target (`net8.0`), do not use APIs introduced only in a later framework — it passes on the later targets and fails the build on `net8.0`. A green `CliHelper.sln` build means every target compiled.

The library is **Native AOT / trim compatible** (`IsAotCompatible=true`). A normal build does not prove it: the gate is the AOT publish of `test/CliHelper.AotCompatibility`, which roots the whole library (`TrimmerRootAssembly`) and fails on any trim/AOT warning, followed by its native binary, a smoke test of the paths that run by reflection. Run both after touching how commands or the io service are created, or after adding a dependency.

There is nothing to run: build, test and the AOT probe are the verification steps.

Versioning is automatic via **GitVersion** (`GitVersion.MsBuild`, default configuration), plus SourceLink. Every build instance of the library, the outer build and one per target framework, runs GitVersion and reads back the version file it writes, and the inner builds run in parallel: with the default path, one per project, a build can read the file while another is rewriting it, and fails on an empty file. `Directory.Build.props` gives every instance its own file, `obj/gitversion.<target framework>.json`. The override stays in props, imported before the ones of the package, which freeze the arguments of the tool with the value they find, and it can't use `$(BaseIntermediateOutputPath)`, still undefined there. CI (`.github/workflows/`):

- `aot-compatibility.yml` runs the AOT publish and the probe binary on every pull request and on pushes to `main`, and is called by both deploy workflows, which block on it. It is the only pull request check: the unit tests run in CI only in the deploys, so run the suite locally before opening a PR, and read the run of the base branch after the merge.
- `nuget-unstable-deploy.yml`: pushes to `dev`, `hotfix/**` and `release/**` build, test and pack, the test and the pack reusing the build (`--no-build`), and push unstable packages to nuget.etherna.io (https://nuget.etherna.io/v3/index.json, Etherna's own NuGet server).
- `nuget-stable-deploy.yml`: tags `v*.*.*` build, test and pack the same way, and push stable packages to nuget.org. The push carries no stored key: it authenticates with the trusted publishing of nuget.org, where the job asks GitHub for an OIDC token (`permissions: id-token: write`) and `NuGet/login` exchanges it, right before the push, for an API key that lives one hour. The nuget.org policy is bound to the workflow **file name**: renaming the file, or moving the push into another workflow, stops the publish until the policy is updated.

## Architecture

Solution `CliHelper.sln`, one library project and two test projects. The root namespace is `Etherna.CliHelper`; under it, the namespace mirrors the folder path.

- **`src/CliHelper`** (`Etherna.CliHelper`):
  - `ServiceCollectionExtensions.AddCliHelper<TIoService>(helpColors, ioServiceOptions)` — the entry point. It registers the `IoServiceOptions` given (the defaults when null), for the constructor of the io service to receive, the `IIoService` implementation (singleton: the state of `ConsoleIoService`, its open progress line and its write lock, is of the instance, so the commands and every service of the container share one; an instance created outside the container, like the one a `Main` builds to write the errors of the parse, doesn't) and the `ICommandManager` (singleton, holding the io service it was built with and the `HelpColors` given, `HelpColors.Default` when null), and returns the `ICommandManagerConfiguration` on which the application declares its command tree, and can parse the args before building its container.
  - `Commands/` — the command tree. `CommandManagerConfiguration` is its root: each `AddCommand<TCommand>(configSubCommands)` adds a `CommandMap` (the command type, its parent, its sub command maps; a map is itself an `ICommandManagerConfiguration`, so sub commands nest through the callback) and registers the command type as transient, built by `ActivatorUtilities` with its constructor dependencies and given the manager, through its required `CommandManager` property, and its map. The map also holds what the command type declares, read once at registration: its name and aliases, its description, its details and `PrintHelpWithNoArgs` from `CommandDescriptionAttribute`, and how to create its arguments and its options (`ICommandDeclaration`, called on the type parameter of `AddCommand`). It is the whole of what the parse and the help know of a command: neither creates one. `Parse<TCommand>(args)`, on the configuration, parses the args from a command of the tree with `CommandLineParser` (internal) and returns a `ParsedCommandLine`: the path of commands the args select (each one an internal `ParsedCommand`: its map, its options, and its arguments for the last one, new instances at every parse), the command args, whether a help is asked, and `GetOptions<T>()` and `GetArguments<T>()` reading what the args set. `CommandHelpWriter` (internal) writes the help of a command from the maps, into a `HelpBuilder`. `HelpColors` are the colors of the help: `Header` for the section headers, azure `#3288C6` by default, and `Name` for the names the user types (the commands path heading the help, the sub commands, the aliases, the options), the Etherna cyan `#00AABE` by default; the azure is darkened to the luminance that reads best on a light terminal and on a dark one, while the cyan is the brand color as it is, brighter, which reads less on a light terminal; a property left out keeps its default, a null one leaves its text in the color of the terminal, and `HelpColors.None` colors nothing. The rest of the help, the argument names and the types included, is in the color of the terminal. `CommandManager` (internal) creates the registered commands from the container, navigates the tree (sub commands, the path from the root, the parent), executes a parsed command line (`ExecuteAsync(commandLine, cancellationToken)`) and holds the `HelpColors` both it and `RunAsync` write the help in. A command type appears once in the tree.
  - `Commands/Models/` — `CommandBase` is the base of every command: `ExecuteAsync(commandArgs, cancellationToken)`, the run of a whole path, `RunAsync(args, cancellationToken)`, `ParentCommand` with `GetParentCommand<TCommand>()`, and `ExecuteSubCommandAsync` with `IsSubCommandSelected`, which tells a command with sub commands and arguments of its own whether the args select a sub command or are its arguments. A command declares what it takes from the args with the class it derives from: `CommandBase` (neither arguments nor options), `CommandWithArgumentsBase<TArguments>`, `CommandWithOptionsBase<TOptions>` and `CommandBase<TArguments, TOptions>`, each one exposing only what it declares, typed (`Options`, `Arguments`), and implementing `ICommandDeclaration` again with its types: static members creating the arguments and the options of the command type, implemented explicitly because the library alone reads them. The generic variants of a name share its file, like `CommandOption`. The typed properties are set when the command is executed, and throw `InvalidOperationException` before that, in the constructor too; on `CommandBase` they are the untyped nullable ones. `CommandDescriptionAttribute` declares the description of a command, one line since it is also the line of the command in the help of its parent, its `Details`, the text of more lines (notes, the format of a file, examples) printed as given in its own help alone, and whether it prints its help with no args; `Description`, `PrintHelpWithNoArgs`, `IsRootCommand`, `HasOptions`, `HasRequiredOptions`, `CommandArgsHelpString` and `CommandPathUsageHelpString` are read on a command from its map, and are not overridable. `CommandOptionsBase` declares the options of a command as its public properties, each one holding its definition (`public CommandOption<int> Times { get; } = new(null, "--times", "How many times", defaultValue: 1);`), which keeps what the args give it: `CommandOption` for a flag, with `IsFound` (every option has it), `CommandOption<T1>` up to `CommandOption<T1, T2, T3, T4, T5>` for an option requiring args, converted to their types and kept in `Value` (a tuple for more args, each one also referenced as `Arg1`…`Arg5`, a `CommandOptionArg<T>`), `CommandEnumOption<TEnum>` for an arg of an enum type, and `CommandConvertedOption<T>` for an arg converted by a function of the application, which throws `ArgumentException` for an arg it can't convert, its message reported after the commands path. The help and the errors name the args of an option by `ArgNames`, one per arg: the lowercased names of their types (`--times int32`), unless the option sets them in its initializer, `{ ArgNames = ["count"] }`, as lowercase letters, digits and dashes starting with a letter (`--times count`, `'two' is not valid for --times count.`); a wrong count of names, or a name not valid, throws `ArgumentException`. Under an option of an enum type the help lists the names of the enum, lowercased, on a line of its own in the column of the descriptions (`level: low, medium, high`), from the internal `AllowedArgValues` of `CommandEnumOption`. The options with one arg and the `ArgN` are the `ICommandOptionArg<T>` the value requirements reference. `Definitions` reads the properties, and `Requirements` lists the requirements; `AppendHelp(help, header)` writes their section of the help, overridable; its `ParseArgs` parses options standalone, out of a command tree, like a test of an options class does, up to the first arg that is not an option, and counts a `--` ending them. `OptionsParser.IsOption` is the one rule telling an option from a value, for both parses. `DefinitionsReader` (internal) reads the definitions of an options or arguments class: its public properties of a definition type, each one holding a single instance, ordered by the line declaring them, which the constructors of the definitions capture with `[CallerLineNumber]` (and the file with `[CallerFilePath]`), the ones of a base class first, since the order of the properties returned by reflection is not specified. `OptionsParser` (internal) parses against the options of several owners, the commands of a path, setting each option found with its converted args. `ParsedOption` is what a requirement validates: the option found and the name it was found with. `CommandArgumentsBase` declares the arguments of a command the same way, in the order they take the args (`CommandArgument<TValue>`, `CommandEnumArgument<TEnum>` for values of an enum type, `CommandConvertedArgument<TValue>` for values converted by the application, each one keeping `Value` and, for a variadic one, `Values`, and naming its values in the help and the errors by `ValueName`, the lowercased name of their type unless the argument sets it like `ArgNames`, the help listing the names of an enum under the description; they are the `ICommandArgumentValues<T>` the value requirements reference) and their `Requirements`, parses them (internal `ParseArgs`), and writes their section of the help (`AppendHelp(help)`) and their names in the usage line (`UsageHelpString`), both overridable; `ParsedArgument` is what an argument requirement validates. `HelpBuilder` is what the help is built in, knowing what each piece of it is: plain text (`Append`, `AppendLine`), a section header (`AppendHeader`) or a name the user types (`AppendName`), so an `AppendHelp` override takes the colors of the rest of the help; the library writes it on the io service in the `HelpColors` of the manager (internal `WriteTo`), and `ToString` gives its text, uncolored. `ValueConverter` (internal) converts the option args and the argument values alike: through `IParsable<T>` with the invariant culture, refusing group separators in the floating point numbers, `decimal`, `double`, `float` and `Half`, so `1,5` is not read as 15, as the integers already do; an enum value is one of its names, in any case, or the number of a defined value. `OptionArgConverter` (internal) converts the args of one option found in the args, with `ValueConverter` or with the conversion of the application, reporting the ones that can't be converted after the commands path.
  - `Commands/Models/OptionRequirements/` — the declarative requirements, each one validating the parsed options and printing its own help line: `ExclusiveOptionRequirement`, `ForbiddenOptionRequirement`, `IfPresentThenOptionRequirement`, `MaxValueOptionRequirement<TValue>`, `MinValueOptionRequirement<TValue>`, `RangeOptionRequirement<TValue>`, `RequireOneOfOptionRequirement` (which makes the options required: `OPTIONS` instead of `[OPTIONS]` in the usage line), on `OptionRequirementBase`, reporting `OptionRequirementError`s. They reference the definitions of their options (`Options`), so the compiler checks names and types, and they must be options of the same class, which the library verifies when the help or the run reads the options. The value ones, over a number type (`TValue : INumber<TValue>`), reference an `ICommandOptionArg<TValue>` and compare its converted value with their bounds in that type, printing the bounds with the invariant culture, and the position of the arg for an option requiring more than one (`--range arg 2 has max value 10.`); a requirement of another type, or on a flag or an enum option, doesn't compile. The messages name the options as the user wrote them (`-c has min value 1.`), the help lines by their long names.
  - `Commands/Models/ArgumentRequirements/` — the requirements on the arguments, mirroring the option ones and checking every value of a variadic argument: `MaxValueArgumentRequirement<TValue>`, `MinValueArgumentRequirement<TValue>`, `RangeArgumentRequirement<TValue>`, on `ArgumentRequirementBase`, reporting `ArgumentRequirementError`s. They reference an `ICommandArgumentValues<TValue>` (`Arguments` lists the definitions they are about), compare its converted values with their bounds in their type, and print the bounds with the invariant culture.
  - `PathResolver` — `Resolve(path)` resolves a path to a full path: `~` alone, or followed by a directory separator (`/`, and `\` too on Windows), is the home directory (`Environment.SpecialFolder.UserProfile`, read with `DoNotVerify`: like a shell, the tilde expands to a home that doesn't exist, where the verified read would be empty), a relative path starts from the current directory, and the other names starting with a tilde (`~user`, `~$report.docx`) are left as they are. It is meant for the paths that never pass through a shell: a value of a configuration file, an environment variable, an answer to a prompt. It is NOT the conversion of an option or of an argument, and the docs must not present it as one: a shell expands the tilde of an unquoted path before the application starts, and where it leaves it (a quoted `"~/x"`, a word that doesn't start with it like `-o~/x`) every other tool reads a directory called `~`. An invalid path throws `ArgumentException` with a message meant for the user (`'' is not a valid path.`).
  - `Services/` — `IIoService`, the console abstraction every command writes and reads through (`IoService`, inherited from `CommandBase`), and `ConsoleIoService`, its console implementation: `Write` and `WriteLine` on the standard output, `WriteError` and `WriteErrorLine` on the standard error, so a redirected or piped output carries no error. The errors are in dark red on a terminal only while the standard output isn't redirected: .NET sets the console colors through the standard output, so with it redirected the errors reach the terminal uncolored. `Write(value, color)` writes a value in a `System.Drawing.Color`. `ConsoleIoService` writes it as the terminal can show it, deciding once per process (`ConsoleColorDepth`, from the internal `GetColorDepth`, a function of the redirection, the environment variables and the platform, which the tests call directly): no color on a redirected output unless `DOTNET_SYSTEM_CONSOLE_ALLOW_ANSI_COLOR_REDIRECTION` is `1` or `true`, nor when `NO_COLOR` is set, whatever its value (the terms .NET colors the console on, which hold for the sequences it writes itself), nor when `TERM` is `dumb`; the exact color, as a 24 bit sequence, with `COLORTERM` set to `truecolor` or `24bit`, or on a Windows console interpreting the virtual terminal sequences; the nearest of the 256 colors where `TERM` contains `256color`; the nearest `ConsoleColor` elsewhere, set by the runtime and measured on the Campbell scheme of the Windows console, the one this depth mostly serves. The Windows console mode is read by `NativeMethods` (internal, `GetConsoleMode`), never changed: the console is shared with the shell that started the process. `ReadKey` takes an optional `CancellationToken`, ending with `OperationCanceledException` when it is canceled while it waits, so a key asked to the user stops with the run; `Console.ReadKey` takes no token, so `ConsoleIoService` waits for the key polling `Console.KeyAvailable` every 50 milliseconds (the internal `ReadKey`, a function of the redirection, the poll and the read, which the tests call directly). With a token that can't be canceled it reads the console directly, as it does on a redirected input, throwing `InvalidOperationException` like `Console.ReadKey`. `ReadLine` takes no token, and reads until Enter: `Console.ReadLine` can't be stopped, and a read left running in the background would take the keys of the next question. `CancelKeyPress`, raised when the user presses Ctrl+C or Ctrl+Break, is where the program reacts to the cancel key, so a test raises it on its own io service: `ConsoleIoService` adds and removes its handlers on `Console.CancelKeyPress`. The library never subscribes it: the application decides what the key does, setting `Cancel` to keep the process running and canceling the token source of the run it owns. The interface carries the output of a long run too: each `Write…` but the colored one has an overload taking `addTimeStamp`, starting the value with the UTC time stamp `[yyyy-MM-dd HH:mm:ss.fff] `, `WriteSuccess` and `WriteSuccessLine`, `WriteException` writing `Type: message` of the exception explaining the error just written, and `WriteProgress`. The overloads without `addTimeStamp` follow the default of the io service, `IoServiceOptions.IsTimeStampAdded`, off unless the application gives `AddCliHelper` the options turning it on, for a program whose output is a log: then they stamp a value starting a line of its stream, and not one continuing the line an earlier write on that stream left open, nor an empty one, while `true` and `false` ask for the stamp or refuse it whatever the default. The library never stamps by itself: the help writes its plain pieces refusing the stamp, and the colored write and `WriteException` are never stamped. `ConsoleIoService` adds the stamp with the invariant culture, writes the successes in dark green, as the errors in dark red, the exception on the standard error uncolored, and a progress on a terminal in place: from the start of the line, cut to the width of the terminal less one column (a line wrapping on more rows can't be rewritten), with spaces covering what the previous progress leaves, so no escape sequence is needed. A progress is a line of its own: it ends the line an earlier write left open, and takes the default stamp. Every write of any kind ends the open progress line first, leaving the last progress on it; on a redirected output each progress is a line, so a log keeps them all. It keeps, for the standard output and the standard error each, whether the last write left the line open. Its writes are serialized by a lock, since a progress can come from a task in the background, and the stamp is decided under it; its public constructors take the options (none for the defaults), the container of `AddCliHelper` choosing the one with them, and its internal constructor takes the options, the redirection of the output and the width of the terminal, which the tests give.
- **`test/CliHelper.UnitTest`** — xUnit unit tests of `CliHelper`, mirroring its folder layout.
- **`test/CliHelper.AotCompatibility`** — not a test project: the Native AOT probe, published by CI and run as a native binary. Its `Program` runs a small command tree (`RootCommand`, `GreetCommand`, `ToolsCommand` with `EchoCommand` and `RepeatCommand`, `StampCommand` with `PrintCommand`) through the container and checks the output of each run, parsing the args before the container too, to configure a service a command depends on, and has the container build `ConsoleIoService` with the options of its registration.

How a run works, the behavior the tests pin and the consumers rely on:

- **The command name is the type name** without `Command`, lowercased (`ResourceCommand` is `resource`): renaming a command type renames the command. `[CommandAlias("…")]` on the type, repeatable, adds other names selecting the command in the args (lowercase letters, digits and dashes, not starting with a dash); help, usage and errors keep using the name. `AddCommand` verifies the aliases, and that every name and alias selects one command among the sub commands of the same command.
- **The args are parsed before any command is created**, by `RunAsync(args)` on a command, or by `Parse` on the configuration with no container at all, the two reading the same `CommandLineParser`. Args are sub command names, then the command args; the options of each command of the path go anywhere after the command defining them, among and after the command args too, short options compose POSIX style (`-ab` is `-a -b`, and an option requiring args ends the group, taking the rest of it as its first arg), and the args an option requires are consumed even when they start with `-`. An arg starting with a dash is an option, unless it is a dash alone, `--`, or a dash followed by a digit, like the negative number `-3`: no short option name is a digit. The first arg that is neither an option nor a sub command begins the command args, and after it a sub command name is a command arg too. `--` ends the options: every arg after it is a command arg, whatever it starts with, so a command reading its raw command args receives the ones starting with a dash only after it (`tool exec -- ls -la`). `-h` and `--help` ask for the help among the command args too. When the last command of the path has sub commands and declares no arguments, it runs only through them: args selecting none are refused by the parse, before any command is executed (`evi: 'vimeo' is not a valid command.`, or `COMMAND is required.` when no arg follows it), while a command with sub commands and arguments of its own takes those args as its arguments. Only the last command of the path takes arguments: a command the args continue past has none, and reads `IsSubCommandSelected` in its `ExecuteAsync` to know it. Then the requirements of the whole path are verified; when the last command of the path declares arguments, they take the command args (in the order of their definitions, an optional one only after the required ones, a variadic one only last), converted and verified against their requirements. The path starts from the command the args are parsed from, and its errors still name the path from the root.
- **Every command is created when the path reaches it.** The path is executed from its first command down: the default `ExecuteAsync` dispatches to the sub command, so a command overriding it calls `ExecuteSubCommandAsync` to continue the path, which creates the next command from the container, gives it the arguments and the options the parse set for it, and itself as `ParentCommand`, and executes it; every command of the path receives the same command args, as strings, and the same cancellation token, the one the application gives to `RunAsync` or to `ICommandManager.ExecuteAsync` (none by default): the library hands it on through `ExecuteSubCommandAsync(commandArgs, cancellationToken)` and never cancels it, the application owns its source. So the `ExecuteAsync` of a command runs before the commands below it, and the services only they depend on, exist, and a command reads the options of a command above it with `GetParentCommand<TCommand>().Options`. `RunAsync` executes the instance it is called on as the first of the path; `ICommandManager.ExecuteAsync(commandLine)` creates that one too, after the application has configured its services from the parsed command line. The library registers no options and no arguments in the container: a service receives them only if the application registers them. `CreateCommand` builds a new instance at every call, with nothing set from the args: never execute one in place of the command of a run.
- **Help**: `-h` and `--help` print the help of the command reached so far, unless an option of the path defines that name; a command followed by nothing prints its help when `PrintHelpWithNoArgs` is true (the default, declared otherwise on `CommandDescriptionAttribute`). The parse only says that a help is asked (`IsHelpRequested`, with the options found so far, not verified): the execution prints it, creating no command. Help and usage are generated from what the command types declare, their arguments, their options and their requirements: there are no hand-written usage or option lists. The text a command writes by hand is its description, one line, and its details, printed after the requirements and before the lines on how to print the help, in its own help alone. The arguments and the options write their own sections (`AppendHelp`), which a class overrides to add to them, and the usage line names the arguments (`SOURCE [OUTPUT_DIR]`, `NAME [NAME ...]`) unless their class overrides `UsageHelpString`, the sub commands as `COMMAND`, and the two as alternatives for a command having both (`(COMMAND | NAME)`). The help of a root command with sub commands also explains how to get the help of a sub command. The help is written in the `HelpColors` given to `AddCliHelper`, only its section headers and the names the user types colored.
- **Errors**: a mistake of the user (an unknown command or option, a duplicated option, missing or not convertible option args, a missing, unexpected or not convertible argument) throws `ArgumentException` with a message meant for the user, which the consumer prints, starting with the commands path resolved from the args (`tool clock: 'tomorrow' is not a valid command.`, `tool greet: 'two' is not valid for --times int32.`; the options parsed standalone by `CommandOptionsBase.ParseArgs` have no path); the violated requirements, all of them, are listed in the message, a line each, after the path and `invalid options:` (or `invalid arguments:`, verified after the options). The library writes no error: the consumer prints the message once, so a parse whose exception the application ignores reports nothing. A mistake of the application (a command declaring no description or one of more than one line, an option name redefined by another command of the path, an unregistered command type, an invalid alias or a name or alias shared by two sibling commands, options or arguments asked to a parsed command line that no command of its path declares, a parent command of a type that didn't dispatch, arguments defined with a name twice, a required one after an optional one, or a variadic one before the last, an option or argument property returning a new definition on every read or holding none, two of them declared on the same line or in different files, which leaves their order unknown, a requirement referencing an option or an argument of another class) throws `InvalidOperationException`; the description and alias mistakes are thrown at registration, by `AddCommand`, the option and argument mistakes when the help or the parse reads the options or the arguments of the command. An invalid argument name throws `ArgumentException` from the `CommandArgument` constructor.

Key cross-cutting points:

- **This is a library: always `ConfigureAwait(false)`** on every await (`CA2007` is enforced by the analyzers). This is the opposite of the Etherna ASP.NET Core service repos (beehive, credit, gateway, index, sso), where `ConfigureAwait` is omitted.
- **Public API surface is the product.** The package is published to NuGet and consumed by the Etherna command line tools: keep the public surface intentional, document it with XML docs, and remember both target frameworks must compile. A breaking change is stated in the PR.
- **Native AOT / trim compatible**: commands and the io service are built by reflection over their constructors, so every generic parameter (or `Type`) that reaches `ActivatorUtilities` carries `[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)]`, as on `AddCliHelper` and `AddCommand`. The definitions are read by reflection over the public properties of the options and arguments classes: `CommandOptionsBase` and `CommandArgumentsBase` carry `[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)]`, which keeps those properties on every derived class. What a command type declares is never read by reflection over its base class: its arguments and its options are created by the static members of `ICommandDeclaration`, called on the type parameter of `AddCommand` (its constraint names the interface, which a `where TCommand : CommandBase` of the caller satisfies), and its description is an attribute of the type. Extend the checks of the probe when a change touches a path that runs by reflection.
- **The license is GNU LGPL v3 or later**, stated by the `COPYING` + `COPYING.LESSER` text pair the GitHub detector reads as LGPL-3.0 (it recognises the lesser terms by that exact file name), and declared to the package registries by the `PackageLicenseExpression` of the `.csproj`: `LGPL-3.0-or-later`, the SPDX form of the source header wording, mutually exclusive with `PackageLicenseFile`, which the project doesn't set (NuGet accepts a single license file anyway, and a file carries no machine readable identifier). Both texts are packed as package content.
- **Package icon**: the `.csproj` declares `PackageIcon` over the root `icon.png`, packed as content beside the license texts and the readme. It is the Etherna symbol (the eye/node, without lettering: the package carries the company brand, having no product mark of its own), cyan `#00ABBF` on a transparent 256 px square canvas — the same file, byte for byte, that Etherna Authentication and Etherna SDK ship, so the Etherna branded packages show one icon. The file is derived from the vector symbol of the brand kit (`logo-symbol.svg`, https://info.etherna.io/brand-kit/): a change to the artwork regenerates it from there, never by editing the derived file.
- **Readme**: `README.md` is packed as the readme of the package, and nuget.org renders only the images hosted on its allowed domains (`img.shields.io`, `raw.githubusercontent.com`...): relative paths and other hosts are dropped, with a warning shown to the package owners. Every image of the readme is an absolute URL on an allowed host, the LGPL logo being the copy in `doc/lgplv3-with-text-154x68.png` referenced through `raw.githubusercontent.com` on `main`; the links to the files of the repository are absolute too, since nuget.org renders a relative link with an empty `href`. The `csharp` snippets are compiled verbatim before they are committed, in a scratch project referencing `src/CliHelper`, and the outputs the readme shows are the ones of that project: no build covers them.

## Issue tracker

Bugs and features are tracked in Jira project **CLIH** (https://etherna.atlassian.net/projects/CLIH). Branch names follow `feature/CLIH-<id>-<slug>` / `improve/CLIH-<id>-<slug>` / `fix/CLIH-<id>-<slug>` — match this when creating branches. `dev` is the integration branch, `main` is stable; stable releases are tagged `v<version>` (e.g. `v0.1.0`), and a hotfix line is a `hotfix/X.Y.Z` branch from `main`.

**Which version is out and which line is open is read from git, never written here**: `git tag --sort=-v:refname | head -1` is the last release, `git branch -r --list 'origin/hotfix/*' 'origin/release/*'` the open lines, and `git log --oneline main..dev` what the next release will carry.

# Coding Style

## General Principles

- Keep commits clean: only include changes strictly necessary for the task at hand.
- A security fix keeps its commit message and PR title neutral: the Jira key and what changes, never the vulnerability. The write-up stays in the Jira work item, hidden until the fixed version is released; outside reporters are directed to [SECURITY.md](SECURITY.md).
- Keep `README.md` aligned: it is packed as the readme of the package, so a change to features, packages or build steps updates it in the same change.
- Never reference AI agents or assistants in commits or code — no agent names, no `Co-Authored-By` agent trailers, no "generated/assisted by" notes. Commit messages and code must read as the team's own work.
- Exceptions to these conventions are accepted when strictly necessary or when they significantly improve code quality. Justify with a comment where needed.
- All elements (usings, properties, methods, fields, enum members, etc.) are always alphabetically ordered within their respective sections. The one exception are the properties holding the definitions of an options or arguments class: they come first among its properties, in the order of the help, and of the positions for the arguments, which the library reads from the lines declaring them.
- Primary constructors are preferred everywhere the constructor is a simple parameter assignment.
- Keep code clean: remove unused variables, dead code, and redundant imports.
- Don't extract a private helper method for logic used in a single place — inline it. Reserve helpers for code shared by two or more call sites (or when extraction materially clarifies an otherwise long, complex method).
- Every source file starts with the standard LGPL-3.0 copyright header (`// Copyright 2024-present Etherna SA`, `// This file is part of Cli Helper.` … see any existing file; `CliHelper.sln.DotSettings` holds it for the IDE).

## Naming

- **Classes/Structs**: PascalCase (`CommandManager`, `OptionsParser`)
- **Interfaces**: `I` prefix (`ICommandManager`, `IIoService`)
- **Async methods**: always `Async` suffix (`RunAsync`, `ExecuteSubCommandAsync`)
- **Properties**: PascalCase, with `Is`/`Has` prefix for booleans (`IsRootCommand`, `HasSubCommands`)
- **Private fields**: `_camelCase` only when backing a same-named property (`_commandManager` for `CommandManager`); otherwise plain `camelCase`
- **Primary constructor parameters**: `camelCase` without underscore
- **Constants**: PascalCase (`ErrorForegroundColor`)
- **Enums**: PascalCase type and members
- **Namespaces**: `Etherna.CliHelper.<Feature>` mirroring the folder (e.g. `Etherna.CliHelper.Commands.Models.OptionRequirements`)
- **Commands**: `<Name>Command`, its options class `<Name>CommandOptions`, its arguments class `<Name>CommandArguments`; requirements `<Kind>OptionRequirement` and `<Kind>ArgumentRequirement`
- **Option names**: short `-x` (one letter, never a digit: a dash followed by a digit is a value, like `-3`), long `--kebab-case`, as `CommandOption` validates
- **Argument names**: uppercase letters, digits and underscores, starting with a letter (`OUTPUT_DIR`), as `CommandArgument` validates

## Code Organization

- One class per file, filename matches class name
- Namespace mirrors folder structure (under the `Etherna.CliHelper` root namespace)
- Block-scoped namespaces: `namespace X { ... }` — NOT file-scoped
- Using directives at the top of the file, before the namespace block, always alphabetically ordered (`System` namespaces are not placed first) and kept to the minimum necessary
- No global usings — each file declares its own imports

## Comments

Principal comments (generally multiline, important):
```csharp
// Capital start, ending period.
// Continued on next line if needed.
```

Secondary/separator comments:
```csharp
//no space, no capital, no ending period
```

Comment only what helps a future reader: non-obvious behavior, intent, or a gotcha. Do **not** write narration of your own reasoning or decisions — that belongs in the commit message / PR description, never in committed code. Comments and docs describe the **present** state only: never reference removed or replaced concepts — git history already tells that story.

Public API members are documented with XML doc comments (`///`), with a well-composed description and no superfluous information; document non-public members too whenever it aids understanding. The library generates its documentation file, packed beside the assembly for the IntelliSense of the consumers: a public member without XML docs fails the build (`CS1591`). A `<summary>` ends with a period, a `<param>`, `<returns>` or `<exception>` doesn't; an override or an interface implementation adding nothing to the contract takes `/// <inheritdoc />`.

## Member Ordering Within a Class

Use principal-style section comments to delimit groups (singular `// Constructor.` when there is only one), in this order:

```csharp
// Internal classes.
private sealed class Owner { ... }

// Consts.
private const int MaxLength = 100;

// Fields.
private readonly List<Item> items = [];

// Constructors.
public MyType(string name) { ... }

// Events.
public event EventHandler? Changed;

// Properties.
public string Name { get; }

// Protected properties.
protected IIoService IoService => ...;

// Internal properties.
internal bool IsParsed => ...;

// Methods.
public void DoSomething() { ... }

// Protected methods.
protected virtual Task ExecuteAsync(string[] commandArgs, CancellationToken cancellationToken) { ... }

// Protected helpers.
protected static string GetCommandNameFromType(Type commandType) { ... }

// Helpers.
private void InternalHelper() { ... }
```

## Class Design

- `internal sealed` for implementations that aren't part of the public API (`CommandManager`, `OptionsParser`)
- Primary constructors everywhere the constructor is a simple assignment
- Members only the library itself reads stay `internal` (`CommandArgumentsBase.ParseArgs`, `CommandArgument.ParseValue`), out of the public surface
- No default implementations in interfaces: a member the interface implements is not a member of the implementing class, reachable only through the interface. Every member of `IIoService` is implemented by its classes, the test doubles included, which throw `NotSupportedException` for the ones their tests never call

## Async Patterns

- Always suffix with `Async`
- `CancellationToken cancellationToken = default` as the optional last parameter of new asynchronous APIs (non-nullable, `default` — not `CancellationToken? = null`). The members the library calls on a command, and the ones a command calls to hand the token on, take it without a default (`ExecuteAsync`, `ExecuteSubCommandAsync`): a command can't forget to pass it
- Return `Task` or `Task<T>`, never `async void`
- **Always use `ConfigureAwait(false)`** in library code
- `Task.CompletedTask` for synchronous implementations of an asynchronous member

## Null Handling

- Nullable reference types enabled (`<Nullable>enable</Nullable>`)
- `ArgumentNullException.ThrowIfNull(param)` for parameter validation, without the redundant parameter name
- `is null` / `is not null` (not `== null`)
- Prefer `null` over `default` wherever the type admits it: optional parameter defaults, late-init member initializers (`= null!`, not `= default!`), returns and assignments. Keep `default` only where `null` can't apply: non-nullable value types (e.g. `CancellationToken cancellationToken = default`) and unconstrained generic type parameters.
- `??` and `??=` operators

## Formatting

- Allman braces (opening brace on new line)
- 4-space indentation (2 spaces in `.csproj` files, per `.editorconfig`)
- Expression-bodied members for single expressions:
  ```csharp
  public bool HasSubCommands => SubCommandTypes.Any();
  ```
- LINQ method chains: one operation per line, aligned
- Blank line between member sections

## C# Language Features

- Pattern matching: `is`, `is not`, type patterns, property patterns (`arg is "-h" or "--help"`)
- Switch expressions for multi-branch returns
- Primary constructors everywhere applicable
- Collection expressions: `[]`, `[..spread]`
- Prefer collection expressions over constructors to initialize any collection: `[]` not `new()`, `["a", "b"]` not `new List<string> { "a", "b" }`. Use a constructor only when a collection expression can't express the intent (e.g. presizing capacity with `new List<T>(capacity)`).
- Target-typed `new()` when type is clear from context (for non-collection types)
- Tuple deconstruction for multiple return values
- Ranges for slicing args (`args[argsIndex..]`)
- Lock fields: prefer the dedicated `System.Threading.Lock` type (.NET 9+) over a plain `object`. Here it applies only once the `net8.0` target is dropped: the lowest-target rule forbids .NET 9+ APIs today.

## LINQ

- Method syntax preferred over query syntax
- Query syntax only for complex join/groupby with multiple `from` clauses
- Fluent chaining, one operation per line for readability

## Testing (xUnit)

- `[Fact]` for basic tests, `[Theory]` with `[InlineData]` or `[MemberData]` (static `TheoryData` properties, in a `// Data.` section) for parameterized cases
- Test names state the member under test and the behavior, in PascalCase without underscores (`ParseArgsReportsEveryViolatedRequirement`, `RunAsyncKeepsOptionsAfterCommandArgsAsArgs`)
- AAA pattern with section comments: `// Setup.`, `// Action.`, `// Assert.`, in every test; a statement covering two phases, like an `Assert.Throws` returning the exception asserted next, goes under `// Action and assert.`
- xUnit assertions: `Assert.Equal()`, `Assert.NotNull()`, `Assert.Throws<T>()` / `Assert.ThrowsAsync<T>()`
- No mocks: a command run goes through the real composition, `AddCliHelper` on a `ServiceCollection`, a fixture command tree drawn in a comment above its classes, and a capturing `IIoService` recording what the commands write; a parse needs no io service, and its service collection is never built
- The test project mirrors the folder layout of the library (`Commands/Models/CommandBaseTest.cs` tests `Commands/Models/CommandBase.cs`)
- The test project sees the internals of the library (`InternalsVisibleTo` in its `.csproj`), for the logic no public path reaches from a test, like the color depth `ConsoleIoService` reads from the terminal and the environment, its wait for a key, or the progress it writes on a terminal: everything else goes through the public API. A consequence: an override of a `protected internal` member, like `AppendHelp`, is `protected internal` in the tests, while an application writes it `protected`
- **No `ConfigureAwait` in test code** — inside tests and their async helpers write plain `await foo()`: the xUnit analyzer rule `xUnit1030` errors on `ConfigureAwait(false)` in a test method, and `TreatWarningsAsErrors` makes it break the build. The library rule applies to `src/` only.
