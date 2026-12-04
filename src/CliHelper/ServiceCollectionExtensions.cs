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
using Etherna.CliHelper.Services;
using Microsoft.Extensions.DependencyInjection;
using System.Diagnostics.CodeAnalysis;

namespace Etherna.CliHelper
{
    /// <summary>
    /// Extensions registering CliHelper on a service collection.
    /// </summary>
    public static class ServiceCollectionExtensions
    {
        /// <summary>
        /// Register the command manager, with the io service the commands read and write through and its options,
        /// and the colors of the help. The commands are added on the returned configuration.
        /// The io service is a singleton: the commands and every service receiving it from the container write
        /// through the same instance, so a line written by one ends the progress another one left open. An
        /// instance created outside the container doesn't know about it.
        /// </summary>
        /// <typeparam name="TIoService">The io service implementation, like <see cref="ConsoleIoService"/></typeparam>
        /// <param name="services">The service collection</param>
        /// <param name="helpColors">The colors of the help: <see cref="HelpColors.Default"/> when null, and
        /// <see cref="HelpColors.None"/> for none</param>
        /// <param name="ioServiceOptions">The options of the io service, registered for its constructor to
        /// receive: the defaults of <see cref="IoServiceOptions"/> when null</param>
        /// <returns>The configuration to add the root commands on</returns>
        public static ICommandManagerConfiguration AddCliHelper<
            [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)]TIoService>(
            this IServiceCollection services,
            HelpColors? helpColors = null,
            IoServiceOptions? ioServiceOptions = null)
            where TIoService : class, IIoService
        {
            var config = new CommandManagerConfiguration(services);

            // Add singleton services.
            services.AddSingleton<IIoService, TIoService>();
            services.AddSingleton(ioServiceOptions ?? new IoServiceOptions());
            services.AddSingleton<ICommandManager>(
                sp =>
                {
                    var ioService = sp.GetRequiredService<IIoService>();
                    return new CommandManager(config, helpColors ?? HelpColors.Default, ioService, sp);
                });
            
            // Return configuration.
            return config;
        }
    }
}