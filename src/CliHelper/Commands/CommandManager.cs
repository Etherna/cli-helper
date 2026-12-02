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
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Etherna.CliHelper.Commands
{
    internal sealed class CommandManager(
        CommandManagerConfiguration config,
        HelpColors helpColors,
        IIoService ioService,
        IServiceProvider serviceProvider)
        : ICommandManager
    {
        // Properties.
        public HelpColors HelpColors { get; } = helpColors;
        public IIoService IoService { get; } = ioService;

        // Methods.
        public TCommand CreateCommand<TCommand>()
            where TCommand : CommandBase =>
            (TCommand)CreateCommand(typeof(TCommand));

        public CommandBase CreateCommand(Type commandType)
        {
            ArgumentNullException.ThrowIfNull(commandType);
            
            if (!config.AllCommandMaps.ContainsKey(commandType))
                throw new InvalidOperationException($"Unregistered command type {commandType.Name}");
            
            return (CommandBase)serviceProvider.GetRequiredService(commandType);
        }
        
        public async Task ExecuteAsync(ParsedCommandLine commandLine, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(commandLine);

            if (commandLine.IsHelpRequested)
            {
                CommandHelpWriter.Write(commandLine.Commands[^1].CommandMap).WriteTo(IoService, HelpColors);
                return;
            }

            await CreateCommand(commandLine.Commands[0].CommandMap.CommandType)
                .ExecutePathAsync(commandLine, cancellationToken)
                .ConfigureAwait(false);
        }

        public IEnumerable<Type> GetCommandPathTypes(Type commandType)
        {
            ArgumentNullException.ThrowIfNull(commandType);

            List<Type> commandPathTypes = [];
            var currentCommandType = commandType;
            while (currentCommandType is not null)
            {
                commandPathTypes.Insert(0, currentCommandType);
                currentCommandType = TryGetParentCommand(currentCommandType);
            }
            return commandPathTypes;
        }

        public IEnumerable<Type> GetCommandSubTypes(Type commandType) =>
            config.AllCommandMaps[commandType].SubCommandMaps.Select(m => m.CommandType);

        public Type? TryGetParentCommand(Type commandType) =>
            config.AllCommandMaps[commandType].ParentCommandMap?.CommandType;
    }
}