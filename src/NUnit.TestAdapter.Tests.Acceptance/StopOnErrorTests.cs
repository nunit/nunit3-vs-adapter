using NUnit.Framework;
using NUnit.VisualStudio.TestAdapter.Tests.Acceptance.WorkspaceTools;

namespace NUnit.VisualStudio.TestAdapter.Tests.Acceptance;

/// <summary>
/// StopOnError stops the run after the first failed test (issues 675 and 367).
/// The stop request reaches the framework while the next test may already be running,
/// so the tests after the failure sleep, and only the last one is checked.
/// </summary>
internal static class StopOnErrorSource
{
    public const string TestsCs = @"
        using System.Threading;
        using NUnit.Framework;

        namespace Test
        {
            public class Tests
            {
                [Test, Order(1)] public void Fails() => Assert.Fail(""first failure"");
                [Test, Order(2)] public void Wait1() => Thread.Sleep(500);
                [Test, Order(3)] public void Wait2() => Thread.Sleep(500);
                [Test, Order(4)] public void Wait3() => Thread.Sleep(500);
                [Test, Order(5)] public void Last() { }
            }
        }";

    public static void AssertStoppedAfterFailure(VSTestResult results)
    {
        Assert.Multiple(() =>
        {
            Assert.That(results.ExecutedTestNames, Does.Contain("Fails"), results.ProcessRunResult.StdOut);
            Assert.That(results.ExecutedTestNames, Does.Not.Contain("Last"), "The run did not stop after the failure");
        });
    }
}

[TestFixture("4.*")]
[TestFixture("5.0.0")]
public sealed class MtpStopOnErrorTests(string nunitVersion) : MtpCsProjAcceptanceTests
{
    protected override string Framework => Frameworks.Net80;

    protected override string NUnitPackageVersion => nunitVersion;

    protected override void AddTestsCs(IsolatedWorkspace workspace) => workspace.AddFile("Tests.cs", StopOnErrorSource.TestsCs);

    [Test, Platform("Win")]
    public void StopsAfterFirstFailure()
    {
        var workspace = Build();
        workspace.StopOnError = true;
        StopOnErrorSource.AssertStoppedAfterFailure(workspace.MtpTest(TestApplicationPath, log: TestContext.WriteLine));
    }
}

public sealed class VsTestStopOnErrorTests : CsProjAcceptanceTests
{
    protected override string Framework => Frameworks.Net80;

    protected override void AddTestsCs(IsolatedWorkspace workspace) => workspace.AddFile("Tests.cs", StopOnErrorSource.TestsCs);

    [Test, Platform("Win")]
    public void StopsAfterFirstFailure()
    {
        var workspace = Build();
        workspace.StopOnError = true;
        StopOnErrorSource.AssertStoppedAfterFailure(workspace.DotNetTest(noBuild: true, log: TestContext.WriteLine));
    }
}
