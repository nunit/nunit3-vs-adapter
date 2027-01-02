using System;
using System.Linq;

using NUnit.Engine;
using NUnit.VisualStudio.TestAdapter.Dump;

using NUnit.VisualStudio.TestAdapter.NUnitEngine;

namespace NUnit.VisualStudio.TestAdapter.ExecutionProcesses;

public abstract class Execution(IExecutionContext ctx)
{
    private const string ExcludeExplicitTests = "<not><prop name='Explicit'>true</prop></not>";
    protected string TestOutputXmlFolder => ctx.TestOutputXmlFolder;
    protected ITestLogger TestLog => ctx.Log;
    protected IAdapterSettings Settings => ctx.Settings;

    protected IDumpXml Dump => ctx.Dump;
    protected IVsTestFilter VsTestFilter => ctx.VsTestFilter;

    protected INUnitEngineAdapter NUnitEngineAdapter => ctx.EngineAdapter;


    public virtual bool Run(TestFilter filter, DiscoveryConverter discovery, NUnit3TestExecutor nUnit3TestExecutor)
    {
        if (nUnit3TestExecutor.IsCancelled)
        {
            TestLog.Debug("Execution cancelled before engine run");
            return false;
        }

        filter = CheckFilterInCurrentMode(filter, discovery);
        nUnit3TestExecutor.Dump?.StartExecution(filter, "(At Execution)");

        if (nUnit3TestExecutor.IsCancelled)
        {
            TestLog.Debug("Execution cancelled after filter check");
            return false;
        }

        var converter = CreateConverter(discovery);
        using var eventListener = new NUnitEventListener(converter, nUnit3TestExecutor);
        // Synchronous events must reach the test platform while their test runs, and the XML dump is not
        // thread-safe: the run's own thread writes to it too.
        using var queuedListener = Settings.SynchronousEvents || Settings.DumpXmlTestResults
            ? null
            : new QueuedTestEventListener(eventListener.ReportEvent, () => nUnit3TestExecutor.IsCancelled, TestLog);
        ITestEventListener listener = queuedListener ?? (ITestEventListener)eventListener;

        if (nUnit3TestExecutor.IsCancelled)
        {
            TestLog.Debug("Execution cancelled before engine run start");
            return false;
        }

        nUnit3TestExecutor.LogToDump("AboutToCallEngineRun", "Engine.Run() about to be called");
        TestLog.Debug("EngineRun", "starting");

        try
        {
            var results = NUnitEngineAdapter.Run(listener, filter);
            queuedListener?.Complete();
            TestLog.Debug("EngineRun", "completed");

            nUnit3TestExecutor.LogToDump("EngineRunCompleted", "Engine.Run() completed successfully");

            if (nUnit3TestExecutor.IsCancelled)
            {
                nUnit3TestExecutor.LogToDump("SkippedTestOutput", "Test output generation skipped due to cancellation");
            }
            else
            {
                TestLog.Debug("TestOutput", "starting generation");
                nUnit3TestExecutor.LogToDump("AboutToGenerateTestOutput", "Starting test output generation");

                NUnitEngineAdapter.GenerateTestOutput(results, discovery.AssemblyPath, TestOutputXmlFolder);

                TestLog.Debug("TestOutput", "completed");
                nUnit3TestExecutor.LogToDump("TestOutputCompleted", "Test output generation completed successfully");
            }
        }
        catch (NullReferenceException)
        {
            // this happens during the run when CancelRun is called.
            TestLog.Debug("   Null ref caught - likely due to cancellation");
            nUnit3TestExecutor.LogToDump("NullRefException", "Null reference exception caught - likely due to cancellation");
        }

        return true;
    }

    public TestFilter CheckFilterInCurrentMode(TestFilter filter, IDiscoveryConverter discovery)
        => !discovery.IsDiscoveryMethodCurrent || filter.IsEmpty() ? filter : CheckFilter(filter, discovery);

    protected NUnitTestFilterBuilder CreateTestFilterBuilder()
        => new(NUnitEngineAdapter.GetService<ITestFilterService>(), Settings);
    protected ITestConverterCommon CreateConverter(DiscoveryConverter discovery) => Settings.DiscoveryMethod == DiscoveryMethod.Current ? discovery.TestConverter : discovery.TestConverterForXml;

    private TestFilter CheckFilter(TestFilter testFilter, IDiscoveryConverter discovery)
    {
        if (discovery.NoOfLoadedTestCases == 0)
            return testFilter;
        if (testFilter.IsCategoryFilter())
        {
            if (!discovery.IsExplicitRun && discovery.HasExplicitTests && Settings.ExplicitMode is ExplicitModeEnum.Strict)
            {
                var filterExt = new TestFilter(ExcludeExplicitTests);
                var combiner = new TestFilterCombiner(testFilter, filterExt);
                return combiner.GetFilter();
            }

            if (discovery.IsExplicitRun && Settings.ExplicitMode is ExplicitModeEnum.None)
            {
                var filterExt = new TestFilter(ExcludeExplicitTests);
                var combiner = new TestFilterCombiner(testFilter, filterExt);
                return combiner.GetFilter();
            }

            return testFilter;
        }

        if (testFilter.IsPartitionFilter())
        {
            return testFilter;
        }

        // The engine selects the same tests again with the filter that Explore used, so it needs no list of tests.
        if (!discovery.HasExplicitTests)
            return testFilter;

        // A filter that matches an explicit test by name also runs it, so select the tests to run one by one.
        bool runExplicit = discovery.IsExplicitRun && Settings.ExplicitMode != ExplicitModeEnum.None;
        var testCases = (runExplicit ? discovery.AllTestCases : discovery.RunnableTestCases).ToList();

        // An empty list would select the whole assembly.
        return testCases.Count == 0
            ? new TestFilterCombiner(testFilter, new TestFilter(ExcludeExplicitTests)).GetFilter()
            : NUnitTestFilterBuilder.FilterByIds(testCases);
    }
}