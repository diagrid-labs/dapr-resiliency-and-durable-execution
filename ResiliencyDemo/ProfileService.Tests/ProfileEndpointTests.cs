using System.Net;
using System.Net.Http.Json;
using Dapr.Client;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;
using Xunit;

namespace ProfileService.Tests;

public sealed class ProfileEndpointTests : IDisposable
{
    private const string StateStore = "mystatestore";
    private static readonly SocialProfileDetails Profile = new(
        "profile-1",
        "Dapr",
        "https://bit.ly/dapr-discord",
        "https://bsky.app/profile/daprdev.bsky.social",
        "https://www.linkedin.com/company/daprdev");

    private readonly DaprClient _daprClient = Substitute.For<DaprClient>();
    private readonly WebApplicationFactory<Program> _factory;

    public ProfileEndpointTests()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<DaprClient>();
                services.AddSingleton(_daprClient);
            }));
    }

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task PostProfile_SavesTheProfileInTheStateStoreAndReturnsCreatedWithLocation()
    {
        using var client = _factory.CreateClient();

        var response = await client.PostAsJsonAsync("/profile", Profile, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("localhost/profile/profile-1", response.Headers.Location!.OriginalString);
        await _daprClient.Received(1).SaveStateAsync(
            StateStore, "profile-1", Profile,
            Arg.Any<StateOptions?>(), Arg.Any<IReadOnlyDictionary<string, string>?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetProfile_WhenTheProfileExists_ReturnsOkWithTheProfile()
    {
        _daprClient.GetStateAsync<SocialProfileDetails>(
                StateStore, "profile-1",
                Arg.Any<ConsistencyMode?>(), Arg.Any<IReadOnlyDictionary<string, string>?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Profile));
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/profile/profile-1", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<SocialProfileDetails>(TestContext.Current.CancellationToken);
        Assert.Equal(Profile, body);
    }

    [Fact]
    public async Task GetProfile_WhenTheProfileDoesNotExist_ReturnsNotFound()
    {
        _daprClient.GetStateAsync<SocialProfileDetails>(
                StateStore, "unknown",
                Arg.Any<ConsistencyMode?>(), Arg.Any<IReadOnlyDictionary<string, string>?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<SocialProfileDetails>(null!));
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/profile/unknown", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
