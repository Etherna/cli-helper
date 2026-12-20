# Cli Helper

[![Etherna.CliHelper on NuGet](https://img.shields.io/nuget/v/Etherna.CliHelper?label=Etherna.CliHelper)](https://www.nuget.org/packages/Etherna.CliHelper/)
[![Target frameworks](https://img.shields.io/badge/.NET-10%20%7C%2011-512BD4)](#supported-frameworks)
[![License: LGPL-3.0](https://img.shields.io/badge/license-LGPL--3.0-blue)](https://github.com/Etherna/cli-helper/blob/main/COPYING.LESSER)

**Cli Helper** is a .NET library to build command line applications as a tree of commands. Every command
is a class, registered with its sub commands in the dependency injection container: the library resolves
the path of commands the args select, parses the options of every command of the path and the typed
arguments of the last one, verifies their requirements, and creates every command when the run reaches it.
The help and the usage are generated from what the commands declare.

Cli Helper is a **library**, not an application. It is the command line layer of the Etherna command line
tools, like the [Etherna Gateway CLI](https://github.com/Etherna/etherna-gateway-cli).

## Contents

- [Features](#features)
- [Packages](#packages)
- [Installation](#installation)
- [Usage examples](#usage-examples)
  - [Define the commands](#define-the-commands)
  - [Options and requirements](#options-and-requirements)
  - [Arguments and their requirements](#arguments-and-their-requirements)
  - [Read what a parent command holds](#read-what-a-parent-command-holds)
  - [Paths read outside of a shell](#paths-read-outside-of-a-shell)
  - [Register the command tree and run it](#register-the-command-tree-and-run-it)
  - [Colors of the help](#colors-of-the-help)
  - [Write the log of a long run](#write-the-log-of-a-long-run)
  - [Write the log of more tasks at once](#write-the-log-of-more-tasks-at-once)
  - [Configure the services from the args](#configure-the-services-from-the-args)
- [Supported frameworks](#supported-frameworks)
- [Building and testing](#building-and-testing)
- [Project layout](#project-layout)
- [Package repositories](#package-repositories)
- [Contributing](#contributing)
- [Issue reports](#issue-reports)
- [Questions? Problems?](#questions-problems)
- [License](#license)

## Features

- **Commands registered in the container** — a command is a class deriving from `CommandBase`, named after
  its type without `Command`, lowercased (`GreetCommand` is `greet`). The tree is declared once with
  `AddCliHelper`, and the container builds every command of a run with its constructor dependencies, when
  the run reaches it.
- **Nested sub commands** — commands group sub commands at any depth (`tool clock now`): a command with
  sub commands dispatches to the one the args select.
- **Command aliases** — `[CommandAlias("time")]` gives a command other names selecting it in the args,
  beside the one of its type (`tool time now`). Help and errors keep naming it by its name.
- **POSIX style options** — short and long names (`-n`, `--name`), composed short options (`-sn Ada` is
  `-s -n Ada`), and the options of every command of the path accepted anywhere after the command defining
  them, among the command args too. `--` ends the options.
- **Options declared as properties** — every option is a property holding its definition, which keeps
  the value the args give it, converted to its type: `Options.Times.Value` is an `int`.
- **Declarative option requirements** — required options, mutually exclusive and forbidden options,
  numeric bounds, and requirements applied only when another option is present. They reference the
  options themselves, so the compiler checks their names and types. Every violated requirement is
  reported at once, before any command runs.
- **Typed arguments** — the args after the options are declared like the options, with names, types and
  numeric bounds: `CommandArgument<int>` hands over an `int`, an argument can be optional or take all the
  remaining args, and a missing, unexpected or invalid argument is reported before any command runs.
- **Args parsed before the services** — what a command takes from the args is read from its type, so the
  args are parsed with no command created: an application reads the options and the arguments to configure
  the services its commands depend on, and then executes the commands.
- **Cancellable runs** — the application passes a cancellation token to the run, like one cancelled by
  Ctrl+C, and every command of the path receives it, to hand to what it awaits, a key asked to the user
  included.
- **Paths read outside of a shell** — `PathResolver.Resolve` resolves a path to a full one, expanding a
  leading `~` to the home directory: for the paths no shell has expanded, like the ones read from a
  configuration file, an environment variable or a prompt. The args are left as the shell gives them.
- **Generated help** — `-h` and `--help` print the description, the usage, the sub commands, the
  arguments, the options (own and of the ancestors) and the requirements of a command, with no
  hand-written usage or option list, and no command created to print it. What the one line description
  can't hold, like notes or examples, goes in the details of the command, shown in its help alone.
- **Colored help** — the title, the section headers and the names the user types are colored, in colors the
  application can change or turn off. They are written as the terminal can show them, and not at all on a
  redirected output or with `NO_COLOR` set.
- **Console I/O behind `IIoService`** — commands read and write through an abstraction, implemented on
  the console by `ConsoleIoService`, so a test can capture what they print, and press the Ctrl+C the
  program reacts to. The errors go to the standard error, so a redirected or piped output carries only the
  data.
- **The log of a long run** — lines with a time stamp, asked by each write or added by default, successes
  in green as the errors are in red, the exception explaining an error, and a progress rewritten on its line
  on a terminal and kept whole in a log. The log can go on the standard error, leaving the standard output
  to the data of the program, like results for a script to read.
- **More tasks at once** — each task declares the prefix of its lines once, and the code writing for it
  doesn't know it. On a terminal, an area under the log keeps the progress of each task and the question
  waiting for its answer, while the log goes on above.
- **Native AOT compatible** — the library is trimming and Native AOT safe, verified on every pull request
  by publishing a native probe application and running it.

## Packages

One NuGet package is published:

| Package | Use it for | Depends on |
| --- | --- | --- |
| [**Etherna.CliHelper**](https://www.nuget.org/packages/Etherna.CliHelper/) | Command line applications built as a tree of commands, with options, arguments, requirements and generated help. | `Microsoft.Extensions.DependencyInjection.Abstractions` |

## Installation

```bash
dotnet add package Etherna.CliHelper

# The library registers on the abstractions: the application brings the container.
dotnet add package Microsoft.Extensions.DependencyInjection
```

## Usage examples

The examples build `tool`, a small application with this command tree:

```
tool              -p/--profile string
├── clock         alias time
│   ├── now
│   └── later     HOURS int32 (1 to 48)
├── greet         -n/--name string (required), -s/--shout, --times int32 (1 to 10)
└── profile
```

### Define the commands

A command declares its description with `CommandDescription`, on one line, shown in its help and in the
one of its parent, and what it takes from the args with the class it derives from: `CommandBase` for neither
arguments nor options, `CommandWithOptionsBase<TOptions>` for options, `CommandWithArgumentsBase<TArguments>`
for arguments, and `CommandBase<TArguments, TOptions>` for both. A command with sub commands runs nothing
by itself: the default `ExecuteAsync` dispatches to the sub command the args select, and args selecting
none are refused before any command runs, unless the command declares arguments of its own. Such a command
overrides `ExecuteAsync`, and reads `IsSubCommandSelected` to dispatch with `ExecuteSubCommandAsync`, or to
read its `Arguments`, set only when the args select none of its sub commands. A leaf command
overrides `ExecuteAsync`, writes through `IoService`, and hands the cancellation token of the run it
receives to what it awaits. By default a command followed by nothing in the
args prints its help: a command that runs with no args declares `PrintHelpWithNoArgs = false`.
`CommandAlias`, repeatable, gives a command other names in the args: `AddCommand` rejects an alias already
used by a sibling command.

```csharp
using Etherna.CliHelper.Commands.Models;
using System;
using System.Threading;
using System.Threading.Tasks;

// tool: the root command. It runs nothing itself, it dispatches to its sub commands.
[CommandDescription("A sample command line tool")]
public sealed class ToolCommand : CommandWithOptionsBase<ToolCommandOptions>;

public sealed class ToolCommandOptions : CommandOptionsBase
{
    public CommandOption<string> Profile { get; } = new("-p", "--profile", "Settings profile to use");
}

// tool clock: a group of commands, also selected as tool time.
[CommandAlias("time")]
[CommandDescription("Tell the time")]
public sealed class ClockCommand : CommandBase;

// tool clock now: built by the container, with its constructor dependencies.
[CommandDescription("Print the current UTC time", PrintHelpWithNoArgs = false)]
public sealed class NowCommand(TimeProvider timeProvider) : CommandBase
{
    protected override Task ExecuteAsync(string[] commandArgs, CancellationToken cancellationToken)
    {
        IoService.WriteLine($"{timeProvider.GetUtcNow():u}");
        return Task.CompletedTask;
    }
}
```

A command overriding `ExecuteAsync` on a path that goes on, like a root checking something before its
sub commands run, calls `ExecuteSubCommandAsync(commandArgs, cancellationToken)` to continue it. Every command is created when
the one before it dispatches to it: the commands of the paths not taken, and the services only they depend
on, are never built. A command receives its options and its arguments when it is executed, so it reads
them in `ExecuteAsync`, not in its constructor.

### Options and requirements

The options of a command are a `CommandOptionsBase`, declared by the command with the class it derives
from: `CommandWithOptionsBase<GreetCommandOptions>`. Every run sets a new instance of them from the args,
before any command is created, and the command reads it when it is executed. Every option is a public
property of the options, holding its definition with `{ get; } = new(...)`, which keeps what the args give
it, and the command reads it from there: `Options.Times.Value`. The help lists the options in the order of
the lines declaring them, the ones of a base class first, so declare them in the order they should appear.
Every option has an optional short name, a long name and a description:

- a `CommandOption` is a flag, requiring no args: `IsFound` says whether the args give it, like it does
  for every option;
- a `CommandOption<T>` requires an arg, converted to `T`, and kept in `Value`, which is
  the `defaultValue` when the option is not found. Up to five args, `CommandOption<T1, T2>` and so on, are
  kept as a tuple. `T` is any type implementing `IParsable<T>`, converted like the arguments below, with
  the invariant culture;
- a `CommandEnumOption<TEnum>` requires an arg of an enum type: one of its names, in any case, or the
  number of one of its values. A number the enum doesn't define is not valid;
- a `CommandConvertedOption<T>` requires an arg that the application converts with a function: for a type
  with no `IParsable<T>` implementation, or a conversion of its own.

The help and the errors name the value of an option by its type, like `--times int32`, unless the option
names it: with `{ ValueName = "count" }` after its `new(...)`, the help shows `--times count`, and the
error `'two' is not valid for --times count.`. An option requiring more args names each one with
`ValueNames`, a tuple like its `Value`: `{ ValueNames = ("min", "max") }`. A flag has no value to name.
The names are lowercase letters, digits and dashes. Under an option of an enum type the help lists the names of the enum,
lowercased, like `level: low, medium, high`.

A short name is a dash and a letter, a long name two dashes and letters, digits or dashes. The options of a
command go anywhere after it in the args, among and after its arguments too: `tool clock later 3 -p work`
uses the `work` profile. `--` ends the options, and every arg after it is an argument, whatever it starts
with, like a file name starting with a dash. A dash alone and a dash followed by a digit, like the negative
number `-3`, are arguments, not options.

An arg that can't be converted throws `CommandLineException`, like
`tool greet: 'two' is not valid for --times int32.`. The function of a `CommandConvertedOption<T>` throws
`ArgumentException` itself for a value it can't convert: it reaches the user as a `CommandLineException`,
like the errors of the library, its message after the commands path, while the args are parsed and before
any command runs. An option property creating a new option on every read, or two options declared on the
same line, which leaves their order unknown, throw `InvalidOperationException`.

The requirements reference the options they are about, so the compiler checks them:
`RequireOneOfOptionRequirement`, `ExclusiveOptionRequirement`, `ForbiddenOptionRequirement`,
`MinValueOptionRequirement<T>`, `MaxValueOptionRequirement<T>`, `RangeOptionRequirement<T>`, and
`IfPresentThenOptionRequirement`, applying another requirement only when an option is present. They are
verified after the options of the whole path are parsed, and before any command runs. The value ones
compare the converted arg with their bounds, in its type: `T` is the number type of the arg, like `int`,
`long`, `double` or `decimal`, so a `long` or a `decimal` is checked without losing precision, while a
requirement of another type, or on an enum option or a flag, doesn't compile. On an option requiring more
args they reference one of them, like `new MaxValueOptionRequirement<int>(Range.Arg2, 10)`.

```csharp
using Etherna.CliHelper.Commands.Models;
using Etherna.CliHelper.Commands.Models.OptionRequirements;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

public sealed class GreetCommandOptions : CommandOptionsBase
{
    public CommandOption<string> Name { get; } = new("-n", "--name", "Who to greet");
    public CommandOption Shout { get; } = new("-s", "--shout", "Greet in uppercase");
    public CommandOption<int> Times { get; } = new(null, "--times", "How many times to greet", defaultValue: 1);

    public override IEnumerable<OptionRequirementBase> Requirements =>
    [
        new RequireOneOfOptionRequirement(Name),
        new RangeOptionRequirement<int>(Times, 1, 10)
    ];
}

[CommandDescription("Greet someone")]
public sealed class GreetCommand : CommandWithOptionsBase<GreetCommandOptions>
{
    protected override Task ExecuteAsync(string[] commandArgs, CancellationToken cancellationToken)
    {
        var greeting = $"Hello {Options.Name.Value}!";
        for (var i = 0; i < Options.Times.Value; i++)
            IoService.WriteLine(Options.Shout.IsFound ? greeting.ToUpperInvariant() : greeting);
        return Task.CompletedTask;
    }
}
```

The help of the command is generated from these definitions, with the options of its ancestors:

```text
$ tool greet --help
tool greet
Greet someone

Usage:  tool greet OPTIONS

Options:
  -n, --name string    Who to greet
  -s, --shout          Greet in uppercase
      --times int32    How many times to greet

Options of tool:
  -p, --profile string    Settings profile to use

Option requirements:
  --name is required.
  --times has value in range [1, 10].

Run 'tool greet -h' or 'tool greet --help' to print help.
```

### Arguments and their requirements

The arguments of a command are a `CommandArgumentsBase`, declared like the options, by the command deriving
from `CommandWithArgumentsBase<LaterCommandArguments>`, or from `CommandBase<TArguments, TOptions>` when it
has options too. Every argument is a public property of the arguments, declared like the options, and the
arguments take the args after the options in the order of the lines declaring them. Every `CommandArgument<T>` has a name and a description, and keeps its value in `Value`,
converted to `T` with the invariant culture, and numbers without group separators (`1,5` is not a valid
`double`, rather than 15): `T` is any type implementing `IParsable<T>`, like `string`, `int`, `double` or
`Guid`. A `CommandEnumArgument<TEnum>` takes values of an enum type, by name or number like
`CommandEnumOption<TEnum>`, and a `CommandConvertedArgument<T>` values that the application converts, like
`CommandConvertedOption<T>`. `isOptional` lets an argument be omitted (`[NAME]` in the usage, `Value`
being then its `defaultValue`), only after the required ones, and `isVariadic` lets the last argument take
all the remaining args (`NAME [NAME ...]`), kept in `Values`. The help and the errors name the values of an
argument by their type, like `HOURS int32`, unless it names them with the same `ValueName` of the options,
`{ ValueName = "hours" }`, and the help lists the names of an enum under its description.

A missing, unexpected or not convertible argument throws `CommandLineException`. Then the requirements are
verified on every value, before any command runs: `MinValueArgumentRequirement<T>`,
`MaxValueArgumentRequirement<T>` and `RangeArgumentRequirement<T>`, referencing their argument and
comparing its converted values like the option ones.

```csharp
using Etherna.CliHelper.Commands.Models;
using Etherna.CliHelper.Commands.Models.ArgumentRequirements;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

// tool clock later: the UTC time some hours from now, given as an argument.
[CommandDescription("Print the UTC time some hours from now", Details = """
    The hours count from the current UTC time, and the time is printed
    in the universal sortable format, like 2026-11-26 20:16:42Z.
    """)]
public sealed class LaterCommand(TimeProvider timeProvider) : CommandWithArgumentsBase<LaterCommandArguments>
{
    protected override Task ExecuteAsync(string[] commandArgs, CancellationToken cancellationToken)
    {
        IoService.WriteLine($"{timeProvider.GetUtcNow().AddHours(Arguments.Hours.Value):u}");
        return Task.CompletedTask;
    }
}

public sealed class LaterCommandArguments : CommandArgumentsBase
{
    public CommandArgument<int> Hours { get; } = new("HOURS", "Hours from now");

    public override IEnumerable<ArgumentRequirementBase> Requirements =>
    [
        new RangeArgumentRequirement<int>(Hours, 1, 48)
    ];
}
```

The usage line names the arguments, the help describes them, and ends with the details of the command:

```text
$ tool clock later --help
tool clock later
Print the UTC time some hours from now

Usage:  tool clock later [OPTIONS] HOURS

Arguments:
  HOURS int32    Hours from now

Options of tool:
  -p, --profile string    Settings profile to use

Argument requirements:
  HOURS has value in range [1, 48].

The hours count from the current UTC time, and the time is printed
in the universal sortable format, like 2026-11-26 20:16:42Z.

Run 'tool clock later -h' or 'tool clock later --help' to print help.
```

The `Details` of `CommandDescription` hold what doesn't fit the description, like notes or examples of use,
on as many lines as they need, and are printed as they are written, after the arguments and the options. The
help of `tool clock` lists `later` with its description alone, which is why the description is one line:
`AddCommand` refuses one of more lines. The arguments and the options write their own section of the help. A class overriding `AppendHelp` adds to
it, like the format of a file that an argument names, through the `HelpBuilder` it receives: `AppendHeader`
writes a section header and `AppendName` a name the user types, in the colors of the rest of the help. The
arguments overriding `UsageHelpString` change how the usage line names them. A command with sub commands
and arguments of its own shows them as alternatives, like `tool remote (COMMAND | NAME)`.

### Read what a parent command holds

A command is created by the command before it in the path, which is its `ParentCommand`: the instance that
was executed, with the options the args set. `GetParentCommand<TCommand>()` goes up from it to the nearest
command of a type, so a sub command reads the options of a command above it, or what that command worked
out before dispatching, with nothing added to its constructor. The command a run starts from has no parent
command, like one run alone in a test: `GetParentCommand` then throws `InvalidOperationException`.

```csharp
using Etherna.CliHelper.Commands.Models;
using System.Threading;
using System.Threading.Tasks;

// tool profile: reads an option of the root command.
[CommandDescription("Print the settings profile in use", PrintHelpWithNoArgs = false)]
public sealed class ProfileCommand : CommandBase
{
    protected override Task ExecuteAsync(string[] commandArgs, CancellationToken cancellationToken)
    {
        var profile = GetParentCommand<ToolCommand>().Options.Profile.Value;
        IoService.WriteLine(profile ?? "default");
        return Task.CompletedTask;
    }
}
```

### Paths read outside of a shell

A shell expands a leading `~` to the home directory before the application starts, so a path in the args
needs nothing: `tool export -o ~/notes.txt` receives the full path. A path that never passes through a
shell keeps its tilde, which .NET reads as a directory named `~` in the current one: a value of a
configuration file, an environment variable, an answer to a prompt. `PathResolver.Resolve` resolves such a
path to a full one: `~` alone, or followed by a directory separator, is the home directory, and a relative
path starts from the current directory, while `~user` and the other names starting with a tilde are left
as they are. An invalid path throws `ArgumentException`, with a message meant for the user.

```csharp
using Etherna.CliHelper;
using System;

// A directory read from the environment, where no shell expands the tilde.
var cacheDirectory = PathResolver.Resolve(
    Environment.GetEnvironmentVariable("TOOL_CACHE_DIR") ?? "~/.cache/tool");
```

For a user whose home is `/home/ada`, the default gives `/home/ada/.cache/tool`, and an empty value is
reported as `'' is not a valid path.`. A path asked to the user with
`IoService.ReadLine(question, cancellationToken)` is resolved the same way.

Don't use it as the conversion of an option or of an argument. A shell leaves the tilde in a quoted path
(`"~/notes.txt"`) and in a word that doesn't start with it (`--output=~/notes.txt`), and `ls`, `cp` and
every other tool then read a directory called `~`: an application expanding it would read the same args
differently from them.

### Register the command tree and run it

`AddCliHelper` registers the command manager with the io service, and returns the configuration of the
root commands: `AddCommand` adds a command, with a delegate adding its sub commands, and chains to add
more commands at the same level. Then the root command is resolved from the container and run on the
args: `RunAsync` parses them, and prints the help they ask for or executes the path of commands. It also
takes the cancellation token of the run: the application owns its source, and decides what cancels it,
here the first Ctrl+C, while a second one ends the process. The key is taken from the `CancelKeyPress` of
the io service, which `ConsoleIoService` raises for the Ctrl+C of the console, so a test of the program
can press it on its own io service. A command stopped by it ends the run with an
`OperationCanceledException`. A command asking the user a question hands the token to
`IoService.ReadKey(question, cancellationToken)`, for a key, or to
`IoService.ReadLine(question, cancellationToken)`, for a line of text, so the first Ctrl+C stops the
question too, instead of leaving it waiting until the second one ends the process: `ConsoleIoService` waits
for the keys polling the console.

The program creates the io service, since it writes its own errors too, also when there is no container
yet: the container gives that instance to the commands and the services, so a line written by one ends the
progress another one left open.

```csharp
using Etherna.CliHelper;
using Etherna.CliHelper.Commands;
using Etherna.CliHelper.Services;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Threading;

var ioService = new ConsoleIoService();
var services = new ServiceCollection();
services.AddSingleton(TimeProvider.System);
services.AddCliHelper(ioService)
    .AddCommand<ToolCommand>(tool => tool
        .AddCommand<ClockCommand>(clock => clock
            .AddCommand<NowCommand>()
            .AddCommand<LaterCommand>())
        .AddCommand<GreetCommand>()
        .AddCommand<ProfileCommand>());

await using var serviceProvider = services.BuildServiceProvider();

// The first Ctrl+C cancels the run, a second one ends the process.
var cancellation = new CancellationTokenSource();
ioService.CancelKeyPress += (_, e) =>
{
    e.Cancel = !cancellation.IsCancellationRequested;
    cancellation.Cancel();
};

try
{
    await serviceProvider.GetRequiredService<ToolCommand>().RunAsync(args, cancellation.Token);
    return 0;
}
catch (CommandLineException e)
{
    ioService.WriteErrorLine(e.Message);
    return 1;
}
catch (OperationCanceledException)
{
    ioService.WriteErrorLine("Canceled.");
    return 130; //like a process ended by Ctrl+C
}
```

A mistake of the user throws `CommandLineException`, with a message meant for the user: an unknown command
or option, a duplicated option, missing or not convertible option args, a missing, unexpected or not
convertible argument, violated requirements, args selecting no command. The message starts with the path of
the commands read from the args, like `tool clock: 'tomorrow' is not a valid command.`, and lists the
violated requirements, all of them, a line each. It doesn't derive from `ArgumentException`, so an
`ArgumentException` of the run, thrown by a command, a library or .NET, is not taken for a mistake of the
args, and reaches the user whole; a command throws a `CommandLineException` itself for a mistake of the args
it finds when it runs. The library writes no error itself: the program prints the message, once, here with
`WriteErrorLine`, which `ConsoleIoService` writes on the standard error, so `tool greet --times 0 > out.txt`
leaves `out.txt` empty and shows the error on the terminal. A mistake of the application, like two commands
of a path defining the same option name, throws `InvalidOperationException` instead: `AddCommand` throws it
for a command declaring no description, or one of more than one line.

```text
$ tool
tool
A sample command line tool

Usage:  tool [OPTIONS] COMMAND

Commands:
  clock      Tell the time
  greet      Greet someone
  profile    Print the settings profile in use

Options:
  -p, --profile string    Settings profile to use

Run 'tool -h' or 'tool --help' to print help.
Run 'tool COMMAND -h' or 'tool COMMAND --help' for more information on a command.

$ tool greet -sn Ada
HELLO ADA!
$ tool time now -p work
2026-11-26 17:16:42Z
$ tool -p work profile
work
$ tool clock later 3
2026-11-26 20:16:42Z
$ tool clock later 99
tool clock later: invalid arguments:
  HOURS has value in range [1, 48].
$ tool greet --times 0
tool greet: invalid options:
  --name is required.
  --times has value in range [1, 10].
$ tool greet -n Ada --times two
tool greet: 'two' is not valid for --times int32.
$ tool clock tomorrow
tool clock: 'tomorrow' is not a valid command.
```

### Colors of the help

The help colors its title, the commands path heading it, and its section headers, like `Usage:` and
`Options:`, in the Etherna cyan `#00AABE`, and the names the user types, the sub commands, the aliases and
the options, in amber `#B87014`. The rest is in the color of the terminal. The amber reads on a light
terminal and on a dark one, and stays apart from the cyan also for a color blind user and on a terminal of
16 colors. `AddCliHelper` takes other colors: a property left out keeps its default color, a null one leaves
its text in the color of the terminal, and `HelpColors.None` colors nothing. The title follows the color of
the headers, the one given to `Header` too, until `Title` gives it a color of its own.

```csharp
using Etherna.CliHelper;
using Etherna.CliHelper.Commands;
using Etherna.CliHelper.Services;
using Microsoft.Extensions.DependencyInjection;
using System.Drawing;

var services = new ServiceCollection();
services.AddCliHelper(new ConsoleIoService(), new HelpColors { Header = Color.FromArgb(0x8E, 0x44, 0xAD) })
    .AddCommand<ToolCommand>(tool => tool
        .AddCommand<ClockCommand>(clock => clock
            .AddCommand<NowCommand>()
            .AddCommand<LaterCommand>())
        .AddCommand<GreetCommand>()
        .AddCommand<ProfileCommand>());
```

`ConsoleIoService` writes a color as the terminal can show it: the exact color where the terminal declares
it can, with `COLORTERM` set to `truecolor` or `24bit`, or a Windows console interpreting the virtual
terminal sequences; the nearest of the 256 colors where `TERM` names them, like `xterm-256color`; the
nearest `ConsoleColor` elsewhere, tinted by the theme of the terminal. It writes no color where .NET writes
none, on a redirected output, so `tool --help > help.txt` holds plain text, and when `NO_COLOR` is set, nor
when `TERM` is `dumb`. A command writes in color through the same io service, with
`IoService.Write(value, color)`.

### Write the log of a long run

A long run writes its log through the same io service. A line takes the time stamp when the write asks for
it, the UTC time as `[yyyy-MM-dd HH:mm:ss.fff]`, so the help, the messages of the commands and a line ending
one started with `Write` stay as they are. `WriteSuccess` and `WriteSuccessLine` write a success, in dark
green on a terminal as the errors are in dark red, and `WriteException` writes the type and the message of
the exception explaining the error just written, on the standard error, uncolored. `WriteProgress` writes
the progress of a long task on a line of its own, ending the line a write left open: on a terminal it
rewrites its line in place, cut to the width of the terminal,
and the next write of any kind ends the line, leaving the last progress on it; on a redirected output each
progress is a line, so a log keeps them all. The task writes its last state itself, like the 100%. The
program creates one io service, which the commands and the services share through the container, so a line
written by a command ends the progress a service left open. More tasks writing their progress at once take a
line each: see [Write the log of more tasks at once](#write-the-log-of-more-tasks-at-once).

```csharp
using Etherna.CliHelper.Services;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

// A service of a long run: the container builds it with the io service of the commands.
public sealed class ChunkUploader(IIoService ioService)
{
    public async Task UploadAsync(int chunks, CancellationToken cancellationToken)
    {
        ioService.Write("Waiting for the postage batch...", true);
        await Task.Delay(500, cancellationToken);
        ioService.WriteLine(" done");

        try
        {
            ioService.WriteProgress($"Uploading chunks: 0 of {chunks}", true);
            for (var uploaded = 250; uploaded <= chunks; uploaded += 250)
            {
                await Task.Delay(500, cancellationToken);
                ioService.WriteProgress($"Uploading chunks: {uploaded} of {chunks}", true);
            }
            ioService.WriteSuccessLine($"Uploaded {chunks} chunks", true);
        }
        catch (HttpRequestException e)
        {
            ioService.WriteErrorLine("Error uploading chunks", true);
            ioService.WriteException(e);
        }
    }
}
```

On a terminal the progress ends on its last state:

```
[2026-12-03 15:05:54.017] Waiting for the postage batch... done
[2026-12-03 15:05:56.580] Uploading chunks: 1000 of 1000
[2026-12-03 15:05:56.580] Uploaded 1000 chunks
```

Redirected to a file, the log keeps every progress:

```
[2026-12-03 15:05:56.708] Waiting for the postage batch... done
[2026-12-03 15:05:57.237] Uploading chunks: 0 of 1000
[2026-12-03 15:05:57.747] Uploading chunks: 250 of 1000
[2026-12-03 15:05:58.252] Uploading chunks: 500 of 1000
[2026-12-03 15:05:58.753] Uploading chunks: 750 of 1000
[2026-12-03 15:05:59.261] Uploading chunks: 1000 of 1000
[2026-12-03 15:05:59.261] Uploaded 1000 chunks
```

A program whose output is a log can stamp its lines by default, instead of asking at every write: it
creates its io service with the options, like
`new ConsoleIoService(new IoServiceOptions { IsTimeStampAdded = true })`. The
writes that don't say then stamp a value starting a line of their stream, the standard output or the
standard error, and not one continuing a line: `Write("Waiting for the postage batch...")` followed by
`WriteLine(" done")` is one line with one time stamp, and an empty line stays empty. A write passing
`false` refuses it, like a banner or a separator, while `true` stamps even inside a line. The help and the
exceptions are never stamped.

A program writing data on the standard output for a script to read, like a JSON line for each result,
writes its log on the standard error: `new IoServiceOptions { IsLogOnStandardError = true }` moves there
the lines, the successes, the colored writes and the progress, with the errors. They follow the standard
error: colored, and the progress rewritten in place, while it is a terminal, whatever the standard output
is. The standard output is left to the data, written with `WriteData`, or `WriteDataLine` for a line of
them, like `ioService.WriteDataLine(JsonSerializer.Serialize(result))`, never stamped. The help is
written that way, so `tool --help | less` still pages it. `tool | jq .` then shows the log on the terminal
and passes only the data to `jq`, while `tool 2> log.txt` keeps the log in a file, every progress
included. With the standard output redirected, a progress is cut to the width .NET reads from another
stream: on Windows the console of the standard error, on Unix the terminal of the standard input, and 80
columns when that is redirected too.

### Write the log of more tasks at once

A program running more tasks at once tells their lines apart with a prefix for each task. The task begins
it with `BeginPrefix` and ends it disposing the scope it returns: every line written in between starts with
it, between brackets and after the time stamp, the lines of the log, the errors, the successes, the
exceptions and the progress, and not the data of the program. The prefix follows the async flow that began
it, the calls it makes included, as a logging scope does: a service the tasks share writes as before, and
each of its lines takes the prefix of the task calling it. A prefix begun inside another one follows it,
like `[video #4] [encode]`. A line a task leaves open, like the `Write("Waiting...")` completed later, is
never continued by the line of another task.

On a terminal, `ConsoleIoService` keeps an area at its bottom, under the log that scrolls: a line for each
task with a progress or a line left open, and the question waiting for its answer, last, with the cursor
after it. A line of the log clears the area, goes above it, and the area is drawn again, so the log of the
other tasks goes on while a question waits, and their progresses don't overwrite each other. The progress
of a task is its line of the area: its next write, or the end of its prefix, leaves the last progress in
the log, as a single progress does. A line a task leaves open stays in the area until the task ends it, and
goes in the log whole, with the time stamp of its start. The area is cut to the width of the terminal, and
to its height less a row, telling how many tasks it leaves out. The area needs a terminal interpreting the
virtual terminal sequences: with the log redirected, on a Windows console not interpreting them, or where
`TERM` is `dumb` or not set out of Windows, the lines are written as they come, a line left open is ended by
the line of another task, which starts a line of its own, and a progress rewrites its single line.

`ReadKey(question, cancellationToken)` asks a question and reads the key answering it in one call, so the
io service knows what to keep in view: on a terminal the question is the last line of the area until the
answer, and then goes in the log with the key; elsewhere it is a line of the log, ended by the answer. A
question asked while another one waits is asked after it, and a question canceled by its token ends with no
answer. The key is read without the echo of the console, which would go on the standard output also with
the log on the standard error.

`ReadLine(question, cancellationToken)` asks for a line of text the same way, like a title or a path, and
returns null when the input has ended. The text is shown after the question while it is typed, and edited
with the arrows, Home, End, Backspace and Delete, up to Enter: a text longer than the terminal scrolls its
line, and goes in the log whole. With the log redirected, the text isn't shown while it is typed, only
written in the log with its question. On a redirected input the answer is its next line, so a script can
give the answers: `printf 'My title\nMy description\n' | tool publish`.

```csharp
using Etherna.CliHelper.Services;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

// A service uploading more videos at once, each one in a task with its prefix.
public sealed class VideoUploader(IIoService ioService)
{
    public Task UploadAllAsync(int[] videoIds, CancellationToken cancellationToken) =>
        Task.WhenAll(videoIds.Select(
            id => Task.Run(() => UploadAsync(id, cancellationToken), cancellationToken)));

    private async Task UploadAsync(int videoId, CancellationToken cancellationToken)
    {
        using var prefix = ioService.BeginPrefix($"upload #{videoId}");
        if (videoId == 3 &&
            ioService.ReadKey("Buy a postage batch? [Y|n]", cancellationToken).Key == ConsoleKey.N)
        {
            ioService.WriteErrorLine("Purchase denied");
            return;
        }

        for (var percent = 0; percent <= 100; percent += 25)
        {
            ioService.WriteProgress($"Uploading: {percent}%");
            await Task.Delay(500, cancellationToken);
        }
        ioService.WriteSuccessLine("Uploaded");
    }
}
```

On a terminal, while the question waits, the uploads of the other two videos go on in the area, with the
cursor after the question:

```
[2026-12-15 16:24:06.664] [upload #1] Uploading: 50%
[2026-12-15 16:24:06.664] [upload #2] Uploading: 50%
[2026-12-15 16:24:05.661] [upload #3] Buy a postage batch? [Y|n] _
```

and once they all end, the log keeps the answered question, the last progress of each upload and its end:

```
[2026-12-15 16:24:05.661] [upload #3] Buy a postage batch? [Y|n] y
[2026-12-15 16:24:07.664] [upload #2] Uploading: 100%
[2026-12-15 16:24:08.167] [upload #2] Uploaded
[2026-12-15 16:24:07.664] [upload #1] Uploading: 100%
[2026-12-15 16:24:08.168] [upload #1] Uploaded
[2026-12-15 16:24:08.984] [upload #3] Uploading: 100%
[2026-12-15 16:24:09.485] [upload #3] Uploaded
```

### Configure the services from the args

When a service is configured from an option or an argument, like a client built with the url the args
give, `Parse` reads the args before the container exists: it resolves the path of commands, sets the
options of every command of the path and the arguments of the last one, and verifies them, with no command
created. It accepts the options wherever `RunAsync` does, so `tool clock now -p work` gives the profile
too, and a mistake of the user throws the same `CommandLineException`, once. The application reads what it
needs with `GetOptions` and `GetArguments`, registers its services, builds the container, and executes the
parsed command line with `ICommandManager.ExecuteAsync`, which prints the help the args ask for, or creates
and executes the commands of the path. It takes the cancellation token of the run too, like `RunAsync`.

```csharp
using Etherna.CliHelper;
using Etherna.CliHelper.Commands;
using Etherna.CliHelper.Services;
using Microsoft.Extensions.DependencyInjection;
using System;

var ioService = new ConsoleIoService();
var services = new ServiceCollection();
var commands = services.AddCliHelper(ioService)
    .AddCommand<ToolCommand>(tool => tool
        .AddCommand<ClockCommand>(clock => clock
            .AddCommand<NowCommand>()
            .AddCommand<LaterCommand>())
        .AddCommand<GreetCommand>()
        .AddCommand<ProfileCommand>());

try
{
    // Parse the args: it needs no container, and creates no command.
    var commandLine = commands.Parse<ToolCommand>(args);

    // Configure the services with what the args give.
    services.AddSingleton(new ToolSettings(commandLine.GetOptions<ToolCommandOptions>().Profile.Value));
    services.AddSingleton(TimeProvider.System);

    // Build the container, and execute the commands of the path.
    await using var serviceProvider = services.BuildServiceProvider();
    await serviceProvider.GetRequiredService<ICommandManager>().ExecuteAsync(commandLine);
    return 0;
}
catch (CommandLineException e)
{
    ioService.WriteErrorLine(e.Message);
    return 1;
}

// A null profile is the default one.
public sealed record ToolSettings(string? Profile);
```

The commands then receive the settings through their constructors, like `NowCommand` receives the
`TimeProvider`. When the args ask for a help, `IsHelpRequested` says so: the options are then the ones
found before the request, not verified, and a configuration needing them complete is skipped there.

Prefer a service that reads its settings when it is used to one configured when it is registered: no
parse before the container is needed then. `RunAsync` executes the root command before any sub command,
and the services they depend on, are created, so the root sets from its options what those services read.

## Supported frameworks

The library multi-targets **.NET 10 and 11**. Install it into any project on a compatible framework.

## Building and testing

Cli Helper builds with the standard .NET SDK:

```bash
dotnet restore CliHelper.sln
dotnet build   CliHelper.sln -c Release   # compiles every target framework
dotnet test    CliHelper.sln -c Release   # runs the xUnit test project

# Native AOT gate: publish the probe, then run its native binary
dotnet publish test/CliHelper.AotCompatibility/CliHelper.AotCompatibility.csproj -c Release -r linux-x64
./test/CliHelper.AotCompatibility/bin/Release/net11.0/linux-x64/publish/CliHelper.AotCompatibility
```

`TreatWarningsAsErrors=true` and `AnalysisMode=AllEnabledByDefault` are enabled on the library, so
warnings break the build on every target framework. The AOT publish fails on any trim or AOT warning.

Coding conventions and architecture notes live in [AGENTS.md](https://github.com/Etherna/cli-helper/blob/main/AGENTS.md).

## Project layout

```
src/
  CliHelper                    the library: commands, options, arguments, requirements, io service, paths
test/
  CliHelper.UnitTest           xUnit unit tests
  CliHelper.AotCompatibility   Native AOT probe, published and run by CI
```

## Package repositories

You can get the latest public releases from the [NuGet.org feed](https://www.nuget.org/profiles/etherna).

If you'd like to work with the latest internal releases, you can use our
[Etherna NuGet feed](https://nuget.etherna.io/v3/index.json) (NuGet V3).

## Contributing

Contributions are welcome. Please read [CONTRIBUTING.md](https://github.com/Etherna/cli-helper/blob/main/CONTRIBUTING.md)
and our [Code of Conduct](https://github.com/Etherna/cli-helper/blob/main/CODE_OF_CONDUCT.md) before opening a
pull request.

## Issue reports

If you've discovered a bug, or have an idea for a new feature, please report it to our issue manager based on Jira https://etherna.atlassian.net/projects/CLIH.

Detailed reports with stack traces, actual and expected behaviours are welcome.

For a security problem, don't open a public issue: follow the [security policy](https://github.com/Etherna/cli-helper/security/policy) to report it privately.

## Questions? Problems?

For questions or problems please write an email to [info@etherna.io](mailto:info@etherna.io).

## License

![LGPL Logo](https://raw.githubusercontent.com/Etherna/cli-helper/main/doc/lgplv3-with-text-154x68.png)

We use the GNU Lesser General Public License v3 or later (SPDX `LGPL-3.0-or-later`) for this project:
[COPYING.LESSER](https://github.com/Etherna/cli-helper/blob/main/COPYING.LESSER) adds the lesser terms to the GNU GPL v3 of [COPYING](https://github.com/Etherna/cli-helper/blob/main/COPYING).
If you require a custom license, you can contact us at [license@etherna.io](mailto:license@etherna.io).
