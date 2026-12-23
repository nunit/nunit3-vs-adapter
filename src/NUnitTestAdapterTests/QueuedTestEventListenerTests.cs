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
using System.Collections.Generic;
using System.Linq;
using System.Threading;

using NSubstitute;

using NUnit.Engine;
using NUnit.Framework;

namespace NUnit.VisualStudio.TestAdapter.Tests;

public class QueuedTestEventListenerTests
{
    private RecordingListener inner;
    private ITestLogger logger;
    private bool cancelled;

    [SetUp]
    public void SetUp()
    {
        inner = new RecordingListener();
        logger = Substitute.For<ITestLogger>();
        cancelled = false;
    }

    private QueuedTestEventListener CreateListener() => new(inner.OnTestEvent, () => cancelled, logger);

    [Test]
    public void CompleteWaitsForEveryEventInTheOrderSent()
    {
        var events = Enumerable.Range(0, 1000).Select(i => $"<start-test id='0-{i}' />").ToList();
        using var sut = CreateListener();

        foreach (var report in events)
            sut.OnTestEvent(report);
        sut.Complete();

        Assert.That(inner.Reports, Is.EqualTo(events));
    }

    [Test]
    public void EventsAreHandledOnAnotherThread()
    {
        using var sut = CreateListener();

        sut.OnTestEvent("<start-test id='0-1' />");
        sut.Complete();

        Assert.That(inner.ThreadIds.Single(), Is.Not.EqualTo(Environment.CurrentManagedThreadId));
    }

    [Test]
    public void EventsAfterAFailedOneAreHandled()
    {
        inner.FailOn = "<start-test id='0-1' />";
        using var sut = CreateListener();

        sut.OnTestEvent("<start-test id='0-1' />");
        sut.OnTestEvent("<start-test id='0-2' />");
        sut.Complete();

        Assert.That(inner.Reports, Is.EqualTo(new[] { "<start-test id='0-2' />" }));
        logger.Received(1).Warning(Arg.Any<string>(), Arg.Any<InvalidOperationException>());
    }

    [Test]
    public void AnEventAfterCompleteIsHandledAtOnce()
    {
        using var sut = CreateListener();
        sut.OnTestEvent("<start-test id='0-1' />");
        sut.Complete();

        sut.OnTestEvent("<test-case id='0-1' />");

        Assert.That(inner.Reports, Is.EqualTo(new[] { "<start-test id='0-1' />", "<test-case id='0-1' />" }));
        Assert.That(inner.ThreadIds.Last(), Is.EqualTo(Environment.CurrentManagedThreadId));
    }

    [Test]
    public void EventsThatArrivedBeforeACancellationAreReported()
    {
        using var release = new ManualResetEventSlim();
        inner.Gate = release;
        using var sut = CreateListener();

        sut.OnTestEvent("<start-test id='0-1' />");
        sut.OnTestEvent("<test-case id='0-1' />");
        cancelled = true;
        sut.OnTestEvent("<start-test id='0-2' />");
        release.Set();
        sut.Complete();

        Assert.That(inner.Reports, Is.EqualTo(new[] { "<start-test id='0-1' />", "<test-case id='0-1' />" }));
    }

    [Test]
    public void AFailingLoggerDoesNotStopTheEventThread()
    {
        inner.FailOn = "<start-test id='0-1' />";
        logger.When(x => x.Warning(Arg.Any<string>(), Arg.Any<Exception>()))
            .Do(_ => throw new InvalidOperationException("logger failed"));
        using var sut = CreateListener();

        sut.OnTestEvent("<start-test id='0-1' />");
        sut.OnTestEvent("<start-test id='0-2' />");
        sut.Complete();

        Assert.That(inner.Reports, Is.EqualTo(new[] { "<start-test id='0-2' />" }));
    }

    private sealed class RecordingListener
    {
        public List<string> Reports { get; } = [];
        public List<int> ThreadIds { get; } = [];
        public string FailOn { get; set; }

        // Holds the event thread until set, so that the events sent meanwhile wait in the queue.
        public ManualResetEventSlim Gate { get; set; }

        public void OnTestEvent(string report)
        {
            Gate?.Wait();
            if (report == FailOn)
                throw new InvalidOperationException("listener failed");

            // Slow enough that the events queue up behind it.
            Thread.SpinWait(100);
            Reports.Add(report);
            ThreadIds.Add(Environment.CurrentManagedThreadId);
        }
    }
}
