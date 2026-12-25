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

using NUnit.Framework;
using NUnit.VisualStudio.TestAdapter.NUnitEngine;

namespace NUnit.VisualStudio.TestAdapter.Tests.NUnitEngineTests;

public class NUnitTestEventHeaderTests
{
    [TestCase("<start-test id='0-1139' parentId='0-1138' name='Test2' fullname='N.F.Test2' type='TestMethod' />", NUnitTestEventHeader.EventType.StartTest)]
    [TestCase("<start-suite id = '0-1073' parentId='0-1141' name='SimpleTests' type='TestFixture' />", NUnitTestEventHeader.EventType.StartSuite)]
    [TestCase("<test-case id='0-1139' result='Passed'><properties /></test-case>", NUnitTestEventHeader.EventType.TestCase)]
    [TestCase("<test-suite id='0-1073'>\r\n  <failure />\r\n</test-suite>", NUnitTestEventHeader.EventType.TestSuite)]
    [TestCase("<test-output stream='Out' testid='0-1'><![CDATA[text]]></test-output>", NUnitTestEventHeader.EventType.TestOutput)]
    [TestCase("<start-run count='3'/>", NUnitTestEventHeader.EventType.StartRun)]
    [TestCase("  \r\n<test-case id='0-1139'/>", NUnitTestEventHeader.EventType.TestCase)]
    [TestCase("<test-message destination='x'>m</test-message>", NUnitTestEventHeader.EventType.NoIdea)]
    [TestCase("<?xml version='1.0'?><test-case id='0-1139' />", NUnitTestEventHeader.EventType.NoIdea)]
    public void TypeIsTheRootElement(string report, NUnitTestEventHeader.EventType type)
    {
        Assert.That(new NUnitTestEventHeader(report).Type, Is.EqualTo(type));
    }

    [Test]
    public void IdOfAStartTestEvent()
    {
        var sut = new NUnitTestEventHeader("<start-test id='0-1139' parentId='0-1138' name='A(&quot;x&quot;)' type='TestMethod' />");

        Assert.That(sut.Id, Is.EqualTo("0-1139"));
        Assert.That(sut.Name, Is.EqualTo("A(\"x\")"));
        Assert.That(sut.Id, Is.EqualTo("0-1139"));
    }

    [TestCase("<start-test parentId='0-1138' id='0-1139' />", "0-1139")]
    [TestCase("<test-case id=\"0-1139\"><properties id='9' /></test-case>", "0-1139")]
    [TestCase("<test-suite type=\"id='7' > /\" id='0-1073'>\r\n</test-suite>", "0-1073")]
    [TestCase("  \r\n<test-case\r\n\tid='0-1139'/>", "0-1139")]
    [TestCase("<start-suite id = '0-1073' />", "0-1073")]
    [TestCase("<start-suite id ='0-1073' />", "0-1073")]
    [TestCase("<start-suite id= '0-1073' />", "0-1073")]
    [TestCase("<start-test name=\"it's\" id='0-1139' />", "0-1139")]
    [TestCase("<test-case id='a&amp;b' />", "a&b")]

    // Known, not intended: after an XML declaration, which the framework never sends, Node is the declaration.
    [TestCase("<?xml version='1.0'?><!-- id='1' --><test-case id='0-1139' />", null)]
    [TestCase("<test-output testid='0-1'><![CDATA[ id='3' ]]></test-output>", null)]
    [TestCase("<start-run>text id='3'</start-run>", null)]
    public void IdIsReadFromTheStartTag(string report, string id)
    {
        Assert.That(new NUnitTestEventHeader(report).Id, Is.EqualTo(id));
    }

    [Test]
    public void NodeIsTheEventDocument()
    {
        var sut = new NUnitTestEventHeader("<test-case id='0-1139' fullname='N.F.Test2'><output><![CDATA[out]]></output></test-case>");

        Assert.That(sut.Node.Name, Is.EqualTo("test-case"));
        Assert.That(sut.FullName, Is.EqualTo("N.F.Test2"));
        Assert.That(sut.Node.InnerText, Is.EqualTo("out"));
    }
}
