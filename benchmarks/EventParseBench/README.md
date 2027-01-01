# Test event parsing benchmark

Compares ways to read NUnit test events, for issue 1581 and PR 1582. The results of the first run are
in a comment on PR 1582: https://github.com/nunit/nunit3-vs-adapter/pull/1582#issuecomment-8068193017

The project is not in the solution, so the build and CI do not build it.

1. XML: XmlDocument with XPath (adapter main), XmlDocument with a child walk (PR 1582), XElement,
   XmlSerializer into a DTO, one XmlReader pass.
2. JSON: JsonDocument, JsonNode, JsonSerializer into the same DTO with a source-generated context.
   NUnit has no JSON event format. The JSON in `Events.cs` is one possible mapping.

Each parser reads what the adapter reads (`ParsedEvent`). At startup the program checks that all
parsers return the same values, and stops if they do not.

## Run

From this folder:

```
dotnet run -c Release -f net10.0 -- --filter *            # all, on net10.0 and net462
dotnet run -c Release -f net10.0 -- --filter *TestCase*   # one class
dotnet run -c Release -f net10.0 -- --verify              # only the check
```

Classes:

1. `TestCaseEventBenchmarks`: a whole test-case event, passed and failed.
2. `StartTestIdBenchmarks`: only the id of a start-test event.
3. `FirstEventBenchmarks`: the first event in a new process (cold start, 10 launches).

Results are in `BenchmarkDotNet.Artifacts\results`.
