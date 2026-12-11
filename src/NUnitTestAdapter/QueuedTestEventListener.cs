// ***********************************************************************
// Copyright (c) 2026 Charlie Poole, Terje Sandstrom
//
// Permission is hereby granted, free of charge, to any person obtaining
// a copy of this software and associated documentation files (the
// "Software"), to deal in the Software without restriction, including
// without limitation the rights to use, copy, modify, merge, publish,
// distribute, sublicense, and/or sell copies of the Software, and to
// permit persons to whom the Software is furnished to do so, subject to
// the following conditions:
//
// The above copyright notice and this permission notice shall be
// included in all copies or substantial portions of the Software.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND,
// EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF
// MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND
// NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE
// LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION
// OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION
// WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
// ***********************************************************************

using System;
using System.Collections.Concurrent;
#if NET462
using System.Runtime.Remoting;
#endif
using System.Threading;

using NUnit.Engine;

namespace NUnit.VisualStudio.TestAdapter;

/// <summary>
/// Passes the test events of a run to another listener on a thread of its own, in the order they arrive.
/// </summary>
/// <remarks>
/// The framework raises every event of a run on one thread, and raises the next one only when the
/// listener has returned. Turning an event into a test result and reporting it to the test platform
/// takes as long as producing it, so the two run side by side instead of one after the other.
/// Whether an event is reported is decided when it arrives, as when the listener is called directly: an event
/// that arrives after the run has been cancelled is dropped, and one that arrived before is reported even if
/// the run is cancelled while it waits. <see cref="Complete"/> waits until every event has been handled.
/// </remarks>
public sealed class QueuedTestEventListener :
#if NET462
    MarshalByRefObject,
#endif
    ITestEventListener, IDisposable
{
    private readonly Action<string> reportEvent;
    private readonly Func<bool> isCancelled;
    private readonly ITestLogger logger;
    private readonly BlockingCollection<string> events = new();
    private readonly Thread thread;
    private volatile bool completed;
    private bool disposed;

    /// <param name="reportEvent">Reports an event, whether or not the run has been cancelled since it arrived.</param>
    /// <param name="isCancelled">Whether the run has been cancelled.</param>
    /// <param name="logger">Where an exception while reporting an event goes.</param>
    public QueuedTestEventListener(Action<string> reportEvent, Func<bool> isCancelled, ITestLogger logger)
    {
        this.reportEvent = reportEvent;
        this.isCancelled = isCancelled;
        this.logger = logger;
        thread = new Thread(HandleEvents)
        {
            IsBackground = true,
            Name = "NUnit3TestAdapter.EventListener"
        };
        thread.Start();
    }

#if NET462
    public override object InitializeLifetimeService()
    {
        // An infinite lease, as for NUnitEventListener: Dispose disconnects it.
        return null;
    }
#endif

    public void OnTestEvent(string report)
    {
        if (isCancelled())
            return;

        if (!completed)
        {
            try
            {
                events.Add(report);
                return;
            }
            catch (InvalidOperationException)
            {
                // Completed in the meantime.
            }
        }

        // An event after the run has completed: handle it here, after those already queued.
        thread.Join();
        HandleEvent(report);
    }

    /// <summary>
    /// Waits until every event received so far has been handled.
    /// </summary>
    public void Complete()
    {
        completed = true;
        events.CompleteAdding();
        thread.Join();
    }

    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
        Complete();
        events.Dispose();
#if NET462
        RemotingServices.Disconnect(this);
#endif
    }

    private void HandleEvents()
    {
        foreach (var report in events.GetConsumingEnumerable())
            HandleEvent(report);
    }

    private void HandleEvent(string report)
    {
        try
        {
            reportEvent(report);
        }
        catch (Exception ex)
        {
            // The thread must go on: an exception here would end the process.
            try
            {
                logger.Warning("Error processing a test event", ex);
            }
            catch
            {
                // The logger failed too, and there is nowhere left to report it.
            }
        }
    }
}
