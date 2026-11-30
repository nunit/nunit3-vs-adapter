using System;
using System.IO;
using NUnit.Framework;
using NUnit.VisualStudio.TestAdapter.Tests.Acceptance.WorkspaceTools;

namespace NUnit.VisualStudio.TestAdapter.Tests.Acceptance;

/// <summary>
/// Issue 367 and the earlier MTP cancellation issues 1282 and 1361: a cancelled run stops cooperatively,
/// so the running test finishes with its teardown, no new test starts, and a new run works afterwards.
/// The MTP application timeout cancels the run the same way Ctrl+C in dotnet test does.
/// NUnit 5 rejects a forced stop, so before issue 367 no stop reached it at all.
/// NUnit 5.0.0 does not cancel the test's CancellationToken on a stop; that comes with NUnit 5.1.
/// </summary>
[TestFixture("4.*")]
[TestFixture("5.0.0")]
public sealed class MtpCancellationTests(string nunitVersion) : MtpCsProjAcceptanceTests
{
    private static readonly TimeSpan MaxRunTime = TimeSpan.FromSeconds(60);

    protected override string Framework => Frameworks.Net80;

    protected override string NUnitPackageVersion => nunitVersion;

    protected override void AddTestsCs(IsolatedWorkspace workspace) => workspace.AddFile("Tests.cs", @"
        using System;
        using System.IO;
        using System.Threading;
        using NUnit.Framework;

        namespace Test
        {
            public class Tests
            {
                private static void Mark(string name) => File.WriteAllText(Path.Combine(AppContext.BaseDirectory, name + "".txt""), """");

                [TearDown]
                public void TearDown() => Mark(TestContext.CurrentContext.Test.MethodName + ""-teardown"");

                [Test, Order(1)]
                public void Slow()
                {
                    Mark(""slow-started"");
                    Thread.Sleep(4000);
                }

                [Test, Order(2)]
                public void After() => Mark(""after-ran"");
            }
        }");

    [Test, Platform("Win")]
    public void CancelledRunEndsAndNextRunWorks()
    {
        var workspace = Build();
        string Marker(string name) => Path.Combine(workspace.Directory, $@"bin\Debug\{Framework}\{name}.txt");

        // The timeout cancels the run while Slow sleeps
        workspace.MtpRun(TestApplicationPath, ["--timeout", "3s"], MaxRunTime, TestContext.WriteLine);
        Assert.Multiple(() =>
        {
            Assert.That(Marker("slow-started"), Does.Exist, "Slow did not start before the run was cancelled");
            Assert.That(Marker("Slow-teardown"), Does.Exist, "The teardown of the running test did not run");
            Assert.That(Marker("after-ran"), Does.Not.Exist, "A test started after the run was cancelled");
        });

        var rerun = workspace.MtpRun(TestApplicationPath, [], MaxRunTime, TestContext.WriteLine);
        Assert.Multiple(() =>
        {
            Assert.That(rerun.ExitCode, Is.Zero, rerun.StdOut);
            Assert.That(Marker("after-ran"), Does.Exist, "The new run did not run all tests");
        });
    }
}
