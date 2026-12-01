using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace WorkflowApp.Tests;

public class RegisterShipmentTests
{
    private static readonly Order Order =
        new("order-1", new OrderItem("RBD1000", "RubberDuck", 2, 5m), new ContactInfo("Test", "The Netherlands"));

    [Fact]
    public async Task GivenOk_WhenRunning_ThenPostsToRegisterShipmentAndReturnsTheResult()
    {
        var handler = StubHttpMessageHandler.Json(
            HttpStatusCode.OK,
            """{"shippingService":"Shipping Service A","id":"abc","isRegistered":true}""");
        var httpClient = new HttpClient(handler) { BaseAddress = new Uri("http://shipping-app") };
        var activity = new RegisterShipment(httpClient, NullLoggerFactory.Instance);

        var result = await activity.RunAsync(
            FakeActivityContext.Create(),
            new RegisterShipmentRequest(Order, "Shipping Service A"));

        Assert.Equal(new RegisterShipmentResult("Shipping Service A", "abc", true), result);
        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("http://shipping-app/registerShipment", request.Uri!.ToString());
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.Accepted)]
    public async Task GivenAnyStatusOtherThanOk_WhenRunning_ThenThrows(HttpStatusCode status)
    {
        var handler = StubHttpMessageHandler.Json(status, "{}");
        var httpClient = new HttpClient(handler) { BaseAddress = new Uri("http://shipping-app") };
        var activity = new RegisterShipment(httpClient, NullLoggerFactory.Instance);

        var exception = await Assert.ThrowsAsync<Exception>(() => activity.RunAsync(
            FakeActivityContext.Create(),
            new RegisterShipmentRequest(Order, "Shipping Service A")));

        Assert.StartsWith("Failed to register shipment. Reason:", exception.Message);
    }
}
