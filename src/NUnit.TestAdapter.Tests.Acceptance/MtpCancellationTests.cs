using System;
using System.IO;
using NUnit.Framework;
using NUnit.VisualStudio.TestAdapter.Tests.Acceptance.WorkspaceTools;

namespace NUnit.VisualStudio.TestAdapter.Tests.Acceptance;

/// <summary>
/// Issue 367 and the earlier MTP cancellation issues 1282 and 1361: a cancelled run must end,
/// without starting new tests, and a new run must work afterwards.
/// The MTP application timeout cancels the run the same way Ctrl+C in dotnet test does.
/// </summary>
public sealed class MtpCancellationTests : MtpCsProjAcceptanceTests
{
    private static readonly TimeSpan MaxRunTime = TimeSpan.FromSeconds(60);

    protected override string Framework => Frameworks.Net80;

    protected override void AddTestsCs(IsolatedWorkspace workspace) => workspace.AddFile("Tests.cs", @"
        using System;
        using System.IO;
        using System.Threading;
        using NUnit.Framework;

        namespace Test
        {
            public class Tests
            {
                [Test, Order(1)]
                public void Slow() => Thread.Sleep(4000);

                [Test, Order(2)]
                public void After() => File.WriteAllText(Path.Combine(AppContext.BaseDirectory, ""after-ran.txt""), """");
            }
        }");

    [Test, Platform("Win")]
    public void CancelledRunEndsAndNextRunWorks()
    {
        var workspace = Build();
        var marker = Path.Combine(workspace.Directory, $@"bin\Debug\{Framework}\after-ran.txt");

        workspace.MtpRun(TestApplicationPath, ["--timeout", "1s"], MaxRunTime, TestContext.WriteLine);
        Assert.That(marker, Does.Not.Exist, "A test started after the run was cancelled");

        var rerun = workspace.MtpRun(TestApplicationPath, [], MaxRunTime, TestContext.WriteLine);
        Assert.Multiple(() =>
        {
            Assert.That(rerun.ExitCode, Is.Zero, rerun.StdOut);
            Assert.That(marker, Does.Exist, "The new run did not run all tests");
        });
    }
}
