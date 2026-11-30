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
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;

namespace Etherna.CliHelper.Commands.Models
{
    /// <summary>
    /// Reads the definitions that an options or arguments class declares as its public properties, each one
    /// holding a single instance, in the order of the lines declaring them, the ones of a base class first. The
    /// order of the properties returned by reflection is not specified, while the lines are set by the compiler.
    /// </summary>
    internal static class DefinitionsReader
    {
        // Methods.
        /// <summary>
        /// Read the definitions declared by the owner.
        /// </summary>
        /// <param name="owner">The options or the arguments declaring the definitions</param>
        /// <param name="ownerType">The type of the owner</param>
        /// <param name="ownerName">The commands path of the owner, naming it in the errors</param>
        /// <param name="kind">The kind of the definitions in the errors, like "Option"</param>
        /// <param name="getName">The name of a definition in the errors</param>
        /// <param name="getDeclaration">The file and the line declaring a definition</param>
        /// <returns>The definitions, in their order</returns>
        /// <exception cref="InvalidOperationException">A property holds no definition, or returns a new one on
        /// every read, or two definitions of a class are declared on the same line or in different files, which
        /// leaves their order unknown</exception>
        public static TDefinition[] Read<TDefinition>(
            object owner,
            [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] Type ownerType,
            string ownerName,
            string kind,
            Func<TDefinition, string> getName,
            Func<TDefinition, (string FilePath, int Line)> getDeclaration)
            where TDefinition : class
        {
            var declaredDefinitions = ownerType.GetProperties(BindingFlags.Instance | BindingFlags.Public)
                .Where(p => typeof(TDefinition).IsAssignableFrom(p.PropertyType) && p.GetIndexParameters().Length == 0)
                .Select(p =>
                {
                    var definition = p.GetValue(owner) as TDefinition ?? throw new InvalidOperationException(
                        $"{kind} property {p.Name} of command '{ownerName}' holds no {kind.ToLowerInvariant()}");
                    if (!ReferenceEquals(definition, p.GetValue(owner)))
                        throw new InvalidOperationException(
                            $"{kind} {getName(definition)} of command '{ownerName}' must return the same instance on every read, like {{ get; }} = new(...)");

                    var declaringTypeDepth = 0;
                    for (var baseType = p.DeclaringType!.BaseType; baseType is not null; baseType = baseType.BaseType)
                        declaringTypeDepth++;

                    return (Definition: definition, DeclaringTypeDepth: declaringTypeDepth, Declaration: getDeclaration(definition));
                })
                .OrderBy(d => d.DeclaringTypeDepth)
                .ThenBy(d => d.Declaration.Line)
                .ToArray();

            // Verify the order of the definitions of each class: one file, a line each.
            for (var i = 1; i < declaredDefinitions.Length; i++)
            {
                var (previous, current) = (declaredDefinitions[i - 1], declaredDefinitions[i]);
                if (previous.DeclaringTypeDepth != current.DeclaringTypeDepth)
                    continue;

                if (previous.Declaration.FilePath != current.Declaration.FilePath)
                    throw new InvalidOperationException(
                        $"{kind}s {getName(previous.Definition)} and {getName(current.Definition)} of command '{ownerName}' are declared in different files, so their order is unknown");
                if (previous.Declaration.Line == current.Declaration.Line)
                    throw new InvalidOperationException(
                        $"{kind}s {getName(previous.Definition)} and {getName(current.Definition)} of command '{ownerName}' are declared on the same line, so their order is unknown");
            }

            return [.. declaredDefinitions.Select(d => d.Definition)];
        }
    }
}
