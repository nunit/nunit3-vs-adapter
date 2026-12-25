using System.Text;
using System.Xml;

namespace NUnit.VisualStudio.TestAdapter.NUnitEngine;

public interface INUnitTestEventTestCase : INUnitTestEvent
{
    NUnitFailure Failure { get; }
    string ReasonMessage { get; }
    bool HasReason { get; }

    bool HasFailure { get; }

    /// <summary>
    /// Find stacktrace in assertion nodes if not defined.
    /// </summary>
    string StackTrace { get; }

    /// <summary>
    /// Complete formatted stacktrace.
    /// </summary>
    string FailureStackTrace { get; }
}


/// <summary>
/// Handles the NUnit 'test-case' event.
/// </summary>
public class NUnitTestEventTestCase : NUnitTestEvent, INUnitTestEventTestCase
{
    public NUnitTestEventTestCase(INUnitTestEventForXml node)
        : this(node.Node)
    {
        }

    public NUnitTestEventTestCase(string testEvent)
        : this(XmlHelper.CreateXmlNode(testEvent))
    {
        }

    public NUnitFailure Failure { get; }

    public NUnitTestEventTestCase(XmlNode node)
        : base(node)
    {
            if (node.Name != "test-case")
                throw new NUnitEventWrongTypeException($"Expected 'test-case', got {node.Name}");
            var failureNode = Node.FirstChildElement("failure");
            if (failureNode != null)
            {
                Failure = new NUnitFailure(
                    failureNode.FirstChildElement("message")?.InnerText.UnEscapeUnicodeColorCodesCharacters(),
                    failureNode.FirstChildElement("stack-trace")?.InnerText.UnEscapeUnicodeColorCodesCharacters());
            }

            ReasonMessage = Node.FirstChildElement("reason")?.FirstChildElement("message")?.InnerText.UnEscapeUnicodeColorCodesCharacters();
        }
    public string ReasonMessage { get; }

    public bool HasReason => !string.IsNullOrEmpty(ReasonMessage);
    public bool HasFailure => Failure != null;

    public string FailureStackTrace => $"{Failure?.Stacktrace ?? ""}\n{StackTrace}";


    /// <summary>
    /// Find stacktrace in assertion nodes if not defined.
    /// </summary>
    public string StackTrace
    {
        get
        {
                var assertions = Node.FirstChildElement("assertions");
                if (assertions == null)
                    return string.Empty;

                var stackTrace = new StringBuilder();
                int i = 1;
                foreach (var assertion in assertions.ChildElements("assertion"))
                {
                    foreach (var assertionStacktraceNode in assertion.ChildElements("stack-trace"))
                    {
                        stackTrace.Append(i++).Append(") ")
                            .Append(assertionStacktraceNode.InnerText.UnEscapeUnicodeColorCodesCharacters())
                            .Append('\n');
                    }
                }

                return stackTrace.ToString();
            }
    }
}