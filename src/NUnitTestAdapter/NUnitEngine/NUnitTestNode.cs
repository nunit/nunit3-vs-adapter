using System.Collections.Generic;
using System.Xml;

namespace NUnit.VisualStudio.TestAdapter.NUnitEngine;

public interface INUnitTestNode
{
    string Id { get; }
    string FullName { get; }
    string Name { get; }
    IEnumerable<NUnitProperty> Properties { get; }
    string Seed { get; }
}

public abstract class NUnitTestNode : INUnitTestNode
{
    protected XmlNode Node { get; set; }  // Need to be protected, but still the outputnodes are XmlNode
    public virtual string Id => Node.GetAttribute("id");
    public string FullName => Node.GetAttribute("fullname");
    public string Name => Node.GetAttribute("name");

    public bool IsNull => Node == null;

    private readonly List<NUnitProperty> properties = [];
    public IEnumerable<NUnitProperty> Properties => properties;
    public string Seed => Node.GetAttribute("seed");

    protected NUnitTestNode(XmlNode node)
    {
        Node = node;
        var propertiesNode = Node.FirstChildElement("properties");
        if (propertiesNode != null)
        {
            foreach (var prop in propertiesNode.ChildElements("property"))
            {
                properties.Add(new NUnitProperty(prop.GetAttribute("name"), prop.GetAttribute("value")));
            }
        }
    }
}