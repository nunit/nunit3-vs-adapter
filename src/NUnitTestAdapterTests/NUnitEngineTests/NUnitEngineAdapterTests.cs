using System;
using System.Threading;
using NSubstitute;
using NUnit.Engine;
using NUnit.Framework;
using NUnit.VisualStudio.TestAdapter.NUnitEngine;

namespace NUnit.VisualStudio.TestAdapter.Tests.NUnitEngineTests;

[TestFixture]
public class NUnitEngineAdapterTests
{
    [Test]
    public void TestXmlFileNameGeneration()
    {
            var logger = Substitute.For<ITestLogger>();
            var settings = new AdapterSettings(logger);
            settings.Load(@"<RunSettings><NUnit><WorkDirectory>c:\whatever</WorkDirectory><TestOutputXml>/my/work/dir</TestOutputXml></NUnit></RunSettings>");
            var sut = new NUnitEngineAdapter();
            sut.InitializeSettingsAndLogging(settings, logger);
            string path = sut.GetXmlFilePath("c:/", "assembly", "xml");
            Assert.That(path, Is.EqualTo("c:/assembly.xml"));
        }

    [TestCase("", "myAssemblyFilename")]
    [TestCase("<TestOutputXmlFileName>whateverFileName</TestOutputXmlFileName>", "whateverFileName")]
    public void When_setting_up_defined_result_GetTestOutputFileName_returns_defined_filename(string testOutputXmlFileNameWithoutExtensionXmlNode, string expectedFileName)
    {
            var logger = Substitute.For<ITestLogger>();
            var settings = new AdapterSettings(logger);
            settings.Load($@"<RunSettings><NUnit><WorkDirectory>c:\whatever</WorkDirectory><TestOutputXml>/my/work/dir</TestOutputXml>{testOutputXmlFileNameWithoutExtensionXmlNode}</NUnit></RunSettings>");
            var sut = new NUnitEngineAdapter();
            sut.InitializeSettingsAndLogging(settings, logger);
            string filename = sut.GetTestOutputFileName("c:/myAssemblyFilename.dll");
            Assert.That(filename, Is.EqualTo(expectedFileName));
        }

    [Test]
    public void TestXmlFileNameGenerationNewOutputXmlFileForEachRun()
    {
            var logger = Substitute.For<ITestLogger>();
            var settings = new AdapterSettings(logger);
            settings.Load(@"<RunSettings><NUnit><WorkDirectory>c:\whatever</WorkDirectory><TestOutputXml>/my/work/dir</TestOutputXml><NewOutputXmlFileForEachRun>true</NewOutputXmlFileForEachRun></NUnit></RunSettings>");
            var sut = new NUnitEngineAdapter();
            sut.InitializeSettingsAndLogging(settings, logger);
            string path = sut.GetXmlFilePath("c:/", "assembly", "xml");
            Assert.That(path, Is.EqualTo("c:/assembly.1.xml"));
        }

    // Issue 367: stop cooperatively, so teardowns run; force only when the run does not end.
    private static NUnitEngineAdapter AdapterWith(ITestRunner runner) =>
        new() { Runner = runner, StopTimeout = TimeSpan.FromMilliseconds(200) };

    [Test]
    public void StopRunIsCooperativeWhenTheRunEnds()
    {
        var runner = Substitute.For<ITestRunner>();
        runner.When(r => r.StopRun(false)).Do(_ => runner.IsTestRunning.Returns(false));
        runner.IsTestRunning.Returns(true);

        AdapterWith(runner).StopRun();

        runner.Received(1).StopRun(false);
        runner.DidNotReceive().StopRun(true);
    }

    [Test]
    public void StopRunIsForcedWhenTheRunDoesNotEnd()
    {
        var runner = Substitute.For<ITestRunner>();
        runner.IsTestRunning.Returns(true);

        AdapterWith(runner).StopRun();

        Received.InOrder(() =>
        {
            runner.StopRun(false);
            runner.StopRun(true);
        });
    }

    /// <summary>
    /// NUnit 5 supports cooperative stop only; the engine rejects a forced stop.
    /// </summary>
    [Test]
    public void StopRunDoesNotThrowWhenForcedStopIsRejected()
    {
        var runner = Substitute.For<ITestRunner>();
        runner.IsTestRunning.Returns(true);
        runner.When(r => r.StopRun(true)).Do(_ => throw new NotSupportedException("This framework supports cooperative stop only."));

        Assert.DoesNotThrow(() => AdapterWith(runner).StopRun());
    }

    [Test]
    public void RequestStopIsCooperativeAndDoesNotWait()
    {
        using var release = new ManualResetEventSlim();
        var runner = Substitute.For<ITestRunner>();
        runner.IsTestRunning.Returns(true);
        runner.When(r => r.StopRun(false)).Do(_ => release.Wait());

        var request = AdapterWith(runner).RequestStop();

        Assert.That(request.IsCompleted, Is.False, "RequestStop waited for the stop request");
        release.Set();
        Assert.That(request.Wait(TimeSpan.FromSeconds(5)), Is.True);
        runner.Received(1).StopRun(false);
        runner.DidNotReceive().StopRun(true);
        _ = runner.DidNotReceive().IsTestRunning;
    }

    [Test]
    public void RequestStopDoesNotFaultWhenTheRequestThrows()
    {
        var runner = Substitute.For<ITestRunner>();
        runner.When(r => r.StopRun(false)).Do(_ => throw new InvalidOperationException("runner closed"));

        var request = AdapterWith(runner).RequestStop();

        Assert.That(request.Wait(TimeSpan.FromSeconds(5)), Is.True);
        Assert.That(request.IsFaulted, Is.False);
    }

    [Test]
    public void StopRunWithoutRunnerDoesNothing() =>
        Assert.DoesNotThrow(() => new NUnitEngineAdapter().StopRun());
}