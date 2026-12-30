namespace ClarissaBot.Tests;

using System.Net;
using System.Text.Json;
using ClarissaBot.Core.Models;
using ClarissaBot.Core.Services;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Moq;
using Moq.Protected;

public class NhtsaServiceTests
{
    private readonly Mock<ILogger<NhtsaService>> _mockLogger;
    private readonly IMemoryCache _memoryCache;

    public NhtsaServiceTests()
    {
        _mockLogger = new Mock<ILogger<NhtsaService>>();
        _memoryCache = new MemoryCache(new MemoryCacheOptions());
    }

    private HttpClient CreateMockHttpClient(string responseContent, HttpStatusCode statusCode = HttpStatusCode.OK)
    {
        var mockHandler = new Mock<HttpMessageHandler>();
        mockHandler.Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(new HttpResponseMessage
            {
                StatusCode = statusCode,
                Content = new StringContent(responseContent, System.Text.Encoding.UTF8, "application/json")
            });

        return new HttpClient(mockHandler.Object);
    }

    [Fact]
    public async Task GetRecallsAsync_ReturnsRecalls_WhenApiReturnsData()
    {
        // Arrange
        var expectedResponse = new RecallResponse
        {
            Count = 2,
            Results = 
            [
                new RecallInfo { CampaignNumber = "12V456000", Component = "AIR BAGS", Summary = "Test recall 1" },
                new RecallInfo { CampaignNumber = "12V789000", Component = "BRAKES", Summary = "Test recall 2" }
            ]
        };
        var httpClient = CreateMockHttpClient(JsonSerializer.Serialize(expectedResponse));
        var service = new NhtsaService(httpClient, _memoryCache, _mockLogger.Object);

        // Act
        var result = await service.GetRecallsAsync("Acura", "RDX", 2012);

        // Assert
        Assert.Equal(2, result.Count);
        Assert.NotNull(result.Results);
        Assert.Equal(2, result.Results.Count);
        Assert.Equal("12V456000", result.Results[0].CampaignNumber);
    }

    [Fact]
    public async Task GetRecallsAsync_ReturnsEmptyList_WhenApiReturnsNoData()
    {
        // Arrange
        var expectedResponse = new RecallResponse { Count = 0, Results = [] };
        var httpClient = CreateMockHttpClient(JsonSerializer.Serialize(expectedResponse));
        var service = new NhtsaService(httpClient, _memoryCache, _mockLogger.Object);

        // Act
        var result = await service.GetRecallsAsync("Unknown", "Car", 2020);

        // Assert
        Assert.Equal(0, result.Count);
        Assert.NotNull(result.Results);
        Assert.Empty(result.Results);
    }

    [Fact]
    public async Task GetComplaintsAsync_ReturnsComplaints_WhenApiReturnsData()
    {
        // Arrange
        var expectedResponse = new ComplaintResponse
        {
            Count = 1,
            Results = 
            [
                new ComplaintInfo
                {
                    OdiNumber = 11111111,
                    Components = "ENGINE",
                    Summary = "Engine issues",
                    Crash = false,
                    Fire = false
                }
            ]
        };
        var httpClient = CreateMockHttpClient(JsonSerializer.Serialize(expectedResponse));
        var service = new NhtsaService(httpClient, _memoryCache, _mockLogger.Object);

        // Act
        var result = await service.GetComplaintsAsync("Tesla", "Model 3", 2020);

        // Assert
        Assert.Equal(1, result.Count);
        Assert.NotNull(result.Results);
        Assert.Single(result.Results);
        Assert.Equal("ENGINE", result.Results[0].Components);
    }

    [Fact]
    public async Task GetRecallsAsync_Throws_WhenApiIsUnavailable()
    {
        // Arrange - create a client that will throw
        var mockHandler = new Mock<HttpMessageHandler>();
        mockHandler.Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>())
            .ThrowsAsync(new HttpRequestException("Network error"));

        var httpClient = new HttpClient(mockHandler.Object);
        var service = new NhtsaService(httpClient, _memoryCache, _mockLogger.Object);

        // Act & Assert - an outage must not look like "no recalls"
        await Assert.ThrowsAsync<HttpRequestException>(() => service.GetRecallsAsync("Test", "Car", 2020));
    }

    [Fact]
    public async Task GetRecallsAsync_Throws_WhenApiReturnsServerError()
    {
        var service = CreateService("oops", HttpStatusCode.ServiceUnavailable);

        await Assert.ThrowsAsync<HttpRequestException>(() => service.GetRecallsAsync("Test", "Car", 2020));
    }

    [Fact]
    public async Task GetRecallsAsync_ReturnsEmptyList_WhenVehicleIsUnknown()
    {
        // NHTSA answers 400 with an empty list for vehicles it does not know
        var service = CreateService("""{"Count":0,"Message":"Results returned successfully","results":[]}""", HttpStatusCode.BadRequest);

        var result = await service.GetRecallsAsync("Ford", "Notamodel", 2020);

        Assert.Equal(0, result.Count);
    }

    [Fact]
    public async Task DecodeVinAsync_ReadsVehicleDetails()
    {
        var service = CreateService("""
            {"Count":3,"Results":[
              {"Value":"HONDA","ValueId":"474","Variable":"Make","VariableId":26},
              {"Value":"Accord","ValueId":"1861","Variable":"Model","VariableId":28},
              {"Value":"2003","ValueId":"","Variable":"Model Year","VariableId":29}]}
            """);

        var result = await service.DecodeVinAsync("1HGCM82633A004352");

        Assert.NotNull(result);
        Assert.Equal(("HONDA", "Accord", 2003), (result.Make, result.Model, result.Year));
    }

    [Fact]
    public async Task GetInvestigationsAsync_ReturnsOpenInvestigationsOnce()
    {
        // One entry per trim, each with the same investigations
        const string trim = """
            {"safetyIssues":{"investigations":[
              {"nhtsaActionNumber":"PE26001","subject":"Older","dateOpened":"2026-01-05T00:00:00Z","dateClosed":null},
              {"nhtsaActionNumber":"PE20001","subject":"Closed","dateOpened":"2020-01-05T00:00:00Z","dateClosed":"2021-01-05T00:00:00Z"},
              {"nhtsaActionNumber":"EA26008","subject":"Newer","dateOpened":"2026-12-28T00:00:00Z","dateClosed":null}]}}
            """;
        var service = CreateService($$"""{"results":[{{trim}},{{trim}}]}""");

        var result = await service.GetInvestigationsAsync("Tesla", "Model 3", 2021);

        Assert.True(result.VehicleFound);
        Assert.Equal(["EA26008", "PE26001"], result.Results.Select(i => i.ActionNumber));
    }

    [Fact]
    public async Task GetInvestigationsAsync_SaysSo_WhenVehicleIsNotListed()
    {
        var service = CreateService("""{"results":[]}""");

        var result = await service.GetInvestigationsAsync("Ford", "F-150", 2021);

        Assert.False(result.VehicleFound);
    }

    private NhtsaService CreateService(string responseContent, HttpStatusCode statusCode = HttpStatusCode.OK)
        => new(CreateMockHttpClient(responseContent, statusCode), _memoryCache, _mockLogger.Object);
}

