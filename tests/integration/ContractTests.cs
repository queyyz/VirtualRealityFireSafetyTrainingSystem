using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Json.Schema;
using NUnit.Framework;
using VRFireSafety.Core;
using YamlDotNet.Serialization;

namespace VRFireSafety.Integration
{
    /// <summary>
    /// IT-05: contract tests against docs/design/openapi.yaml. The system has no server (CON-03, DR-04): an operation is a method
    /// call inside the app, so the data that crosses module borders is checked against the schemas instead of HTTP calls.
    /// </summary>
    public class ContractTests
    {
        private JsonNode api;

        [OneTimeSetUp]
        public void Load()
        {
            object yaml = new DeserializerBuilder().WithAttemptingUnquotedStringTypeDeserialization().Build()
                .Deserialize<object>(File.ReadAllText(Path.Combine(TestData.RepoRoot, "docs", "design", "openapi.yaml")));
            api = JsonNode.Parse(JsonSerializer.Serialize(Plain(yaml)));
        }

        private static object Plain(object o)
        {
            if (o is IDictionary<object, object> map) return map.ToDictionary(k => Convert.ToString(k.Key, System.Globalization.CultureInfo.InvariantCulture), v => Plain(v.Value));
            if (o is IEnumerable<object> list) return list.Select(Plain).ToList();
            return o;
        }

        private JsonSchema Schema(string name)
        {
            // Same schemas, moved to the place JSON Schema expects them.
            var root = new JsonObject { ["$schema"] = "https://json-schema.org/draft/2020-12/schema", ["$ref"] = "#/$defs/" + name };
            root["$defs"] = JsonNode.Parse(api["components"]["schemas"].ToJsonString().Replace("#/components/schemas/", "#/$defs/"));
            return JsonSchema.FromText(root.ToJsonString());
        }

        private static List<string> Errors(JsonSchema schema, JsonNode data)
        {
            EvaluationResults r = schema.Evaluate(data, new EvaluationOptions { OutputFormat = OutputFormat.List, RequireFormatValidation = true });
            if (r.IsValid) return new List<string>();
            var errors = r.Details.Where(d => d.Errors != null).SelectMany(d => d.Errors.Select(e => d.InstanceLocation + " " + e.Value)).Distinct().ToList();
            return errors.Count > 0 ? errors : new List<string> { "invalid" };
        }

        [TestCase(TestName = "IT-05-01 the test database follows SessionRecord, BehaviorEvent and Score")]
        public void DatabaseFollowsTheContract()
        {
            JsonSchema session = Schema("SessionRecord"), item = Schema("BehaviorEvent"), score = Schema("Score");
            var errors = new List<string>();
            foreach (string id in TestData.SessionIds)
            {
                errors.AddRange(Errors(session, TestData.Json("sessions", id, "session.json")));
                errors.AddRange(TestData.Events(id).SelectMany(e => Errors(item, e)));
                if (TestData.Score(id) != null) errors.AddRange(Errors(score, TestData.Score(id)));
            }
            Assert.That(errors.Distinct().Take(10), Is.Empty);
        }

        private static readonly object[] Broken =
        {
            new object[] { "SessionRecord", "status", "\"finished\"" }, new object[] { "SessionRecord", "scenario_id", "\"F5\"" },
            new object[] { "SessionRecord", "paused_duration", "-1" }, new object[] { "SessionRecord", "stop_reason", "\"tired\"" },
            new object[] { "SessionRecord", "start_time", "\"yesterday\"" }, new object[] { "SessionRecord", "full_name", "\"x\"" },
            new object[] { "SessionRecord", "rule_version", null }, new object[] { "BehaviorEvent", "timestamp", "-0.1" },
            new object[] { "BehaviorEvent", "event_id", null }, new object[] { "Score", "total_score", "100.1" },
            new object[] { "Score", "outcome", "\"aborted\"" }, new object[] { "Score", "component_scores", "\"assess=20/20\"" }
        };

        private static IEnumerable<TestCaseData> BrokenData()
        {
            return Broken.Cast<object[]>().Select(b => new TestCaseData(b).SetName("IT-05-02 " + b[0] + "." + b[1] + " " + (b[2] ?? "missing").ToString().Replace("\"", "") + " is refused"));
        }

        [TestCaseSource(nameof(BrokenData))]
        public void BrokenDataIsRefused(string schema, string field, string value)
        {
            string id = TestData.SessionIds.First(x => TestData.Score(x) != null);
            JsonNode data = schema == "Score" ? TestData.Score(id) : schema == "BehaviorEvent" ? TestData.Events(id)[0] : TestData.Json("sessions", id, "session.json");
            Assert.That(Errors(Schema(schema), data), Is.Empty, "valid before the change");
            if (value == null) data.AsObject().Remove(field); else data[field] = JsonNode.Parse(value);
            Assert.That(Errors(Schema(schema), data), Is.Not.Empty);
        }

        [TestCase(TestName = "IT-05-03 events written by the prototype follow BehaviorEvent")]
        public void PrototypeEventsFollowTheContract()
        {
            var log = new BehaviorLog("S-270104090000-abcdef", null);
            log.Add(0, "session_started", null, null, null, null);
            log.Add(3.2, "pass_step", "room", "abc", "aim", "ok");
            var options = new JsonSerializerOptions { IncludeFields = true };
            foreach (BehaviorEvent e in log.Events) Assert.That(Errors(Schema("BehaviorEvent"), JsonSerializer.SerializeToNode(e, options)), Is.Empty);
        }

        [TestCase(TestName = "IT-05-04 the record saved by the prototype follows SessionRecord")]
        public void PrototypeRecordFollowsTheContract()
        {
            // Field types only. The values are written by the Unity layer, which needs a PlayMode test.
            JsonNode schemas = api["components"]["schemas"];
            var differences = new List<string>();
            foreach (string schema in new[] { "SessionRecord", "Score" })
                foreach (var property in schemas[schema]["properties"].AsObject())
                {
                    var field = typeof(SessionRecord).GetField(property.Key);
                    if (field == null) { differences.Add("no field " + property.Key); continue; }
                    var types = Types(property.Value).Where(x => x != "null").Distinct().ToList();
                    if (!types.Contains(JsonType(field.FieldType))) differences.Add(property.Key + " is " + JsonType(field.FieldType) + ", expected " + string.Join(" or ", types));
                }
            TestData.Report(differences.Distinct().ToList());
        }

        [TestCase(TestName = "IT-05-07 the score and comfort settings saved by the prototype follow the contract")]
        public void PrototypeScoreFollowsTheContract()
        {
            var options = new JsonSerializerOptions { IncludeFields = true };
            var comfort = new ComfortSettings { move_speed = 1.5, snap_turn = 30, vignette = true, volume = 80 };
            Assert.That(Errors(Schema("ComfortSettings"), JsonSerializer.SerializeToNode(comfort, options)), Is.Empty);
            foreach (ComponentScore c in StageScoring.CreateFireSheet().ToRecord())
                Assert.That(Errors(Schema("ComponentScore"), JsonSerializer.SerializeToNode(c, options)), Is.Empty);
        }

        [TestCase(TestName = "IT-05-09 the game logs only the event types and codes that the test data checker knows")]
        public void LoggedCodesAreTheDocumentedOnes()
        {
            string checker = System.IO.File.ReadAllText(System.IO.Path.Combine(TestData.RepoRoot, "tests", "data", "check.mjs"));
            string list = System.Text.RegularExpressions.Regex.Match(checker, @"EVENT_TYPES = new Set\(\[(.*?)\]\)", System.Text.RegularExpressions.RegexOptions.Singleline).Groups[1].Value;
            var known = System.Text.RegularExpressions.Regex.Matches(list, "'([a-z_]+)'").Select(m => m.Groups[1].Value);
            Assert.That(BehaviorLog.EventTypes, Is.EquivalentTo(known));
            Assert.That(BehaviorLog.EventTypes, Is.EquivalentTo(api["components"]["schemas"]["EventType"]["enum"].AsArray().Select(x => x.GetValue<string>())), "EventType in openapi.yaml");

            // The Unity layer cannot run here, so its calls are read from the source.
            var calls = new System.Text.RegularExpressions.Regex(@"(?<![A-Za-z])(?:Event|[Ll]og|book\.Event)\((?:time, )?(?:[A-Za-z.]+ \? )?""([a-z_]+)""(?: : ""([a-z_]+)"")?");
            string scripts = System.IO.Path.Combine(TestData.RepoRoot, "unity", "Assets", "FireSafetyTraining", "Scripts");
            var logged = System.IO.Directory.GetFiles(scripts, "*.cs", System.IO.SearchOption.AllDirectories)
                .SelectMany(f => calls.Matches(System.IO.File.ReadAllText(f)))
                .SelectMany(m => new[] { m.Groups[1].Value, m.Groups[2].Value }).Where(x => x != "").Distinct().ToList();
            Assert.That(logged.Except(BehaviorLog.EventTypes), Is.Empty);
            Assert.That(logged, Has.Count.GreaterThan(20), "the pattern still finds the calls");

            Assert.That(Enum.GetValues(typeof(ExtinguisherType)).Cast<ExtinguisherType>().Select(ExtinguisherRules.Code),
                Is.EquivalentTo(new[] { "water", "foam", "abc", "co2", "clean_agent", "wet_chemical" }));
            Assert.That(Enum.GetValues(typeof(PassStep)).Cast<PassStep>().Select(PassSequence.Code), Is.EqualTo(new[] { "pull", "aim", "squeeze", "sweep" }));
        }

        [TestCase(TestName = "IT-05-08 status, outcome and warning codes of the prototype are in the contract")]
        public void PrototypeCodesAreInTheContract()
        {
            Func<JsonNode, List<string>> codes = n => n["enum"].AsArray().Select(x => (string)x).ToList();
            JsonNode schemas = api["components"]["schemas"];
            foreach (SessionOutcome o in Enum.GetValues(typeof(SessionOutcome)))
                Assert.That(codes(schemas["SessionStatus"]), Does.Contain(ScoreCalculator.StatusCode(o)));
            foreach (EvacuationReason r in Enum.GetValues(typeof(EvacuationReason)))
                if (r != EvacuationReason.None) Assert.That(codes(schemas["FireState"]["properties"]["warning"]), Does.Contain(FireModel.ReasonCode(r)));
        }

        private IEnumerable<string> Types(JsonNode schema)
        {
            if (schema["$ref"] != null) return Types(api["components"]["schemas"][((string)schema["$ref"]).Split('/').Last()]);
            if (schema["oneOf"] != null) return schema["oneOf"].AsArray().SelectMany(Types);
            return schema["type"] is JsonArray list ? list.Select(x => (string)x) : new[] { (string)schema["type"] };
        }

        private static string JsonType(Type type)
        {
            if (type == typeof(string)) return "string";
            if (type == typeof(bool)) return "boolean";
            if (type == typeof(int) || type == typeof(long)) return "integer";
            if (type == typeof(double) || type == typeof(float)) return "number";
            return typeof(System.Collections.IEnumerable).IsAssignableFrom(type) ? "array" : "object";
        }

        [TestCase(TestName = "IT-05-05 every operation has a success answer and only listed error codes")]
        public void OperationsUseListedErrors()
        {
            var listed = api["components"]["schemas"]["Error"]["properties"]["error"]["properties"]["code"]["enum"].AsArray().Select(x => (string)x).ToList();
            var problems = new List<string>();
            var used = new HashSet<string>();
            var names = new List<string>();
            foreach (var path in api["paths"].AsObject())
                foreach (var operation in path.Value.AsObject())
                {
                    string name = (string)operation.Value["operationId"];
                    names.Add(name);
                    if (!path.Key.EndsWith("/" + name, StringComparison.Ordinal)) problems.Add(name + " is not the path name");
                    var responses = operation.Value["responses"].AsObject();
                    if (!responses.Any(r => r.Key.StartsWith("2", StringComparison.Ordinal))) problems.Add(name + " has no success answer");
                    foreach (var r in responses.Where(r => !r.Key.StartsWith("2", StringComparison.Ordinal)))
                    {
                        var codes = r.Value["x-error-codes"];
                        if (codes == null) { problems.Add(name + " " + r.Key + " has no error code"); continue; }
                        foreach (string code in codes.AsArray().Select(x => (string)x))
                        {
                            used.Add(code);
                            if (!listed.Contains(code)) problems.Add(name + " uses " + code);
                        }
                    }
                }
            problems.AddRange(listed.Except(used).Select(c => c + " is never used"));
            Assert.That(names, Is.Unique);
            Assert.That(problems, Is.Empty);
        }

        [TestCase(TestName = "IT-05-06 every $ref points to a schema")]
        public void ReferencesExist()
        {
            string text = api.ToJsonString().Replace("\\u0022", "\"");
            var names = api["components"]["schemas"].AsObject().Select(p => p.Key).ToList();
            var refs = System.Text.RegularExpressions.Regex.Matches(text, "#/components/schemas/([A-Za-z0-9]+)").Select(m => m.Groups[1].Value).Distinct().ToList();
            Assert.That(refs, Is.Not.Empty);
            Assert.That(refs.Except(names), Is.Empty);
            Assert.That(names.Except(refs).Except(new[] { "SessionRecord", "NewEvent", "BehaviorEvent" }), Is.Empty, "unused schemas");
        }
    }
}
