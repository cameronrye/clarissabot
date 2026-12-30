namespace ClarissaBot.Core.Models;

using System.Text.Json.Serialization;

/// <summary>
/// An NHTSA defect investigation.
/// </summary>
public record InvestigationInfo
{
    [JsonPropertyName("nhtsaActionNumber")]
    public string? ActionNumber { get; init; }

    [JsonPropertyName("subject")]
    public string? Subject { get; init; }

    /// <summary>
    /// Description as HTML.
    /// </summary>
    [JsonPropertyName("summary")]
    public string? Summary { get; init; }

    [JsonPropertyName("dateOpened")]
    public string? DateOpened { get; init; }

    /// <summary>
    /// Empty while the investigation is open.
    /// </summary>
    [JsonPropertyName("dateClosed")]
    public string? DateClosed { get; init; }
}

/// <summary>
/// The open investigations for a vehicle.
/// </summary>
public record InvestigationResponse
{
    /// <summary>
    /// False when NHTSA lists no vehicle under this exact name, so nothing could be checked.
    /// </summary>
    public bool VehicleFound { get; init; }

    public int Count => Results.Count;

    public IReadOnlyList<InvestigationInfo> Results { get; init; } = [];
}

/// <summary>
/// NHTSA's vehicle lookup, which has one entry per trim of the vehicle.
/// </summary>
public record VehicleLookupResponse
{
    [JsonPropertyName("results")]
    public List<VehicleLookupResult>? Results { get; init; }
}

public record VehicleLookupResult
{
    [JsonPropertyName("safetyIssues")]
    public VehicleSafetyIssues? SafetyIssues { get; init; }
}

public record VehicleSafetyIssues
{
    [JsonPropertyName("investigations")]
    public List<InvestigationInfo>? Investigations { get; init; }
}
