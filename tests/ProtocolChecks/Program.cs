using System;
using System.Text.Json;
using Sts2Harness;

// Missing ascension must survive parsing: Dread defaults to 10, explicit zero is invalid.
var valid = new (string Json, string Mode, int Ascension)[] {
    ("{}", "standard", 0),
    ("{\"ascension\":10}", "standard", 10),
    ("{\"mode\":\"dread\"}", "dread", 10),
    ("{\"mode\":\"DREAD\",\"ascension\":10}", "dread", 10),
};
foreach (var test in valid)
{
    using var json = JsonDocument.Parse(test.Json);
    var actual = RunStartOptions.Parse(json.RootElement);
    if (actual.Mode != test.Mode || actual.Ascension != test.Ascension)
        throw new Exception($"Incorrect run options for {test.Json}: {actual}");
}
var invalid = new[] {
    "{\"mode\":\"dread\",\"ascension\":0}",
    "{\"mode\":\"dread\",\"ascension\":9}",
    "{\"mode\":\"blitz\"}", "{\"mode\":3}", "{\"mode\":null}",
    "{\"ascension\":\"10\"}", "{\"ascension\":null}", "{\"ascension\":1.5}",
    "{\"ascension\":-1}", "{\"ascension\":11}",
};
foreach (var test in invalid)
{
    using var json = JsonDocument.Parse(test);
    try { RunStartOptions.Parse(json.RootElement); }
    catch (ArgumentException) { continue; }
    throw new Exception($"Invalid run options accepted: {test}");
}
Console.WriteLine($"PASS {valid.Length + invalid.Length} run-start protocol cases");
