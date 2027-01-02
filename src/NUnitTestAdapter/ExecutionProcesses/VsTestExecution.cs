using NUnit.Engine;
using NUnit.VisualStudio.TestAdapter.NUnitEngine;

namespace NUnit.VisualStudio.TestAdapter.ExecutionProcesses;

public class VsTestExecution(IExecutionContext ctx) : Execution(ctx)
{
    public override bool Run(TestFilter filter, DiscoveryConverter discovery, NUnit3TestExecutor nUnit3TestExecutor)
    {
        filter = CheckVsTestFilter(filter, discovery, VsTestFilter);

        if (filter == NUnitTestFilterBuilder.NoTestsFound)
        {
            TestLog.Info("   Skipping assembly - no matching test cases found");
            return false;
        }
        return base.Run(filter, discovery, nUnit3TestExecutor);
    }

    public TestFilter CheckVsTestFilter(TestFilter filter, IDiscoveryConverter discovery, IVsTestFilter vsTestFilter)
    {
        // If we have a VSTest TestFilter, convert it to a NUnit filter
        if (vsTestFilter == null || vsTestFilter.IsEmpty)
            return filter;
        TestLog.Debug($"Microsoft Test Filter used, length: {vsTestFilter.MsTestCaseFilterExpression?.TestCaseFilterValue.Length}");
        // NOTE This overwrites filter used in call
        var filterBuilder = CreateTestFilterBuilder();
        filter = Settings.DiscoveryMethod == DiscoveryMethod.Current
            ? filterBuilder.ConvertVsTestFilterToNUnitFilter(vsTestFilter)
            : filterBuilder.ConvertMsFilterToNUnitFilter(vsTestFilter, discovery.LoadedTestCases);

        Dump?.AddXmlElement("MicrosoftTestFilter", $"{vsTestFilter.MsTestCaseFilterExpression?.TestCaseFilterValue}");
        Dump?.DumpVSInputFilter(filter, "(At Execution (Microsoft Test Filter)");

        return filter;
    }
}