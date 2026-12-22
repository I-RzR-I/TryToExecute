// ***********************************************************************
//  Assembly         : RzR.Shared.Extensions.TryToExecute
//  Author           : RzR
//  Created On       : 2026-12-22 09:00
//
//  Last Modified By : RzR
//  Last Modified On : 2026-12-22 11:22
// ***********************************************************************
//  <copyright file="HandlerTasks.cs" company="RzR SOFT & TECH">
//   Copyright © RzR. All rights reserved.
//  </copyright>
//
//  <summary>
//  </summary>
// ***********************************************************************

#region U S A G E S

using System;
using System.Threading;
using System.Threading.Tasks;
using TryToExecute.Extensions;

#endregion

namespace TryToExecute.Builder.Internal
{
    /// <summary>
    ///     Runs a Task-returning handler for the synchronous builder: starts it on the calling
    ///     thread with no <see cref="SynchronizationContext"/> and waits for it. Also rejects a null task
    ///     returned by a cancellation handler on either builder.
    /// </summary>
    internal static class HandlerTasks
    {
        /// <summary>
        ///     (Immutable) the message thrown when a handler returns a null task.
        /// </summary>
        private const string NullTaskMessage = "The handler returned a null Task.";

        /// <summary>
        ///     Returns <paramref name="task"/>, or throws <see cref="InvalidOperationException"/> when
        ///     the handler returned null.
        /// </summary>
        /// <exception cref="InvalidOperationException">
        ///     Thrown when <paramref name="task"/> is null.
        /// </exception>
        /// <param name="task">The task returned by the handler.</param>
        /// <returns>
        ///     The same <paramref name="task"/>.
        /// </returns>
        internal static Task NotNull(Task task)
            => task ?? throw new InvalidOperationException(NullTaskMessage);

        /// <summary>
        ///     Invokes <paramref name="handler"/> on the calling thread with
        ///     <see cref="SynchronizationContext.Current"/> set to null (restored afterwards) and blocks
        ///     until the returned task completes. An exception from the handler is rethrown as is.
        /// </summary>
        /// <exception cref="InvalidOperationException">
        ///     Thrown when <paramref name="handler"/> returns a null task.
        /// </exception>
        /// <param name="handler">The handler to run.</param>
        internal static void RunAndWait(Func<Task> handler)
        {
            var previous = SynchronizationContext.Current;

            Task task;
            try
            {
                // With no context, awaits inside the handler do not post back to the blocked caller, so waiting cannot deadlock.
                if (previous.IsNotNull())
                    SynchronizationContext.SetSynchronizationContext(null);

                task = handler();
            }
            finally
            {
                // The handler may have replaced the context itself; restore the caller's context in that case too.
                if (SynchronizationContext.Current != previous)
                    SynchronizationContext.SetSynchronizationContext(previous);
            }

            NotNull(task).GetAwaiter().GetResult();
        }
    }
}
