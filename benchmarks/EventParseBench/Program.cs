using BenchmarkDotNet.Running;
using EventParseBench;

// Every parser must read the same values from the XML and the JSON, or the comparison means nothing.
var reference = new XmlDomXPathParser();
IEventParser[] xmlParsers = [new XmlDomChildWalkParser(), new XElementParser(), new XmlSerializerParser(), new XmlReaderParser()];
IEventParser[] jsonParsers = [new JsonDocumentParser(), new JsonNodeParser(), new JsonSerializerParser()];
bool ok = true;
foreach (var kind in new[] { EventKind.Passed, EventKind.Failed })
{
    string expected = reference.Parse(Events.Xml(kind)).Describe();
    foreach (var (parser, input) in xmlParsers.Select(p => (p, Events.Xml(kind))).Concat(jsonParsers.Select(p => (p, Events.Json(kind)))))
    {
        string actual = parser.Parse(input).Describe();
        if (actual != expected)
        {
            ok = false;
            Console.WriteLine($"MISMATCH {parser.GetType().Name} {kind}:\n  expected {expected}\n  actual   {actual}");
        }
    }
}

foreach (var read in new Func<string>[]
         {
             () => IdReaders.XmlTextReader(Events.StartTestXml), () => IdReaders.StartTagScan(Events.StartTestXml),
             () => IdReaders.JsonDocument(Events.StartTestJson), () => IdReaders.Utf8JsonReader(Events.StartTestJson),
         })
{
    if (read() != "0-1139")
    {
        ok = false;
        Console.WriteLine($"MISMATCH id: {read()}");
    }
}

if (!ok)
    return 1;
Console.WriteLine("All parsers agree.");
if (args.Contains("--verify"))
    return 0;

BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args);
return 0;
