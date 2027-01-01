using System.Linq;

using NSubstitute;
using NUnit.Engine;
using NUnit.Framework;

using NUnit.VisualStudio.TestAdapter.ExecutionProcesses;
using NUnit.VisualStudio.TestAdapter.NUnitEngine;
using NUnit.VisualStudio.TestAdapter.Tests.NUnitEngineTests;

namespace NUnit.VisualStudio.TestAdapter.Tests;

public class ExecutionTests
{
    private static readonly TestFilter Filter = new("<filter><test re='1'>Test</test></filter>");

    private IExecutionContext ctx;
    private IAdapterSettings settings;

    [SetUp]
    public void Setup()
    {
        settings = Substitute.For<IAdapterSettings>();
        settings.DiscoveryMethod.Returns(DiscoveryMethod.Current);
        settings.UseNUnitFilter.Returns(true);
        settings.AssemblySelectLimit.Returns(1);
        settings.ExplicitMode.Returns(ExplicitModeEnum.Strict);
        ctx = Substitute.For<IExecutionContext>();
        ctx.Settings.Returns(settings);
    }

    [Test]
    public void FilterIsKeptWithoutExplicitTests([Values] bool ide, [Values] ExplicitModeEnum explicitMode)
    {
        settings.ExplicitMode.Returns(explicitMode);

        var result = CheckFilter(ide, Discover(("Test1", "Runnable"), ("Test2", "Ignored")));

        Assert.That(result, Is.SameAs(Filter));
    }

    [Test]
    public void ExplicitTestsAreNotSelectedTogetherWithOtherTests([Values] bool ide, [Values] ExplicitModeEnum explicitMode)
    {
        settings.ExplicitMode.Returns(explicitMode);

        // The full names of test cases are not always unique
        var result = CheckFilter(ide, Discover(("Test1", "Runnable"), ("Test1", "Explicit"), ("Test2", "Runnable")));

        Assert.That(result.Text, Is.EqualTo("<filter><or><id>0-1001</id><id>0-1003</id></or></filter>"));
    }

    [Test]
    public void ExplicitTestsAreSelectedAlone([Values] bool ide)
    {
        var result = CheckFilter(ide, Discover(("Test1", "Explicit"), ("Test2", "Explicit")));

        Assert.That(result.Text, Is.EqualTo("<filter><or><id>0-1001</id><id>0-1002</id></or></filter>"));
    }

    [Test]
    public void ExplicitTestsAloneAreNotRunWithExplicitModeNone([Values] bool ide)
    {
        settings.ExplicitMode.Returns(ExplicitModeEnum.None);

        var result = CheckFilter(ide, Discover(("Test1", "Explicit"), ("Test2", "Explicit")));

        Assert.That(result.Text, Is.EqualTo("<filter><test re='1'>Test</test><not><prop name='Explicit'>true</prop></not></filter>"));
    }

    private TestFilter CheckFilter(bool ide, IDiscoveryConverter discovery)
    {
        Execution sut = ide ? new IdeExecution(ctx) : new VsTestExecution(ctx);
        return sut.CheckFilterInCurrentMode(Filter, discovery);
    }

    /// <summary>
    /// The result of exploring with a filter that selects these test cases, given as name and run state.
    /// </summary>
    private DiscoveryConverter Discover(params (string Name, string RunState)[] testCases)
    {
        var nodes = testCases.Select((t, i) =>
            $"<test-case id='0-{1001 + i}' name='{t.Name}' fullname='N.Tests.{t.Name}' methodname='{t.Name}' classname='N.Tests' runstate='{t.RunState}' seed='1' />");
        var xml = $"""
            <test-run id='0' name='N.dll' fullname='N.dll' runstate='Runnable' testcasecount='{testCases.Length}'>
              <test-suite type='Assembly' id='0-1' name='N.dll' fullname='N.dll' runstate='Runnable' testcasecount='{testCases.Length}'>
                <test-suite type='TestSuite' id='0-2' name='N' fullname='N' runstate='Runnable' testcasecount='{testCases.Length}'>
                  <test-suite type='TestFixture' id='0-3' name='Tests' fullname='N.Tests' classname='N.Tests' runstate='Runnable' testcasecount='{testCases.Length}'>
                    {string.Concat(nodes)}
                  </test-suite>
                </test-suite>
              </test-suite>
            </test-run>
            """;
        var discovery = new DiscoveryConverter(Substitute.For<ITestLogger>(), settings);
        discovery.Convert(new NUnitResults(XmlHelper.CreateXmlNode(xml)), "N.dll");
        return discovery;
    }
}
