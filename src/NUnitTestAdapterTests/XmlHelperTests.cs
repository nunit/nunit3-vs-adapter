﻿// ***********************************************************************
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

using System.Threading.Tasks;
using System.Xml;

using NUnit.Framework;

namespace NUnit.VisualStudio.TestAdapter.Tests;

public class XmlHelperTests
{
    private const string TestCaseEvent =
        "<test-case id='0-1005' name='A(&quot;x&amp;y&quot;,True)' fullname='N.C.A' result='Failed'>" +
        "<failure><message><![CDATA[expected <1>\r\n but was <2> é]]></message></failure>" +
        "<output><![CDATA[  line1\nline2\n]]></output>" +
        "<properties><property name='Category' value='a&lt;b' /></properties></test-case>";

    [Test]
    public void CreateXmlNodeReadsAttributesEntitiesAndCData()
    {
        var node = XmlHelper.CreateXmlNode(TestCaseEvent);

        Assert.That(node.Name, Is.EqualTo("test-case"));
        Assert.That(node.GetAttribute("name"), Is.EqualTo("A(\"x&y\",True)"));
        Assert.That(node.SelectSingleNode("failure/message")!.InnerText, Is.EqualTo("expected <1>\r\n but was <2> é"));
        Assert.That(node.SelectSingleNode("output")!.InnerText, Is.EqualTo("  line1\nline2\n"));
        Assert.That(node.SelectSingleNode("properties/property")!.GetAttribute("value"), Is.EqualTo("a<b"));
    }

    [Test]
    public void CreateXmlNodeReturnsTheDeclarationFirst()
    {
        var node = XmlHelper.CreateXmlNode("<?xml version='1.0' encoding='utf-16'?><test-suite id='1' />");

        Assert.That(node.NodeType, Is.EqualTo(XmlNodeType.XmlDeclaration));
        Assert.That(node.NextSibling!.Name, Is.EqualTo("test-suite"));
    }

    [Test]
    public void CreateXmlNodeRejectsMoreThanOneRootElement()
    {
        Assert.That(() => XmlHelper.CreateXmlNode("<start-test id='1' /><start-test id='2' />"), Throws.InstanceOf<XmlException>());
    }

    [Test]
    public void CreateXmlNodeRejectsADocumentTypeDefinition()
    {
        Assert.That(() => XmlHelper.CreateXmlNode("<!DOCTYPE a [<!ENTITY e 'v'>]><a>&e;</a>"), Throws.InstanceOf<XmlException>());
    }

    [Test]
    public void CreateXmlNodeParsesOnSeveralThreadsAtOnce()
    {
        var names = new string[8];
        Parallel.For(0, names.Length, i =>
        {
            for (int n = 0; n < 1000; n++)
                names[i] = XmlHelper.CreateXmlNode(TestCaseEvent).SelectSingleNode("properties/property")!.GetAttribute("name");
        });

        Assert.That(names, Is.All.EqualTo("Category"));
    }
}
