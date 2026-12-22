// ***********************************************************************
//  Assembly         : RzR.Shared.Extensions.TryToExecute
//  Author           : RzR
//  Created On       : 2025-11-16 19:11
// 
//  Last Modified By : RzR
//  Last Modified On : 2025-11-17 08:09
// ***********************************************************************
//  <copyright file="TryResult.cs" company="RzR SOFT & TECH">
//   Copyright © RzR. All rights reserved.
//  </copyright>
// 
//  <summary>
//  </summary>
// ***********************************************************************

#region U S A G E S

using System;
using TryToExecute.Extensions;

// ReSharper disable MemberCanBePrivate.Global

#endregion

namespace TryToExecute.Models
{
    /// <summary>
    ///     Encapsulates the result of a try. This class cannot be inherited.
    /// </summary>
    /// <typeparam name="T">Generic type parameter.</typeparam>
    public sealed class TryResult<T>
    {
        /// <summary>
        ///     Gets a value indicating whether the succeeded.
        /// </summary>
        /// <value>
        ///     True if succeeded, false if not.
        /// </value>
        public bool Succeeded { get; private set; }

        /// <summary>
        ///     Gets the value.
        /// </summary>
        /// <value>
        ///     The value.
        /// </value>
        public T Value { get; private set; }

        /// <summary>
        ///     Gets the exception.
        /// </summary>
        /// <value>
        ///     The exception.
        /// </value>
        public Exception Exception { get; private set; }

        /// <summary>
        ///     Gets the failure that <see cref="Exception"/> replaced, or null when there is none.
        /// </summary>
        /// <remarks>
        ///     Set only when a builder replaced an earlier failure with a different exception:
        ///     <list type="bullet">
        ///         <item><description>
        ///             <c>Fallback</c> threw (an ordinary exception, a mixed <see cref="AggregateException"/>,
        ///             an <see cref="AggregateException"/> made only of cancellations when no registered
        ///             <c>CatchCancellation</c> handler matches it, or a cancellation, including an
        ///             <see cref="AggregateException"/> made only of cancellations, when a matching
        ///             <c>CatchCancellation</c> handler is registered; untyped handlers match all):
        ///             <see cref="Exception"/> is the exception thrown by <c>Fallback</c> (for an
        ///             <see cref="AggregateException"/> made only of cancellations with a matching
        ///             <c>CatchCancellation</c> handler registered, its first inner cancellation) and this property is the
        ///             exception that triggered <c>Fallback</c>. After retries that is the last attempt's failure,
        ///             or any other exception the retry policy itself threw.
        ///         </description></item>
        ///         <item><description>
        ///             <c>CatchCancellation</c> turned a cancellation from the try block or the retry policy into this
        ///             result: this property is the most recent failure the try block threw in the same execution
        ///             that was not handled as a cancellation, for example the failed attempt before a cancelled
        ///             retry backoff.
        ///         </description></item>
        ///     </list>
        ///     It is null on success, for a plain failure (including exhausted retries), for a cancellation
        ///     with no earlier try block failure, and for results created by <see cref="FromValue"/> or
        ///     <see cref="FromException"/>.
        ///     It is never the same instance as <see cref="Exception"/> and is never an
        ///     <see cref="OperationCanceledException"/> (it can be an <see cref="AggregateException"/> that
        ///     contains cancellations). When it is not null, <see cref="Succeeded"/> is false;
        ///     <see cref="IsCanceled"/> and <see cref="Succeeded"/> do not depend on it.
        ///     It is diagnostic data: log it server-side and do not return it, or this result, in HTTP
        ///     responses.
        /// </remarks>
        /// <value>
        ///     The replaced failure, or null.
        /// </value>
        public Exception OriginalException { get; private set; }

        /// <summary>
        ///     Gets a value indicating whether the operation ended with an
        ///     <see cref="OperationCanceledException"/> (including <c>TaskCanceledException</c>).
        /// 
        /// </summary>
        /// <remarks>
        ///     Also true for timeouts that surface as <c>TaskCanceledException</c>, for example from
        ///     <c>HttpClient</c>.
        /// </remarks>
        /// <value>
        ///     True if canceled, false if not.
        /// </value>
        public bool IsCanceled => Exception.IsTypeOfOperationCancel();

        /// <summary>
        ///     Initializes a new instance of the <see cref="TryResult{T}"/> class.
        /// </summary>
        /// <param name="value">The value.</param>
        internal TryResult(T value)
        {
            Succeeded = true;
            Value = value;
            Exception = null;
        }

        /// <summary>
        ///     Initializes a new instance of the <see cref="TryResult{T}"/> class.
        /// </summary>
        /// <exception cref="ArgumentNullException">
        ///     Thrown when one or more required arguments are null.
        /// </exception>
        /// <param name="ex">The exception.</param>
        internal TryResult(Exception ex)
        {
            ex.ThrowIfArgNull(nameof(ex));

            Succeeded = false;
            Value = default;
            Exception = ex;
        }

        /// <summary>
        ///     Initializes a new instance of the <see cref="TryResult{T}"/> class for a failure that
        ///     replaced an earlier one.
        /// </summary>
        /// <param name="ex">The exception.</param>
        /// <param name="originalException">
        ///     The failure that <paramref name="ex"/> replaced, or null. The same instance as
        ///     <paramref name="ex"/> is stored as null.
        /// </param>
        internal TryResult(Exception ex, Exception originalException) : this(ex)
        {
            OriginalException = ReferenceEquals(originalException, ex) 
                ? null 
                : originalException;
        }

        /// <summary>
        ///     Creates a new object from the given value.
        /// </summary>
        /// <param name="value">The value.</param>
        /// <returns>
        ///     A TryResult&lt;T&gt;
        /// </returns>
        public static TryResult<T> FromValue(T value) => new TryResult<T>(value);

        /// <summary>
        ///     Creates a new object from the given exception.
        /// </summary>
        /// <param name="ex">The exception.</param>
        /// <returns>
        ///     A TryResult&lt;T&gt;
        /// </returns>
        public static TryResult<T> FromException(Exception ex) => new TryResult<T>(ex);
    }
}