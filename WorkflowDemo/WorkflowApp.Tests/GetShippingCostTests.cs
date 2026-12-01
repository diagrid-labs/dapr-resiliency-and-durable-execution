using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace WorkflowApp.Tests;

public class GetShippingCostTests
{
    private static readonly Order Order =
        new("order-1", new OrderItem("RBD1000", "RubberDuck", 2, 5m), new ContactInfo("Test", "The Netherlands"));

    [Fact]
    public async Task WhenRunning_ThenPostsRequestToCalculateCostAndReturnsTheShippingResult()
    {
        var handler = StubHttpMessageHandler.Json(
            HttpStatusCode.OK,
            """{"shippingService":"Shipping Service B","isShippingAvailable":true,"cost":12.34}""");
        var httpClient = new HttpClient(handler) { BaseAddress = new Uri("http://shipping-app") };
        var activity = new GetShippingCost(httpClient, NullLoggerFactory.Instance);

        var result = await activity.RunAsync(
            FakeActivityContext.Create(),
            new ShippingCostRequest("Shipping Service B", Order));

        Assert.Equal(new ShippingCostResult("Shipping Service B", true, 12.34m), result);
        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("http://shipping-app/calculateCost", request.Uri!.ToString());
        Assert.Contains("\"shippingService\":\"Shipping Service B\"", request.Body);
        Assert.Contains("\"id\":\"order-1\"", request.Body);
    }
}
