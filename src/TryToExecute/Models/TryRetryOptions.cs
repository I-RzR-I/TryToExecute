// ***********************************************************************
//  Assembly         : RzR.Shared.Extensions.TryToExecute
//  Author           : RzR
//  Created On       : 2025-11-17 00:11
// 
//  Last Modified By : RzR
//  Last Modified On : 2025-11-17 09:28
// ***********************************************************************
//  <copyright file="TryRetryOptions.cs" company="RzR SOFT & TECH">
//   Copyright © RzR. All rights reserved.
//  </copyright>
// 
//  <summary>
//  </summary>
// ***********************************************************************

#region U S A G E S

using System;
using TryToExecute.Enums;
using TryToExecute.Extensions;

#endregion

namespace TryToExecute.Models
{
    /// <summary>
    ///     A try retry options. This class cannot be inherited.
    /// </summary>
    public sealed class TryRetryOptions
    {
        /// <summary>
        ///     Gets or sets the maximum attempts.
        /// </summary>
        /// <value>
        ///     The maximum attempts. Total attempts (including first).
        /// </value>
        public int MaxAttempts { get; set; } = 3;

        /// <summary>
        ///     Gets or sets the base delay.
        /// </summary>
        /// <value>
        ///     The base delay. Default value is 200 milliseconds.
        /// </value>
        public TimeSpan BaseDelay { get; set; } = TimeSpan.FromMilliseconds(200);

        /// <summary>
        ///     Gets or sets the factor.
        /// </summary>
        /// <value>
        ///     The factor. Exponential factor (<see cref="TryRetryBackoffStrategy.Exponential"/>).
        /// </value>
        public double Factor { get; set; } = 2.0;

        /// <summary>
        ///     Gets or sets a value indicating whether this object use jitter.
        /// </summary>
        /// <value>
        ///     True if it uses jitter, false if not.
        /// </value>
        public bool UseJitter { get; set; } = true;

        /// <summary>
        ///     Gets or sets the strategy.
        /// </summary>
        /// <value>
        ///     The strategy. Default value <see cref="TryRetryBackoffStrategy.Exponential"/>.
        /// </value>
        public TryRetryBackoffStrategy Strategy { get; set; } = TryRetryBackoffStrategy.Exponential;

        /// <summary>
        ///     Predicate that decides whether an exception is transient and should be retried. Default:
        ///     retry on everything except OperationCanceledException.
        /// </summary>
        /// <remarks>
        ///     <para>
        ///         It is not called for an <see cref="OperationCanceledException"/>, which is never retried.
        ///     </para>
        ///     <para>
        ///         An <see cref="AggregateException"/> made only of cancellations (for example from
        ///         <c>.Result</c> on a canceled task) is not an <see cref="OperationCanceledException"/>, so by
        ///         default it is retried. To stop that, return false for it here, or register on the builder a
        ///         <c>CatchCancellation</c> handler that matches the cancellation (untyped handlers match all; the
        ///         aggregate is matched by its first inner cancellation).
        ///     </para>
        ///     <para>
        ///         If this callback throws, that exception replaces the attempt's failure and the policy throws
        ///         it without further attempts. On the builder it is then handled like an exception from the try
        ///         block.
        ///     </para>
        /// </remarks>
        /// <value>
        ///     The func should retry on.
        /// </value>
        public Func<Exception, bool> ShouldRetryOn { get; set; }

        /// <summary>
        ///     Optional callback invoked with (attempt, exception) after every failed attempt that did not
        ///     throw an <see cref="OperationCanceledException"/>, including the last one and one that
        ///     <see cref="ShouldRetryOn"/> declines to retry.
        /// </summary>
        /// <remarks>
        ///     It runs before <see cref="ShouldRetryOn"/>. The attempt is 1-based (1 = the first attempt
        ///     failed). It is not invoked for an <see cref="OperationCanceledException"/>, and exceptions it
        ///     throws are ignored.
        /// </remarks>
        /// <value>
        ///     The on retry.
        /// </value>
        public Action<int, Exception> OnRetry { get; set; }

        /// <summary>
        ///     A provider that returns a random double in [0,1). Provided so tests can inject
        ///     deterministic values. Default uses System.Random.
        /// </summary>
        /// <remarks>
        ///     Called only when <see cref="UseJitter"/> is true, to compute the wait before the next attempt. If
        ///     it throws, that exception replaces the attempt's failure and is thrown from the policy without
        ///     further attempts; on the builder it is then handled like an exception from the try block.
        /// </remarks>
        /// <value>
        ///     The random provider.
        /// </value>
        public Func<double> RandomProvider { get; set; }

        /// <summary>
        ///     (Immutable) shared random instance used by the default <see cref="RandomProvider"/>.
        /// </summary>
        private static readonly Random _sharedRandom = new Random();

        /// <summary>
        ///     (Immutable) synchronization object guarding access to <see cref="_sharedRandom"/>, since
        ///     <see cref="Random"/> is not thread-safe.
        /// </summary>
        private static readonly object _randomLock = new object();

        /// <summary>
        ///     Initializes a new instance of the <see cref="TryRetryOptions"/> class.
        /// </summary>
        public TryRetryOptions()
        {
            ShouldRetryOn = ex => ex.IsTypeOfOperationCancel().IsFalse();
            RandomProvider = NextRandom;
        }

        /// <summary>
        ///     Returns the next random double in [0,1) using the shared <see cref="Random"/> instance,
        ///     guarded by a lock since <see cref="Random"/> is not thread-safe.
        /// </summary>
        /// <returns>
        ///     A random double in [0,1).
        /// </returns>
        private static double NextRandom()
        {
            lock (_randomLock)
                return _sharedRandom.NextDouble();
        }
    }
}