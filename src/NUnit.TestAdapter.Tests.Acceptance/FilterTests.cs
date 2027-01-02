using NUnit.Framework;
using NUnit.VisualStudio.TestAdapter.Tests.Acceptance.WorkspaceTools;

namespace NUnit.VisualStudio.TestAdapter.Tests.Acceptance;

public sealed class FilterTests : CsProjAcceptanceTests
{
    protected override void AddTestsCs(IsolatedWorkspace workspace)
    {
        workspace.AddFile("Tests.cs", @"
                using NUnit.Framework;

                namespace Filter
                {
                    public class Tests
                    {
        
                        [Test,Category(""FooGroup""),Category(""AllGroup"")]
                        public void Foo()
                        {
                            Assert.Pass();
                        }

                        [Test,Explicit,Category(""IsExplicit""),Category(""FooGroup""),Category(""AllGroup"")]
                        public void FooExplicit()
                        {
                            Assert.Pass();
                        }

                        [Test, Category(""BarGroup""),Category(""AllGroup"")]
                        public void Bar()
                        {
                            Assert.Pass();
                        }
                    }
                }");
    }

    protected override string Framework => Frameworks.Net80;

    [Test, Platform("Win")]
    [TestCase(NoFilter, 2, 3)]
    [TestCase("TestCategory=FooGroup", 1, 2)]
    [TestCase("TestCategory!=BarGroup", 1, 2)]
    [TestCase("TestCategory=IsExplicit", 1, 1)]
    [TestCase("FullyQualifiedName=Filter.Tests.Foo", 1, 1)]
    [TestCase("FullyQualifiedName!=Filter.Tests.Foo", 1, 1)]
    [TestCase("TestCategory!=AllGroup", 0, 0)]
    [TestCase("TestCategory=BarGroup", 1, 1)]
    [TestCase("FullyQualifiedName~Filter.Tests.Foo", 1, 1)]
    [TestCase("FullyQualifiedName~Foo", 1, 1)]
    // [TestCase(@"TestThatDontExistHere", 0, 0)]
    public void Filter_DotNetTest(string filter, int executed, int total)
    {
        var workspace = Build();
        var results = workspace.DotNetTest(filter, true, true, TestContext.WriteLine);
        Verify(executed, total, results);
    }

    [Test, Platform("Win")]
    [TestCase(NoFilter, 2, 3)]
    [TestCase("TestCategory=FooGroup", 1, 2)]
    [TestCase("TestCategory!=BarGroup", 1, 2)]
    [TestCase("TestCategory=IsExplicit", 1, 1)]
    [TestCase("FullyQualifiedName=Filter.Tests.Foo", 1, 1)]
    [TestCase("TestCategory=XXXX", 0, 0)]
    public void Filter_VSTest(string filter, int executed, int total)
    {
        var workspace = Build();
        var results = workspace.VSTest($@"bin\Debug\{Framework}\Test.dll", new VsTestTestCaseFilter(filter));
        Verify(executed, total, results);
    }

    [Test, Platform("Win")]
    [TestCase(NoFilter, 2, 3)]
    [TestCase("Category=FooGroup", 1, 1)]
    [TestCase("cat==FooGroup", 1, 2)]
    [TestCase("cat!=FooGroup", 1, 1)]
    [TestCase("Category!=BarGroup", 1, 1)]
    [TestCase("Category=IsExplicit", 1, 1)]
    [TestCase("test==Filter.Tests.Foo", 1, 1)]
    [TestCase("name==Foo", 1, 1)]
    [TestCase("name!=Bar", 1, 1)]
    // [TestCase("test=~Foo", 1, 1)]
    public void Filter_DotNetTest_NUnitWhere(string filter, int executed, int total)
    {
        var workspace = Build();
        var nunitWhere = $"NUnit.Where={filter}";
        var results = workspace.DotNetTest(nunitWhere, true, true, TestContext.WriteLine);
        Verify(executed, total, results);
    }

    [TestCase("", 2, 3)]
    [TestCase("Category=IsExplicit", 0, 1)]
    public void DotNetTest_ExplicitModeIsNone(string filter, int executed, int total)
    {
        var workspace = Build();
        workspace.ExplicitMode = "None";
        var results = workspace.DotNetTest(filter);
        Verify(executed, total, results);
    }

    [TestCase("FullyQualifiedName~Filter.Tests.Foo", 1, 1)]
    [TestCase("FullyQualifiedName!=Filter.Tests.Foo", 1, 1)]
    [TestCase("FullyQualifiedName~Filter.Tests", 2, 2)]
    [TestCase("FullyQualifiedName=Filter.Tests.Bar", 1, 1)]
    public void DotNetTest_FilterIsUsedAboveAssemblySelectLimit(string filter, int executed, int total)
    {
        var workspace = Build();
        workspace.AssemblySelectLimit = 0;
        var results = workspace.DotNetTest(filter);
        Verify(executed, total, results);
    }

    /// <summary>
    /// The explicit test is skipped. The other tests must not run, also not without a result.
    /// </summary>
    [Test]
    public void DotNetTest_ExplicitModeIsNone_OnlyExplicitTestSelected()
    {
        var workspace = Build();
        workspace.ExplicitMode = "None";
        workspace.AddFile("Marker.cs", @"
                using NUnit.Framework;

                namespace Filter
                {
                    public class MarkerTests
                    {
                        [Test]
                        public void WriteMarker()
                        {
                            System.IO.File.WriteAllText(@""" + System.IO.Path.Combine(workspace.Directory, "marker.txt") + @""", string.Empty);
                        }
                    }
                }");
        var results = workspace.DotNetTest("FullyQualifiedName=Filter.Tests.FooExplicit");
        Verify(0, 1, results);
        Assert.That(System.IO.Path.Combine(workspace.Directory, "marker.txt"), Does.Not.Exist);
    }
}