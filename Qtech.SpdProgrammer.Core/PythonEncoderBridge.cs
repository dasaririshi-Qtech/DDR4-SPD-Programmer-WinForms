using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Qtech.SpdProgrammer.Core;

public sealed record ReferenceGenerationResult(
    byte[] SpdData,
    string ApiVersion,
    int TotalParameterChecks,
    bool ReferenceMatch,
    bool ProductionAuthorized,
    bool PhysicalProgrammingAuthorized,
    string RawReportJson);

public sealed record BackendInspectionResult(
    string ModuleName,
    string Owner,
    string Status,
    int PythonFileCount,
    Dictionary<string, List<string>> FoundFunctions,
    List<string> MissingFunctions,
    string RuntimeSummary,
    string PendingSummary);

public static class PythonEncoderBridge
{
    public static ReferenceGenerationResult GenerateReference(string? repoRoot = null, string pythonExecutable = "python")
    {
        string root = repoRoot ?? SpdConstants.DefaultPythonRepoRoot;
        string guiDir = Path.Combine(root, "GUI");
        if (!Directory.Exists(guiDir))
            throw new DirectoryNotFoundException($"Python GUI bridge folder not found: {guiDir}");

        const string script = """
import json, sys
sys.path.insert(0, sys.argv[1])
from encoder_bridge import generate_reference
data, report = generate_reference()
print(json.dumps({"spd_hex": data.hex(), "report": report}))
""";

        string stdout = RunPython(pythonExecutable, script, guiDir);
        using var doc = JsonDocument.Parse(stdout);
        var rootElem = doc.RootElement;
        byte[] spd = Convert.FromHexString(rootElem.GetProperty("spd_hex").GetString()!);
        SpdConstants.ValidateSpdImage(spd, requireDdr4: true);

        var report = rootElem.GetProperty("report");
        return new ReferenceGenerationResult(
            SpdData: spd,
            ApiVersion: report.TryGetProperty("api_version", out var v) ? v.GetString() ?? "unknown" : "unknown",
            TotalParameterChecks: report.TryGetProperty("total_parameter_checks", out var c) ? c.GetInt32() : 0,
            ReferenceMatch: report.TryGetProperty("reference_match", out var rm) && rm.GetBoolean(),
            ProductionAuthorized: report.TryGetProperty("production_authorized", out var pa) && pa.GetBoolean(),
            PhysicalProgrammingAuthorized: report.TryGetProperty("physical_programming_authorized", out var ppa) && ppa.GetBoolean(),
            RawReportJson: report.GetRawText());
    }

    public static string DescribeByteUsingPython(byte[] spd, int address, string? reportJson, string? repoRoot = null, string pythonExecutable = "python")
    {
        SpdConstants.ValidateSpdImage(spd);
        if (address is < 0 or > 511)
            throw new ArgumentOutOfRangeException(nameof(address));

        string root = repoRoot ?? SpdConstants.DefaultPythonRepoRoot;
        string guiDir = Path.Combine(root, "GUI");

        const string script = """
import json, sys
sys.path.insert(0, sys.argv[1])
from spd_byte_details import describe
data = bytes.fromhex(sys.argv[2])
addr = int(sys.argv[3])
report = json.loads(sys.argv[4]) if sys.argv[4] else None
print(describe(data, addr, report))
""";

        return RunPython(pythonExecutable, script, guiDir, Convert.ToHexString(spd), address.ToString(), reportJson ?? "");
    }

    public static List<BackendInspectionResult> InspectBackendsStatic(string? repoRoot = null)
    {
        string root = repoRoot ?? SpdConstants.DefaultPythonRepoRoot;

        var specs = new[]
        {
            (
                Name: "Encoder",
                Owner: "Engineer 1 - Encoder (Encoder/src/encoder_api.py)",
                Expected: new[] { "load_configuration", "generate_spd", "generate_report", "export_spd", "get_encoder_info" },
                Runtime: "Verified offline via Python bridge for fixed provisional 16 GiB DDR4-3200 SO-DIMM reference profile (35 parameter checks). Arbitrary draft encoding not supported.",
                Pending: "Arbitrary GUI configuration encoding; production authorization (FALSE)."
            ),
            (
                Name: "Decoder",
                Owner: "Engineer 2 - Independent Decoder and Validator",
                Expected: new[] { "decode_spd", "validate_spd" },
                Runtime: "Not yet verified (independent Decoder not integrated).",
                Pending: "Independent Python Decoder source implementation and validation integration."
            ),
            (
                Name: "UART",
                Owner: "Engineer 4 - TM4C1294 Hardware Transport",
                Expected: new[] { "connect", "read_spd", "write_spd", "verify_spd", "disconnect" },
                Runtime: "PC-side UART packet engine (SpdProtocol.cs: 0x24 start, LE length, 0x01/0x02/0x03 IDs, XOR checksum, 517/6/517-byte frames) verified offline. Physical serial transport DISABLED.",
                Pending: "TM4C1294 UART/I2C embedded firmware confirmation, physical transport backend, and hardware authorization (FALSE)."
            )
        };

        var results = new List<BackendInspectionResult>();
        var defRegex = new Regex(@"^def\s+([A-Za-z_][A-Za-z0-9_]*)\s*\(", RegexOptions.Multiline | RegexOptions.Compiled);

        foreach (var spec in specs)
        {
            string folder = Path.Combine(root, spec.Name);
            var found = new Dictionary<string, List<string>>();
            int fileCount = 0;

            if (Directory.Exists(folder))
            {
                var pyFiles = Directory.EnumerateFiles(folder, "*.py", SearchOption.AllDirectories)
                    .Where(p =>
                    {
                        string rel = Path.GetRelativePath(folder, p);
                        string[] parts = rel.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                        string fileName = Path.GetFileName(p);
                        return !parts.Any(part => part.StartsWith('.') || part is "__pycache__" or "tests" or "venv")
                               && !fileName.StartsWith("test_", StringComparison.OrdinalIgnoreCase)
                               && !fileName.EndsWith("_test.py", StringComparison.OrdinalIgnoreCase)
                               && !string.Equals(fileName, "conftest.py", StringComparison.OrdinalIgnoreCase);
                    })
                    .OrderBy(p => p, StringComparer.OrdinalIgnoreCase);

                foreach (string file in pyFiles)
                {
                    fileCount++;
                    string rel = Path.GetRelativePath(folder, file);
                    string text = File.ReadAllText(file);
                    foreach (Match match in defRegex.Matches(text))
                    {
                        string fn = match.Groups[1].Value;
                        if (spec.Expected.Contains(fn))
                        {
                            if (!found.TryGetValue(fn, out var list))
                            {
                                list = [];
                                found[fn] = list;
                            }
                            if (!list.Contains(rel))
                                list.Add(rel);
                        }
                    }
                }
            }

            var missing = spec.Expected.Where(fn => !found.ContainsKey(fn)).ToList();
            string status = fileCount == 0
                ? "AWAITING BACKEND SOURCE"
                : missing.Count == 0
                    ? (spec.Name == "Encoder" ? "DECLARATIONS FOUND - ACTUAL ENCODER API" : "DECLARATIONS FOUND - REVIEW REQUIRED")
                    : "PROPOSED INTERFACE INCOMPLETE";

            results.Add(new BackendInspectionResult(
                spec.Name, spec.Owner, status, fileCount, found, missing, spec.Runtime, spec.Pending));
        }

        return results;
    }

    private static string RunPython(string pythonExecutable, string script, params string[] args)
    {
        var psi = new ProcessStartInfo
        {
            FileName = pythonExecutable,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        psi.ArgumentList.Add("-c");
        psi.ArgumentList.Add(script);
        foreach (string arg in args)
            psi.ArgumentList.Add(arg);

        using var process = Process.Start(psi)
            ?? throw new InvalidOperationException($"Unable to start '{pythonExecutable}'.");

        string stdout = process.StandardOutput.ReadToEnd();
        string stderr = process.StandardError.ReadToEnd();
        process.WaitForExit(15000);

        if (process.ExitCode != 0)
            throw new InvalidOperationException($"Python bridge failed (exit {process.ExitCode}): {stderr.Trim()}");

        return stdout.Trim();
    }
}
