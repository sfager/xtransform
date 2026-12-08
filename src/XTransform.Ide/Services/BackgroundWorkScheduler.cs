using System;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;

namespace XTransform.Ide.Services;

/// <summary>The default <see cref="IWorkScheduler"/>. Create it on the UI thread: results are posted to the context it was created in.</summary>
internal sealed class BackgroundWorkScheduler : IWorkScheduler
{
    private readonly SynchronizationContext _ui;

    /// <summary>Captures the current synchronization context as the UI context.</summary>
    public BackgroundWorkScheduler()
    {
        _ui = SynchronizationContext.Current ?? throw new InvalidOperationException("Create the scheduler on the UI thread.");
    }

    /// <inheritdoc />
    public IDisposable Schedule<T>(TimeSpan delay, Func<CancellationToken, T> work, Action<T> deliver)
    {
        CancellationTokenSource cts = new CancellationTokenSource();
        CancellationToken token = cts.Token;
        _ = Task.Run(async () =>
        {
            try
            {
                if (delay > TimeSpan.Zero)
                {
                    await Task.Delay(delay, token).ConfigureAwait(false);
                }

                T result = work(token);
                _ui.Post(_ =>
                {
                    if (!token.IsCancellationRequested)
                    {
                        deliver(result);
                    }
                }, null);
            }
            catch (OperationCanceledException)
            {
                // Superseded by newer work: nothing to deliver.
            }
            catch (Exception ex)
            {
                // Surface a bug in the work on the UI thread, where the application's unhandled-exception handling can report it.
                ExceptionDispatchInfo captured = ExceptionDispatchInfo.Capture(ex);
                _ui.Post(_ => captured.Throw(), null);
            }
        }, token);
        return cts;
    }
}
