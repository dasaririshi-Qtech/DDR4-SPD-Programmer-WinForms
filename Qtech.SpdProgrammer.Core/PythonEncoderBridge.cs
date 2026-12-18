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

public sealed record DecoderBridgeResult(
    string FormattedReport,
    string Complete512ByteTxtReport,
    string RawReportJson,
    bool BaseCrcValid,
    ushort BaseStoredCrc,
    ushort BaseCalculatedCrc,
    bool ModuleCrcValid,
    ushort ModuleStoredCrc,
    ushort ModuleCalculatedCrc,
    string ValidationStatus,
    string TargetStatus,
    int ErrorCount,
    int WarningCount);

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
        byte[] spd = Convert.FromHexString(rootElem.GetProperty("spd_hex").GetString() ?? "");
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

    public static DecoderBridgeResult DecodeImage(byte[] spd, string sourceName = "SPD Image", string? repoRoot = null, string pythonExecutable = "python")
    {
        SpdConstants.ValidateSpdImage(spd, requireDdr4: true);
        string root = repoRoot ?? SpdConstants.DefaultPythonRepoRoot;
        string guiDir = Path.Combine(root, "GUI");
        if (!Directory.Exists(guiDir))
            throw new DirectoryNotFoundException($"Python GUI bridge folder not found: {guiDir}");

        const string script = """
import json, sys
sys.path.insert(0, sys.argv[1])
from decoder_bridge import decode_image, format_report, format_complete_512_byte_txt_report
data = bytes.fromhex(sys.argv[2])
source_name = sys.argv[3]
report = decode_image(data)
print(json.dumps({
    "report": report,
    "formatted": format_report(report),
    "txt_512": format_complete_512_byte_txt_report(data, report, source_name=source_name)
}))
""";

        string stdout = RunPython(pythonExecutable, script, guiDir, Convert.ToHexString(spd), sourceName);
        using var doc = JsonDocument.Parse(stdout);
        var rootElem = doc.RootElement;
        var report = rootElem.GetProperty("report");
        var crc = report.GetProperty("crc");
        var baseCrc = crc.GetProperty("base");
        var modCrc = crc.GetProperty("module");
        var val = report.GetProperty("validation");

        return new DecoderBridgeResult(
            FormattedReport: rootElem.GetProperty("formatted").GetString() ?? "",
            Complete512ByteTxtReport: rootElem.GetProperty("txt_512").GetString() ?? "",
            RawReportJson: report.GetRawText(),
            BaseCrcValid: baseCrc.GetProperty("valid").GetBoolean(),
            BaseStoredCrc: (ushort)baseCrc.GetProperty("stored").GetInt32(),
            BaseCalculatedCrc: (ushort)baseCrc.GetProperty("calculated").GetInt32(),
            ModuleCrcValid: modCrc.GetProperty("valid").GetBoolean(),
            ModuleStoredCrc: (ushort)modCrc.GetProperty("stored").GetInt32(),
            ModuleCalculatedCrc: (ushort)modCrc.GetProperty("calculated").GetInt32(),
            ValidationStatus: val.GetProperty("status").GetString() ?? "UNKNOWN",
            TargetStatus: val.GetProperty("target_status").GetString() ?? "UNKNOWN",
            ErrorCount: val.GetProperty("error_count").GetInt32(),
            WarningCount: val.GetProperty("warning_count").GetInt32());
    }

    public static string BuildFallback512ByteTxtReport(byte[] spd, string sourceName = "SPD Image")
    {
        SpdConstants.ValidateSpdImage(spd);
        var stats = SpdCrc.ComputeStatistics(spd);
        var crc = SpdCrc.InspectCrc(spd);

        var sb = new StringBuilder();
        sb.AppendLine("QTECH COMPLETE 512-BYTE DDR4 SPD REPORT");
        sb.AppendLine(new string('=', 48));
        sb.AppendLine($"Source: {sourceName}");
        sb.AppendLine("Mode: Offline development");
        sb.AppendLine($"Image size: {stats.TotalBytes} bytes ({stats.TotalBits} bits)");
        sb.AppendLine($"Memory type byte: 0x{spd[2]:X2}");
        sb.AppendLine($"Non-zero bytes: {stats.NonZeroBytes} | Zero-valued bytes: {stats.ZeroBytes}");
        sb.AppendLine($"SHA-256: {stats.Sha256}");
        sb.AppendLine(crc.ToDisplayString());
        sb.AppendLine("Production approval: NOT APPROVED");
        sb.AppendLine("Physical programming: DISABLED");
        sb.AppendLine();
        sb.AppendLine("COMPLETE 512-BYTE HEX & ASCII DUMP");
        sb.AppendLine(new string('=', 48));
        sb.AppendLine(SpdConstants.FormatHexDumpWithAscii(spd));
        sb.AppendLine();
        sb.AppendLine("COMPLETE 512-BYTE TABLE (BYTES 0-511)");
        sb.AppendLine(new string('=', 48));
        sb.AppendLine($"Non-zero bytes: {stats.NonZeroBytes} | Zero-valued bytes: {stats.ZeroBytes}");
        sb.AppendLine(" Dec    Hex   Val  Int    Binary  ASCII          Region");
        sb.AppendLine(new string('-', 74));

        for (int addr = 0; addr < spd.Length; addr++)
        {
            byte v = spd[addr];
            string ascii = SpdConstants.FormatAscii(v);
            string region = addr switch
            {
                <= 127 => "Base configuration (0-127)",
                <= 255 => "Module-specific (128-255)",
                <= 319 => "Reserved / hybrid (256-319)",
                <= 383 => "Manufacturing (320-383)",
                _ => "End-user area (384-511)"
            };
            sb.AppendLine($"{addr:D3}   0x{addr:X3}  0x{v:X2}  {v,3}  {Convert.ToString(v, 2).PadLeft(8, '0')}  {ascii,-13}  {region}");
        }
        return sb.ToString();
    }

    public static List<BackendInspectionResult> InspectBackendsStatic(string? repoRoot = null)
    {
        string root = repoRoot ?? SpdConstants.DefaultPythonRepoRoot;

        var specs = new[]
        {
            (
                Name: "Encoder",
                Owner: "Engineer 1 - Encoder (Python API + Native C# Encoder/CSharp)",
                Expected: new[] { "load_configuration", "generate_spd", "generate_report", "export_spd", "get_encoder_info" },
                Runtime: "Linked natively via ProjectReference to Encoder/CSharp/QTech.DDR4.Encoder.csproj (311 MSTest passed) and parity-checked against Python Encoder/src/encoder_api.py (310 pytest passed). Arbitrary draft encoding not supported.",
                Pending: "Arbitrary GUI configuration encoding; production authorization (FALSE)."
            ),
            (
                Name: "Decoder",
                Owner: "Engineer 2 - Independent Decoder (Decoder/DDR4_spd_decoder/)",
                Expected: new[] { "decode_spd", "validate_spd" },
                Runtime: "Verified offline via Python bridge to GUI/decoder_bridge.py (decode_spd, validate_spd, check_crc — 171 unit tests + 556 subtests).",
                Pending: "Resolution of manufacturing validation discrepancies; production authorization (FALSE)."
            ),
            (
                Name: "UART",
                Owner: "Engineer 4 - TM4C1294 Hardware Transport",
                Expected: new[] { "connect", "read_spd", "write_spd", "verify_spd", "disconnect" },
                Runtime: "PC-side UART packet engine (SpdProtocol.cs: 0x24 start, LE length, 0x01/0x02/0x03 IDs, XOR checksum, 517/6/517-byte frames) verified offline. Physical serial transport DISABLED.",
                Pending: "TM4C1294 UART/I2C protocol alignment, physical transport backend, and hardware authorization (FALSE)."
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
                    ? (spec.Name == "Encoder" ? "DECLARATIONS FOUND - ACTUAL ENCODER API" : "DECLARATIONS FOUND - ACTUAL DECODER")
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
        process.WaitForExit(30000);

        if (process.ExitCode != 0)
            throw new InvalidOperationException($"Python bridge failed (exit {process.ExitCode}): {stderr.Trim()}");

        return stdout.Trim();
    }
}
