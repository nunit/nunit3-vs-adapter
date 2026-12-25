using System;
using System.Linq;
using Microsoft.VisualStudio.TestPlatform.ObjectModel;
using Microsoft.VisualStudio.TestPlatform.ObjectModel.Logging;
using NUnit.Framework;
using NUnit.VisualStudio.TestAdapter.Tests.Fakes;

namespace NUnit.VisualStudio.TestAdapter.Tests;

/// <summary>
/// Issue 1515. Uses real AdapterSettings, so the defaults set by AgentMode are part of what is tested.
/// AgentMode is always set explicitly, because Auto depends on the environment the tests run in.
/// </summary>
public class TestOutputPolicyTests
{
    private const string Off = "<AgentMode>Off</AgentMode>";
    private const string On = "<AgentMode>On</AgentMode>";

    private static TestOutputPolicy PolicyFor(string nunitSettings)
    {
        var settings = new AdapterSettings(new TestLogger(new MessageLoggerStub()));
        settings.Load($"<RunSettings><NUnit>{nunitSettings}</NUnit></RunSettings>");
        return new TestOutputPolicy(settings);
    }

    [TestCase(TestOutcome.Passed)]
    [TestCase(TestOutcome.Failed)]
    [TestCase(TestOutcome.Skipped)]
    [TestCase(TestOutcome.None)]
    public void OffShowsEverythingByDefault(TestOutcome outcome)
    {
        var policy = PolicyFor(Off);
        Assert.Multiple(() =>
        {
            Assert.That(policy.ShowsConsoleOutput, Is.True);
            Assert.That(policy.ShowsReason(outcome), Is.True);
            Assert.That(policy.ShowsLiveOutput(isErrorStream: false), Is.True);
            Assert.That(policy.ShowsLiveOutput(isErrorStream: true), Is.True);
            Assert.That(policy.ConsoleOutputLevel, Is.EqualTo(TestMessageLevel.Informational));
            Assert.That(policy.StackTraceFor("trace", isParentFailure: false), Is.EqualTo("trace"));
        });
    }

    [TestCase(TestOutcome.Passed)]
    [TestCase(TestOutcome.Failed)]
    [TestCase(TestOutcome.Skipped)]
    public void OffWithConsoleOutZeroShowsAndCollectsNothing(TestOutcome outcome)
    {
        var policy = PolicyFor(Off + "<ConsoleOut>0</ConsoleOut>");
        Assert.Multiple(() =>
        {
            Assert.That(policy.ShowsConsoleOutput, Is.False);
            Assert.That(policy.ShowsReason(outcome), Is.False);
            Assert.That(policy.CollectsOutput(isErrorStream: false), Is.False);
            Assert.That(policy.CollectsOutput(isErrorStream: true), Is.False);
        });
    }

    [Test]
    public void OffWithConsoleOutTwoSendsWarnings()
    {
        Assert.That(PolicyFor(Off + "<ConsoleOut>2</ConsoleOut>").ConsoleOutputLevel, Is.EqualTo(TestMessageLevel.Warning));
    }

    [Test]
    public void OffHonoursExplicitShowStdoutFailed()
    {
        var policy = PolicyFor(Off + "<ShowStdout>Failed</ShowStdout>");
        Assert.Multiple(() =>
        {
            Assert.That(policy.ShowsConsoleOutput, Is.False);
            Assert.That(policy.ShowsLiveOutput(isErrorStream: false), Is.False);
            Assert.That(policy.CollectsOutput(isErrorStream: false), Is.True);
            Assert.That(policy.ShowsLiveOutput(isErrorStream: true), Is.True);
        });
    }

    [Test]
    public void OnLeavesOutputToTheTestResult()
    {
        var policy = PolicyFor(On);
        Assert.Multiple(() =>
        {
            Assert.That(policy.ShowsConsoleOutput, Is.False);
            Assert.That(policy.ShowsLiveOutput(isErrorStream: false), Is.False);
            Assert.That(policy.ShowsLiveOutput(isErrorStream: true), Is.False);
            Assert.That(policy.CollectsOutput(isErrorStream: false), Is.True);
            Assert.That(policy.CollectsOutput(isErrorStream: true), Is.True);
        });
    }

    [TestCase(TestOutcome.Failed, true)]
    [TestCase(TestOutcome.Skipped, false)]
    [TestCase(TestOutcome.None, false)]
    [TestCase(TestOutcome.Passed, false)]
    public void OnShowsReasonsOfFailedTestsOnly(TestOutcome outcome, bool expected)
    {
        Assert.That(PolicyFor(On).ShowsReason(outcome), Is.EqualTo(expected));
    }

    [Test]
    public void OnFiltersStackTraces()
    {
        const string trace = """
               at Noise.Level2() in Noise.cs:line 25
               at NUnit.Framework.Internal.Commands.TestMethodCommand.Execute(TestExecutionContext context)
            """;
        Assert.That(PolicyFor(On).StackTraceFor(trace, isParentFailure: false), Is.EqualTo("   at Noise.Level2() in Noise.cs:line 25"));
    }

    [Test]
    public void FilterKeepsMoveNextFrames()
    {
        const string trace = """
               at MyTests.<TestAsync>d__0.MoveNext() in Tests.cs:line 12
               at System.Runtime.CompilerServices.TaskAwaiter.ThrowForNonSuccess(Task task)
               at App.CustomEnumerator.MoveNext() in CustomEnumerator.cs:line 42
            """;
        Assert.That(StackTraceFilter.Apply(trace), Is.EqualTo(
            "   at MyTests.<TestAsync>d__0.MoveNext() in Tests.cs:line 12" + Environment.NewLine +
            "   at App.CustomEnumerator.MoveNext() in CustomEnumerator.cs:line 42"));
    }

    /// <summary>
    /// Issue 1577. The frames NUnit uses to invoke the test say nothing about the user's code.
    /// </summary>
    [Test]
    public void FilterRemovesReflectionInvokeFrames()
    {
        const string trace = """
               at MyTests.ThatClientIdIsDifferent() in Tests.cs:line 12
               at System.RuntimeMethodHandle.InvokeMethod(Object target, Void** arguments, Signature sig, Boolean isConstructor)
               at System.Reflection.MethodBaseInvoker.InvokeWithNoArgs(Object obj, BindingFlags invokeAttr)
            """;
        Assert.That(StackTraceFilter.Apply(trace), Is.EqualTo("   at MyTests.ThatClientIdIsDifferent() in Tests.cs:line 12"));
    }

    [Test]
    public void FilterRemovesReflectionInvokeFramesOnNetFramework()
    {
        const string trace = """
               at MyTests.ThatClientIdIsDifferent() in Tests.cs:line 12
               at System.RuntimeMethodHandle.InvokeMethod(Object target, Object[] arguments, Signature sig, Boolean constructor)
               at System.Reflection.RuntimeMethodInfo.UnsafeInvokeInternal(Object obj, Object[] parameters, Object[] arguments)
               at System.Reflection.RuntimeMethodInfo.Invoke(Object obj, BindingFlags invokeAttr, Binder binder, Object[] parameters, CultureInfo culture)
            """;
        Assert.That(StackTraceFilter.Apply(trace), Is.EqualTo("   at MyTests.ThatClientIdIsDifferent() in Tests.cs:line 12"));
    }

    [Test]
    public void FilterKeepsReflectionFramesFromTheTestsOwnCalls()
    {
        const string trace = """
               at App.Plugin..ctor() in Plugin.cs:line 8
               at System.Reflection.RuntimeConstructorInfo.Invoke(BindingFlags invokeAttr, Binder binder, Object[] parameters, CultureInfo culture)
               at System.Activator.CreateInstance(Type type, Boolean nonPublic, Boolean wrapExceptions)
               at MyTests.PluginLoads() in Tests.cs:line 20
            """;
        var expected = trace.Replace("\r\n", "\n").Replace("\n", Environment.NewLine);
        Assert.That(StackTraceFilter.Apply(trace), Is.EqualTo(expected));
    }

    [Test]
    public void FilterKeepsInvokeFramesFromTheTestsOwnInvokeCall()
    {
        const string trace = """
               at App.Plugin.Run(Int32 count) in Plugin.cs:line 8
               at System.RuntimeMethodHandle.InvokeMethod(Object target, Void** arguments, Signature sig, Boolean isConstructor)
               at System.Reflection.MethodBaseInvoker.InvokeWithOneArg(Object obj, BindingFlags invokeAttr, Binder binder, Object[] parameters, CultureInfo culture)
               at System.Reflection.RuntimeMethodInfo.Invoke(Object obj, BindingFlags invokeAttr, Binder binder, Object[] parameters, CultureInfo culture)
               at MyTests.PluginRuns() in Tests.cs:line 20
               at System.RuntimeMethodHandle.InvokeMethod(Object target, Void** arguments, Signature sig, Boolean isConstructor)
               at System.Reflection.MethodBaseInvoker.InvokeWithNoArgs(Object obj, BindingFlags invokeAttr)
            """;
        var lines = trace.Replace("\r\n", "\n").Split('\n');
        var expected = string.Join(Environment.NewLine, lines.Take(5));
        Assert.That(StackTraceFilter.Apply(trace), Is.EqualTo(expected));
    }

    [Test]
    public void FilterRemovesInvokeFramesAtTheEndOfEachNumberedTrace()
    {
        const string trace = """
               at MyTests.ThatClientIdIsDifferent() in Tests.cs:line 12
               at System.RuntimeMethodHandle.InvokeMethod(Object target, Void** arguments, Signature sig, Boolean isConstructor)
            1)    at MyTests.ThatClientIdIsDifferent() in Tests.cs:line 12
               at System.Reflection.MethodBaseInvoker.InvokeWithNoArgs(Object obj, BindingFlags invokeAttr)
            """;
        Assert.That(StackTraceFilter.Apply(trace), Is.EqualTo(
            "   at MyTests.ThatClientIdIsDifferent() in Tests.cs:line 12" + Environment.NewLine +
            "1)    at MyTests.ThatClientIdIsDifferent() in Tests.cs:line 12"));
    }

    [TestCase("Full", false, "trace")]
    [TestCase("Full", true, "trace")]
    [TestCase("None", false, null)]
    public void StackTraceFollowsStackTraceMode(string mode, bool isParentFailure, string expected)
    {
        var policy = PolicyFor(Off + $"<StackTrace>{mode}</StackTrace>");
        Assert.That(policy.StackTraceFor("trace", isParentFailure), Is.EqualTo(expected));
    }

    [Test]
    public void StackTraceForSuitesCanBeTurnedOffSeparately()
    {
        var policy = PolicyFor(Off + "<IncludeStackTraceForSuites>false</IncludeStackTraceForSuites>");
        Assert.Multiple(() =>
        {
            Assert.That(policy.StackTraceFor("trace", isParentFailure: true), Is.Null);
            Assert.That(policy.StackTraceFor("trace", isParentFailure: false), Is.EqualTo("trace"));
        });
    }
}
