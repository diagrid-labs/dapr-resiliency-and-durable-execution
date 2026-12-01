using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace WorkflowApp.Tests;

public class GetShippingProvidersTests
{
    [Fact]
    public async Task WhenRunning_ThenReturnsTheThreeShippingServices()
    {
        var order = new Order("order-1", new OrderItem("RBD1000", "RubberDuck", 1, 5m), new ContactInfo("Test", "The Netherlands"));
        var activity = new GetShippingProviders(NullLoggerFactory.Instance);

        var result = await activity.RunAsync(FakeActivityContext.Create(), new GetShippingProvidersRequest(order));

        Assert.Equal(
            ["Shipping Service A", "Shipping Service B", "Shipping Service C"],
            result.ShippingProviders);
    }
}
