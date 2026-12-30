/* 
 * Copyright (c) 2015, Firely (info@fire.ly) and contributors
 * See the file CONTRIBUTORS for details.
 * 
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-net-sdk/master/LICENSE
 */

using System;
using System.Collections.Generic;
using System.Linq;

namespace Hl7.FhirPath.Expressions
{
    internal class UnknownArgCountCallSignature : CallSignature
    {
        public UnknownArgCountCallSignature(string name, Type returnType, Type argumentType = null)
            : base(name, returnType)
        {
            ArgumentType = argumentType ?? typeof(object);
        }

        /// <summary>
        /// The type of each of the arguments (after the focus), e.g. <see cref="Invokee"/> for arguments that are
        /// evaluated for each item of the focus.
        /// </summary>
        public Type ArgumentType { get; }

        override public bool Matches(string functionName, int argCount)
        {
            return functionName == Name;
        }
    }
}
