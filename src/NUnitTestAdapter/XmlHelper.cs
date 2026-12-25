// ***********************************************************************
// Copyright (c) 2010-2021 Charlie Poole, Terje Sandstrom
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

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Xml;

namespace NUnit.VisualStudio.TestAdapter;

/// <summary>
/// XmlHelper provides static methods for basic XML operations.
/// </summary>
public static class XmlHelper
{
    /// <summary>
    /// Creates a new top level element node.
    /// </summary>
    /// <param name="name">The element name.</param>
    /// <returns>A new XmlNode.</returns>
    public static XmlNode CreateTopLevelElement(string name)
    {
            var doc = new XmlDocument();
            doc.LoadXml("<" + name + "/>");
            return doc.FirstChild;
        }

    /// <summary>
    /// Parses an XML document, such as a test event, and returns its first node.
    /// </summary>
    /// <remarks>
    /// The engine sends two events for every test case. Reading the string itself gives the reader
    /// a buffer of the event's size instead of the 4K chars it takes for a TextReader, and the
    /// documents parsed on one thread share a name table instead of building one each.
    /// </remarks>
    public static XmlNode CreateXmlNode(string xml)
    {
        var nameTable = threadNameTable ??= new NameTable();
        var doc = new XmlDocument(nameTable);
        using var reader = new XmlTextReader(xml, XmlNodeType.Document, new XmlParserContext(nameTable, null, null, XmlSpace.None))
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
        };
        doc.Load(reader);
        return doc.FirstChild;
    }

    // A name table is not thread-safe, and the documents parsed on a thread add their names to it.
    [ThreadStatic]
    private static NameTable threadNameTable;

    public static XmlNode ToXml(this string xml)
    {
            var doc = new XmlDocument();
            var fragment = doc.CreateDocumentFragment();
            fragment.InnerXml = xml;
            doc.AppendChild(fragment);
            return doc.FirstChild;
        }

    /// <summary>
    /// Adds an attribute with a specified name and value to an existing XmlNode.
    /// </summary>
    /// <param name="node">The node to which the attribute should be added.</param>
    /// <param name="name">The name of the attribute.</param>
    /// <param name="value">The value of the attribute.</param>
    public static void AddAttribute(this XmlNode node, string name, string value)
    {
            var attr = node.OwnerDocument.CreateAttribute(name);
            attr.Value = value;
            node.Attributes.Append(attr);
        }

    /// <summary>
    /// Adds a new element as a child of an existing XmlNode and returns it.
    /// </summary>
    /// <param name="node">The node to which the element should be added.</param>
    /// <param name="name">The element name.</param>
    /// <returns>The newly created child element.</returns>
    public static XmlNode AddElement(this XmlNode node, string name)
    {
            XmlNode childNode = node.OwnerDocument.CreateElement(name);
            node.AppendChild(childNode);
            return childNode;
        }

    /// <summary>
    /// Adds the a new element as a child of an existing node and returns it.
    /// A CDataSection is added to the new element using the data provided.
    /// </summary>
    /// <param name="node">The node to which the element should be added.</param>
    /// <param name="name">The element name.</param>
    /// <param name="data">The data for the CDataSection.</param>
    public static XmlNode AddElementWithCDataSection(this XmlNode node, string name, string data)
    {
            var childNode = node.AddElement(name);
            childNode.AppendChild(node.OwnerDocument.CreateCDataSection(data));
            return childNode;
        }

    /// <summary>
    /// The first child element with the name, or null. Test events have no namespaces, so this finds
    /// what SelectSingleNode(name) does, without an XPath query that is parsed anew each time.
    /// </summary>
    internal static XmlNode FirstChildElement(this XmlNode node, string name)
    {
        for (var child = node.FirstChild; child != null; child = child.NextSibling)
        {
            if (child.NodeType == XmlNodeType.Element && child.Name == name)
                return child;
        }

        return null;
    }

    /// <summary>
    /// The child elements with the name, in document order.
    /// </summary>
    internal static IEnumerable<XmlNode> ChildElements(this XmlNode node, string name)
    {
        for (var child = node.FirstChild; child != null; child = child.NextSibling)
        {
            if (child.NodeType == XmlNodeType.Element && child.Name == name)
                yield return child;
        }
    }

    #region Safe Attribute Access

    /// <summary>
    /// Gets the value of the given attribute.
    /// </summary>
    /// <param name="result">The result.</param>
    /// <param name="name">The name.</param>
    public static string GetAttribute(this XmlNode result, string name)
    {
            var attr = result.Attributes?[name];

            return attr?.Value;
        }

    /// <summary>
    /// Gets the value of the given attribute as an int.
    /// </summary>
    /// <param name="result">The result.</param>
    /// <param name="name">The name.</param>
    /// <param name="defaultValue">The default value.</param>
    public static int GetAttribute(this XmlNode result, string name, int defaultValue)
    {
            var attr = result.Attributes[name];

            return attr == null
                ? defaultValue
                : int.Parse(attr.Value, CultureInfo.InvariantCulture);
        }

    /// <summary>
    /// Gets the value of the given attribute as a double.
    /// </summary>
    /// <param name="result">The result.</param>
    /// <param name="name">The name.</param>
    /// <param name="defaultValue">The default value.</param>
    public static double GetAttribute(this XmlNode result, string name, double defaultValue)
    {
            var attr = result.Attributes[name];

            return attr == null
                ? defaultValue
                : double.Parse(attr.Value, CultureInfo.InvariantCulture);
        }

    /// <summary>
    /// Gets the value of the given attribute as a DateTime.
    /// </summary>
    /// <param name="result">The result.</param>
    /// <param name="name">The name.</param>
    /// <param name="defaultValue">The default value.</param>
    public static DateTime GetAttribute(this XmlNode result, string name, DateTime defaultValue)
    {
            string dateStr = GetAttribute(result, name);
            if (dateStr == null)
                return defaultValue;

            return !DateTime.TryParse(dateStr, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AllowWhiteSpaces, out var date)
                ? defaultValue
                : date;
        }

    #endregion
}