using System.Text.Json;
using QTech.DDR4.Encoder;

namespace Qtech.SpdProgrammer.Core;

public static class NativeCSharpEncoderBridge
{
    public static ReferenceGenerationResult GenerateReference(string? repoRoot = null)
    {
        string root = repoRoot ?? SpdConstants.DefaultPythonRepoRoot;
        string configPath = Path.Combine(root, "Encoder", "CSharp", "config", "ddr4_16gb.json");
        if (!File.Exists(configPath))
            throw new FileNotFoundException($"Official C# Encoder config not found: {configPath}");

        var config = EncoderApi.LoadConfiguration(configPath);
        byte[] spd = EncoderApi.GenerateSpd(config);
        SpdConstants.ValidateSpdImage(spd, requireDdr4: true);

        var reportObj = EncoderApi.GenerateReport(spd);
        string rawJson = JsonSerializer.Serialize(reportObj);
        using var doc = JsonDocument.Parse(rawJson);
        var report = doc.RootElement;

        return new ReferenceGenerationResult(
            SpdData: spd,
            ApiVersion: report.TryGetProperty("api_version", out var v) ? v.GetString() ?? EncoderApi.ApiVersion : EncoderApi.ApiVersion,
            TotalParameterChecks: report.TryGetProperty("total_parameter_checks", out var c) && c.ValueKind == JsonValueKind.Number ? c.GetInt32() : 0,
            ReferenceMatch: report.TryGetProperty("reference_match", out var rm) && rm.ValueKind is JsonValueKind.True or JsonValueKind.False && rm.GetBoolean(),
            ProductionAuthorized: report.TryGetProperty("production_authorized", out var pa) && pa.ValueKind is JsonValueKind.True or JsonValueKind.False && pa.GetBoolean(),
            PhysicalProgrammingAuthorized: report.TryGetProperty("physical_programming_authorized", out var ppa) && ppa.ValueKind is JsonValueKind.True or JsonValueKind.False && ppa.GetBoolean(),
            RawReportJson: rawJson);
    }
}
