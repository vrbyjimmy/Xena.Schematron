using System.Runtime.ExceptionServices;

namespace Xena.Schematron.Evaluation;

/// <summary>
/// Runs the work of each index on threads of a given stack size, at most a given number of them at once. The task ends when
/// all work is done; the first failure stops the rest and is the failure of the task, a cancellation its cancellation.
/// </summary>
internal static class DeepStackRunner
{
    public static Task RunAsync(int count, int maxThreads, int stackSize, Action<int, CancellationToken> work, CancellationToken cancellationToken)
    {
        if (count == 0)
        {
            return Task.CompletedTask;
        }

        cancellationToken.ThrowIfCancellationRequested();

        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var stopping = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var stop = stopping.Token;
        var threads = Math.Clamp(maxThreads, 1, count);
        var running = threads;
        var next = -1;
        ExceptionDispatchInfo? failure = null;

        for (var t = 0; t < threads; t++)
        {
            var thread = new Thread(
                () =>
                {
                    try
                    {
                        for (var index = Interlocked.Increment(ref next); index < count; index = Interlocked.Increment(ref next))
                        {
                            stop.ThrowIfCancellationRequested();
                            work(index, stop);
                        }
                    }
                    catch (OperationCanceledException) when (stop.IsCancellationRequested)
                    {
                        // cancelled, or stopped by the failure of another thread
                    }
                    catch (Exception ex)
                    {
                        Interlocked.CompareExchange(ref failure, ExceptionDispatchInfo.Capture(ex), null);
                        stopping.Cancel();
                    }
                    finally
                    {
                        if (Interlocked.Decrement(ref running) == 0)
                        {
                            if (failure is not null)
                            {
                                completion.SetException(failure.SourceException);
                            }
                            else if (cancellationToken.IsCancellationRequested)
                            {
                                completion.SetCanceled(cancellationToken);
                            }
                            else
                            {
                                completion.SetResult();
                            }

                            stopping.Dispose();
                        }
                    }
                },
                stackSize)
            {
                IsBackground = true,
                Name = "Xena.Schematron",
            };

            thread.Start();
        }

        return completion.Task;
    }
}
