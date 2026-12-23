using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using NUnit.Framework;

namespace VRFireSafety.Integration
{
    /// <summary>Runs the D12 seed script into a temporary folder and reads it back.</summary>
    public static class TestData
    {
        public static readonly string RepoRoot = Path.GetFullPath(typeof(TestData).Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>().First(a => a.Key == "RepoRoot").Value);

        private static readonly Lazy<string> SeedFolder = new Lazy<string>(Seed);
        public static string Folder { get { return SeedFolder.Value; } }

        private static string Seed()
        {
            string folder = Path.Combine(Path.GetTempPath(), "vrfs-it-" + Guid.NewGuid().ToString("N"));
            AppDomain.CurrentDomain.ProcessExit += delegate { if (Directory.Exists(folder)) Directory.Delete(folder, true); };
            var start = new ProcessStartInfo("node") { RedirectStandardError = true, UseShellExecute = false };
            start.ArgumentList.Add(Path.Combine(RepoRoot, "tests", "data", "seed.mjs"));
            start.ArgumentList.Add(folder);
            start.RedirectStandardOutput = true;
            using (Process p = Process.Start(start))
            {
                p.StandardOutput.ReadToEnd();
                string error = p.StandardError.ReadToEnd();
                p.WaitForExit();
                if (p.ExitCode != 0) throw new InvalidOperationException("seed.mjs failed: " + error);
            }
            return folder;
        }

        public static JsonNode Json(params string[] path)
        {
            return JsonNode.Parse(File.ReadAllText(Path.Combine(new[] { Folder }.Concat(path).ToArray())));
        }

        public static double Reference { get { return Json("cases.json")["reference_seconds"].GetValue<double>(); } }

        public static IEnumerable<JsonNode> Cases { get { return Json("cases.json")["cases"].AsArray(); } }

        public static IEnumerable<string> SessionIds
        {
            get { return Directory.GetDirectories(Path.Combine(Folder, "sessions")).Select(Path.GetFileName).OrderBy(x => x, StringComparer.Ordinal); }
        }

        public static List<JsonNode> Events(string sessionId)
        {
            return File.ReadLines(Path.Combine(Folder, "sessions", sessionId, "events.jsonl")).Select(l => JsonNode.Parse(l)).ToList();
        }

        public static JsonNode Score(string sessionId)
        {
            return File.Exists(Path.Combine(Folder, "sessions", sessionId, "score.json")) ? Json("sessions", sessionId, "score.json") : null;
        }

        /// <summary>
        /// Reports the differences between the prototype and the documents. Only the exact differences listed for a
        /// known defect are shown as skipped; anything else fails, so a new defect cannot hide behind an old one.
        /// VRFS_STRICT=1 makes every difference fail.
        /// </summary>
        public static void Report(List<string> differences, string defects = "", params string[] known)
        {
            if (differences.Count == 0) return;
            var unexpected = differences.Except(known).ToList();
            if (unexpected.Count > 0) Assert.Fail("NEW: " + string.Join("; ", unexpected) + " (known " + defects + ": " + string.Join("; ", differences.Intersect(known)) + ")");
            string text = defects + " " + string.Join("; ", differences);
            if (Environment.GetEnvironmentVariable("VRFS_STRICT") == "1") Assert.Fail(text);
            Assert.Ignore(text);
        }
    }
}
