// ***********************************************************************
// Copyright (c) 2020-2021 Charlie Poole, Terje Sandstrom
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

using System.Xml;
using NUnit.VisualStudio.TestAdapter.Dump;

namespace NUnit.VisualStudio.TestAdapter.NUnitEngine;

/// <summary>
/// The kind and id of a test event, read without building the event's document until it is needed.
/// </summary>
/// <remarks>
/// The engine sends a start-test and a test-case event for every test case, and a start-suite and a
/// test-suite event for every suite. A start-test event needs only its id, and a start-suite event
/// nothing, so only the other events build an <see cref="XmlNode"/>.
/// </remarks>
public class NUnitTestEventHeader : INUnitTestEventForXml
{
    public enum EventType
    {
        NoIdea,
        StartTest,  // Match: A test was started
        TestCase,   // Match: A test was finished
        TestSuite,  // Match: A suite was finished
        TestOutput, // Match: Test output, not part of test results, but should be added to it
        StartRun,  // Currently not used
        StartSuite // Currently not used
    }

    private readonly string report;
    private XmlNode node;

    public XmlNode Node => node ??= XmlHelper.CreateXmlNode(report);
    public string AsString() => Node.AsString();
    public string FullName => Node.GetAttribute("fullname");
    public string Name => Node.GetAttribute("name");
    public EventType Type { get; }

    public NUnitTestEventHeader(string sNode)
    {
        report = sNode;
        var rootName = ReadRootElementName(sNode) ?? Node.Name;
        Type = rootName switch
        {
            "start-test" => EventType.StartTest,
            "test-case" => EventType.TestCase,
            "test-suite" => EventType.TestSuite,
            "test-output" => EventType.TestOutput,
            "start-run" => EventType.StartRun,
            "start-suite" => EventType.StartSuite,
            _ => EventType.NoIdea
        };
    }

    /// <summary>
    /// Reads the id attribute of the root element, from the document if it has been built.
    /// </summary>
    public string Id
    {
        get
        {
            if (node != null)
                return node.GetAttribute("id");

            if (TryReadId(report, out string id))
                return id;

            using var reader = new XmlTextReader(report, XmlNodeType.Document, null)
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
            };
            reader.MoveToContent();
            return reader.GetAttribute("id");
        }
    }

    // Reads the id from the start tag of the event. False when the tag is not as the framework
    // writes it, or the id contains an entity: then an XML reader reads it instead.
    private static bool TryReadId(string xml, out string id)
    {
        id = null;
        int pos = xml.IndexOf('<') + 1;
        if (pos == 0 || pos == xml.Length || xml[pos] == '?' || xml[pos] == '!')
            return false;
        while (pos < xml.Length && xml[pos] != '>' && xml[pos] != '/' && !char.IsWhiteSpace(xml[pos]))
            pos++;

        while (true)
        {
            while (pos < xml.Length && char.IsWhiteSpace(xml[pos]))
                pos++;
            if (pos == xml.Length)
                return false;
            if (xml[pos] == '>' || xml[pos] == '/')
                return true; // no id

            int equals = xml.IndexOf('=', pos);
            if (equals < 0 || equals + 1 == xml.Length || char.IsWhiteSpace(xml[equals - 1]) || (xml[equals + 1] != '"' && xml[equals + 1] != '\''))
                return false;
            int start = equals + 2;
            int end = xml.IndexOf(xml[equals + 1], start);
            if (end < 0)
                return false;

            if (equals - pos == 2 && xml[pos] == 'i' && xml[pos + 1] == 'd')
            {
                id = xml.Substring(start, end - start);
                return id.IndexOf('&') < 0;
            }

            pos = end + 1;
        }
    }

    // The name of the root element when the event starts with it, as the framework writes events;
    // null otherwise, for instance after an XML declaration, so that the document is read instead.
    private static string ReadRootElementName(string xml)
    {
        int start = 0;
        while (start < xml.Length && char.IsWhiteSpace(xml[start]))
            start++;
        if (start >= xml.Length || xml[start] != '<')
            return null;

        int end = ++start;
        while (end < xml.Length && xml[end] != '>' && xml[end] != '/' && !char.IsWhiteSpace(xml[end]))
            end++;
        if (end == start || end == xml.Length || xml[start] == '?' || xml[start] == '!')
            return null;

        return xml.Substring(start, end - start);
    }
}
