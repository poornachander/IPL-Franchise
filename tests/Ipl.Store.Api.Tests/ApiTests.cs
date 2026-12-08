using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Ipl.Store.Api.Tests;

public sealed class ApiTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client;
    public ApiTests(WebApplicationFactory<Program> factory) => _client = factory.CreateClient();

    [Fact]
    public async Task MissingProductReturns404ProblemDetails()
    {
        var response = await _client.GetAsync("/api/v1/products/not-found");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task InvalidPageSizeReturns400ProblemDetails()
    {
        var response = await _client.GetAsync("/api/v1/products?pageSize=101");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
