using System;
using System.Threading;

namespace XTransform.Ide.Services;

/// <summary>Runs delayed background work and hands its result back on the UI thread.</summary>
internal interface IWorkScheduler
{
    /// <summary>
    /// Waits <paramref name="delay"/>, runs <paramref name="work"/> off the UI thread, then calls <paramref name="deliver"/> on the UI thread.
    /// Disposing the returned handle before that stops the work (its token is cancelled) and suppresses the delivery.
    /// </summary>
    /// <typeparam name="T">The result of the work.</typeparam>
    /// <param name="delay">How long to wait first.</param>
    /// <param name="work">The background work.</param>
    /// <param name="deliver">Receives the result on the UI thread.</param>
    /// <returns>A handle that cancels the work.</returns>
    public IDisposable Schedule<T>(TimeSpan delay, Func<CancellationToken, T> work, Action<T> deliver);
}
