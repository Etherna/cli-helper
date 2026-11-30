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

using System.Collections.Generic;

namespace Etherna.CliHelper.Commands.Models
{
    /// <summary>
    /// The typed values of an argument, which a value requirement references.
    /// </summary>
    /// <typeparam name="TValue">The type of the values</typeparam>
    public interface ICommandArgumentValues<TValue>
    {
        // Properties.
        /// <summary>
        /// The argument of the values.
        /// </summary>
        CommandArgument Argument { get; }
        /// <summary>
        /// The values converted, in their order. None when the argument is not found in the args.
        /// </summary>
        IReadOnlyList<TValue> Values { get; }
    }
}
