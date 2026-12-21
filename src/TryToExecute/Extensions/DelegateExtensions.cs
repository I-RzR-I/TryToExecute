// ***********************************************************************
//  Assembly         : RzR.Shared.Extensions.TryToExecute
//  Author           : RzR
//  Created On       : 2026-12-21 13:47
// 
//  Last Modified By : RzR
//  Last Modified On : 2026-12-21 22:52
// ***********************************************************************
//  <copyright file="DelegateExtensions.cs" company="RzR SOFT & TECH">
//   Copyright © RzR. All rights reserved.
//  </copyright>
// 
//  <summary>
//  </summary>
// ***********************************************************************

#region U S A G E S

using System;
using System.Reflection;
using System.Runtime.CompilerServices;

#endregion

namespace TryToExecute.Extensions
{
    /// <summary>
    ///     A delegate extensions.
    /// </summary>
    internal static class DelegateExtensions
    {
        /// <summary>
        ///     A Delegate extension method that query if any method in the invocation list of 'handler'
        ///     is declared <c>async</c> (it carries the <see cref="AsyncStateMachineAttribute" />).
        ///     This is best effort: a method that wraps an async method, or a delegate created from another
        ///     delegate, is not detected, and an entry whose metadata cannot be read is treated as not async.
        /// </summary>
        /// <param name="handler">The handler to act on.</param>
        /// <returns>
        ///     True if any invocation list entry is an async method, false if not.
        /// </returns>
        internal static bool IsAsyncMethod(this Delegate handler)
        {
            foreach (var entry in handler.GetInvocationList())
            {
                try
                {
                    var method = entry.GetMethodInfo();

                    if (method.IsNotNull() && method.IsDefined(typeof(AsyncStateMachineAttribute), false))
                        return true;
                }
                catch (Exception)
                {
                    // Reflection can fail on trimmed or restricted platforms; stay permissive for this entry.
                }
            }

            return false;
        }
    }
}