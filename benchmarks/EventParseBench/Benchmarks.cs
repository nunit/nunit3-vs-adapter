using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Engines;
using BenchmarkDotNet.Jobs;

namespace EventParseBench;

/// <summary>The adapter's two runtimes: net462 for VSTest on .NET Framework, net10.0 for the rest.</summary>
public sealed class RuntimesConfig : ManualConfig
{
    public RuntimesConfig()
    {
        AddJob(Job.Default.WithRuntime(BenchmarkDotNet.Environments.CoreRuntime.Core10_0));
        AddJob(Job.Default.WithRuntime(BenchmarkDotNet.Environments.ClrRuntime.Net462));
        AddDiagnoser(BenchmarkDotNet.Diagnosers.MemoryDiagnoser.Default);
        HideColumns("Job", "Error", "StdDev");
    }
}

/// <summary>Reading a whole test-case event: what the adapter does for every finished test.</summary>
[Config(typeof(RuntimesConfig))]
public class TestCaseEventBenchmarks
{
    private static readonly IEventParser DomXPath = new XmlDomXPathParser();
    private static readonly IEventParser DomChildWalk = new XmlDomChildWalkParser();
    private static readonly IEventParser XElementLinq = new XElementParser();
    private static readonly IEventParser XmlSerializerDto = new XmlSerializerParser();
    private static readonly IEventParser XmlReaderPass = new XmlReaderParser();
    private static readonly IEventParser JsonDocumentDom = new JsonDocumentParser();
    private static readonly IEventParser JsonNodeDom = new JsonNodeParser();
    private static readonly IEventParser JsonSerializerDto = new JsonSerializerParser();

    private string xml;
    private string json;

    [Params(EventKind.Passed, EventKind.Failed)]
    public EventKind Kind { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        xml = Events.Xml(Kind);
        json = Events.Json(Kind);
    }

    [Benchmark(Baseline = true, Description = "XML XmlDocument+XPath (main)")]
    public ParsedEvent XmlDomXPath() => DomXPath.Parse(xml);

    [Benchmark(Description = "XML XmlDocument+child walk (PR 1582)")]
    public ParsedEvent XmlDomChildWalk() => DomChildWalk.Parse(xml);

    [Benchmark(Description = "XML XElement")]
    public ParsedEvent XmlXElement() => XElementLinq.Parse(xml);

    [Benchmark(Description = "XML XmlSerializer DTO")]
    public ParsedEvent XmlSerializer() => XmlSerializerDto.Parse(xml);

    [Benchmark(Description = "XML XmlReader one pass")]
    public ParsedEvent XmlReader() => XmlReaderPass.Parse(xml);

    [Benchmark(Description = "JSON JsonDocument")]
    public ParsedEvent JsonDocument() => JsonDocumentDom.Parse(json);

    [Benchmark(Description = "JSON JsonNode")]
    public ParsedEvent JsonNode() => JsonNodeDom.Parse(json);

    [Benchmark(Description = "JSON JsonSerializer DTO (source-gen)")]
    public ParsedEvent JsonSerializer() => JsonSerializerDto.Parse(json);
}

/// <summary>Reading only the id of a start-test event: what the adapter does for every started test.</summary>
[Config(typeof(RuntimesConfig))]
public class StartTestIdBenchmarks
{
    [Benchmark(Baseline = true, Description = "XML XmlTextReader (main)")]
    public string XmlTextReader() => IdReaders.XmlTextReader(Events.StartTestXml);

    [Benchmark(Description = "XML start-tag scan (PR 1582)")]
    public string StartTagScan() => IdReaders.StartTagScan(Events.StartTestXml);

    [Benchmark(Description = "JSON JsonDocument")]
    public string JsonDocument() => IdReaders.JsonDocument(Events.StartTestJson);

    [Benchmark(Description = "JSON Utf8JsonReader")]
    public string Utf8JsonReader() => IdReaders.Utf8JsonReader(Events.StartTestJson);
}

/// <summary>
/// The first event in a fresh process: type loading, JIT and, for XmlSerializer, generating the
/// serializer. A test run pays this once.
/// </summary>
[Config(typeof(StartupConfig))]
public class FirstEventBenchmarks
{
    [Benchmark(Baseline = true, Description = "XML XmlDocument+XPath (main)")]
    public ParsedEvent XmlDomXPath() => new XmlDomXPathParser().Parse(Events.FailedXml);

    [Benchmark(Description = "XML XElement")]
    public ParsedEvent XmlXElement() => new XElementParser().Parse(Events.FailedXml);

    [Benchmark(Description = "XML XmlSerializer DTO")]
    public ParsedEvent XmlSerializer() => new XmlSerializerParser().Parse(Events.FailedXml);

    [Benchmark(Description = "JSON JsonDocument")]
    public ParsedEvent JsonDocument() => new JsonDocumentParser().Parse(Events.FailedJson);

    [Benchmark(Description = "JSON JsonSerializer DTO (source-gen)")]
    public ParsedEvent JsonSerializer() => new JsonSerializerParser().Parse(Events.FailedJson);

    public sealed class StartupConfig : ManualConfig
    {
        public StartupConfig()
        {
            BenchmarkDotNet.Environments.Runtime[] runtimes =
                [BenchmarkDotNet.Environments.CoreRuntime.Core10_0, BenchmarkDotNet.Environments.ClrRuntime.Net462];
            foreach (var runtime in runtimes)
            {
                AddJob(Job.Default.WithRuntime(runtime)
                    .WithStrategy(RunStrategy.ColdStart)
                    .WithLaunchCount(10)
                    .WithWarmupCount(0)
                    .WithIterationCount(1)
                    .WithInvocationCount(1)
                    .WithUnrollFactor(1));
            }

            HideColumns("Error", "StdDev");
        }
    }
}
