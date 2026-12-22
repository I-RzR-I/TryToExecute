// ***********************************************************************
//  Assembly         : RzR.Shared.Extensions.TryToExecute
//  Author           : RzR
//  Created On       : 2026-12-21 16:00
//
//  Last Modified By : RzR
//  Last Modified On : 2026-12-21 22:53
// ***********************************************************************
//  <copyright file="CancellationSurfaceSync.cs" company="RzR SOFT & TECH">
//   Copyright © RzR. All rights reserved.
//  </copyright>
//
//  <summary>
//  </summary>
// ***********************************************************************

#region U S A G E S

using System;
using System.Runtime.ExceptionServices;
using System.Threading;
using TryToExecute.Extensions;

#endregion

namespace TryToExecute.Builder.Internal
{
    /// <summary>
    ///     Runs the try block of a single execution, surfaces an <see cref="AggregateException"/> that
    ///     contains only cancellations as its first inner cancellation (keeping the original stack trace)
    ///     when a registered cancellation handler matches that cancellation, and records the most recent
    ///     failure that is not an <see cref="OperationCanceledException"/> (including an aggregate of
    ///     cancellations that no handler matches). One instance serves one execution, so no state is
    ///     shared between executions of the builder. This class cannot be inherited.
    /// </summary>
    /// <typeparam name="T">Generic type parameter.</typeparam>
    internal sealed class CancellationSurfaceSync<T>
    {
        /// <summary>
        ///     (Immutable) the try block with token.
        /// </summary>
        private readonly Func<CancellationToken, T> _tryBlock;

        /// <summary>
        ///     (Immutable) the token passed to the try block.
        /// </summary>
        private readonly CancellationToken _cancellationToken;

        /// <summary>
        ///     (Immutable) whether a registered cancellation handler matches a given cancellation.
        /// </summary>
        private readonly Func<OperationCanceledException, bool> _handles;

        /// <summary>
        ///     Initializes a new instance of the <see cref="CancellationSurfaceSync{T}"/> class.
        /// </summary>
        /// <param name="tryBlock">The try block with token.</param>
        /// <param name="cancellationToken">The token passed to the try block.</param>
        /// <param name="handles">
        ///     Returns true when a registered cancellation handler matches the given cancellation; an
        ///     <see cref="AggregateException"/> is unwrapped only then.
        /// </param>
        internal CancellationSurfaceSync(Func<CancellationToken, T> tryBlock, CancellationToken cancellationToken, Func<OperationCanceledException, bool> handles)
        {
            _tryBlock = tryBlock;
            _cancellationToken = cancellationToken;
            _handles = handles;
        }

        /// <summary>
        ///     Gets the most recent failure thrown by the try block that is not a cancellation, or null
        ///     when there is none.
        /// </summary>
        internal Exception LastFailure { get; private set; }

        /// <summary>
        ///     Runs the try block.
        /// </summary>
        /// <exception cref="AggregateException">
        ///     Thrown when an Aggregate error condition occurs.
        /// </exception>
        /// <returns>
        ///     The try block result.
        /// </returns>
        internal T Run()
        {
            try
            {
                return _tryBlock(_cancellationToken);
            }
            catch (AggregateException aggregate) when (aggregate.TryGetCancellation(out var canceled) && _handles(canceled))
            {
                ExceptionDispatchInfo.Capture(canceled).Throw();

                throw;
            }
            catch (Exception failure) when (failure.IsTypeOfOperationCancel().IsFalse())
            {
                LastFailure = failure;

                throw;
            }
        }
    }
}
