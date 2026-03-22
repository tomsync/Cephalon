namespace Cephalon.Core.Interfaces;

public interface IMessageExecutor
{
    Task InvokeAsync(object message, CancellationToken ct = default);

    /// <summary>
    /// Result of the specified type, ResultModel<T> or any other type that the message handler returns.
    /// Json data returned by the message handler will be deserialized into the specified type if possible.
    /// </summary>
    /// <typeparam name="TResult">The type of the result.</typeparam>
    /// <param name="message">The message to invoke.</param>
    /// <param name="ct">A cancellation token.</param>
    /// <returns>
    /// - A task representing the asynchronous operation, with a result of the specified type.
    /// - If the message handler does not return a value, the result will be default(TResult).
    /// - If the message handler returns a value that cannot be cast to TResult, an InvalidCastException will be thrown.
    /// - If the message handler throws an exception, it will be propagated to the caller.
    /// - If the operation is canceled, a TaskCanceledException will be thrown.
    /// - If the message handler returns null and TResult is a reference type, the result will be null.
    /// </returns>
    Task<TResult> InvokeAsync<TResult>(object message, CancellationToken ct = default);
}
