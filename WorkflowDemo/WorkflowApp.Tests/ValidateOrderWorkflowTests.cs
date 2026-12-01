using System.Runtime.CompilerServices;
using Dapr.Workflow;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using WorkflowApp;
using Xunit;

namespace WorkflowApp.Tests;

public class ValidateOrderWorkflowTests
{
    private static readonly OrderItem Item = new("RBD1000", "RubberDuck", 2, 5.00m);
    private static readonly Order Order = new("order-1", Item, new ContactInfo("Test", "The Netherlands"));

    private static readonly string[] Providers =
    [
        "Shipping Service A",
        "Shipping Service B",
        "Shipping Service C"
    ];

    private static WorkflowContext CreateContext(
        InventoryResult inventoryResult,
        Dictionary<string, decimal>? costs = null)
    {
        var context = Substitute.For<WorkflowContext>();

        context.CallActivityAsync<InventoryResult>(
                Arg.Is(nameof(UpdateInventory)),
                Arg.Any<object?>(),
                Arg.Any<WorkflowTaskOptions?>())
            .Returns(Task.FromResult(inventoryResult));

        context.CallActivityAsync<GetShippingProvidersResult>(
                Arg.Is(nameof(GetShippingProviders)),
                Arg.Any<object?>(),
                Arg.Any<WorkflowTaskOptions?>())
            .Returns(Task.FromResult(new GetShippingProvidersResult(Providers)));

        context.CallActivityAsync<ShippingCostResult>(
                Arg.Is(nameof(GetShippingCost)),
                Arg.Any<object?>(),
                Arg.Any<WorkflowTaskOptions?>())
            .Returns(call =>
            {
                var request = (ShippingCostRequest)call.ArgAt<object?>(1)!;
                var cost = (costs ?? new()).GetValueOrDefault(request.ShippingService, 50m);
                return Task.FromResult(new ShippingCostResult(request.ShippingService, true, cost));
            });

        context.CallActivityAsync<RegisterShipmentResult>(
                Arg.Is(nameof(RegisterShipment)),
                Arg.Any<object?>(),
                Arg.Any<WorkflowTaskOptions?>())
            .Returns(call =>
            {
                var request = (RegisterShipmentRequest)call.ArgAt<object?>(1)!;
                return Task.FromResult(new RegisterShipmentResult(request.ShippingService, "shipment-1", true));
            });

        context.CallActivityAsync<InventoryResult>(
                Arg.Is(nameof(UndoUpdateInventory)),
                Arg.Any<object?>(),
                Arg.Any<WorkflowTaskOptions?>())
            .Returns(Task.FromResult(new InventoryResult(true, true)));

        return context;
    }

    private static IEnumerable<string> ActivityNames(WorkflowContext context) =>
        context.ReceivedCalls()
            .Where(call => call.GetMethodInfo().Name == nameof(WorkflowContext.CallActivityAsync))
            .Select(call => (string)call.GetArguments()[0]!);

    [Fact]
    public async Task GivenSufficientStock_WhenRunning_ThenRegistersShipmentWithCheapestProvider()
    {
        var context = CreateContext(
            new InventoryResult(true, true),
            new Dictionary<string, decimal>
            {
                ["Shipping Service A"] = 30m,
                ["Shipping Service B"] = 10m,
                ["Shipping Service C"] = 20m
            });

        var result = await new ValidateOrderWorkflow().RunAsync(context, Order);

        Assert.Equal(new InventoryResult(true, true), result.InventoryResult);
        Assert.NotNull(result.RegisterShipmentResult);
        Assert.Equal("Shipping Service B", result.RegisterShipmentResult!.ShippingService);
        Assert.True(result.RegisterShipmentResult.IsRegistered);

        _ = context.Received(1).CallActivityAsync<InventoryResult>(
            nameof(UpdateInventory), Item, Arg.Any<WorkflowTaskOptions?>());
        _ = context.Received(1).CallActivityAsync<RegisterShipmentResult>(
            nameof(RegisterShipment),
            Arg.Is<RegisterShipmentRequest>(r => r.Order == Order && r.ShippingService == "Shipping Service B"),
            Arg.Any<WorkflowTaskOptions?>());
    }

    [Fact]
    public async Task GivenSufficientStock_WhenRunning_ThenCallsActivitiesInOrder()
    {
        var context = CreateContext(new InventoryResult(true, true));

        await new ValidateOrderWorkflow().RunAsync(context, Order);

        Assert.Equal(
            [
                nameof(UpdateInventory),
                nameof(GetShippingProviders),
                nameof(GetShippingCost),
                nameof(GetShippingCost),
                nameof(GetShippingCost),
                nameof(RegisterShipment)
            ],
            ActivityNames(context));
    }

    [Fact]
    public async Task GivenSufficientStock_WhenRunning_ThenGetsShippingCostForEveryProvider()
    {
        var context = CreateContext(new InventoryResult(true, true));

        await new ValidateOrderWorkflow().RunAsync(context, Order);

        foreach (var provider in Providers)
        {
            _ = context.Received(1).CallActivityAsync<ShippingCostResult>(
                nameof(GetShippingCost),
                Arg.Is<ShippingCostRequest>(r => r.ShippingService == provider && r.Order == Order),
                Arg.Any<WorkflowTaskOptions?>());
        }
    }

    [Fact]
    public async Task GivenSufficientStock_WhenRunning_ThenGetShippingProvidersGetsRetryPolicy()
    {
        var context = CreateContext(new InventoryResult(true, true));

        await new ValidateOrderWorkflow().RunAsync(context, Order);

        _ = context.Received(1).CallActivityAsync<GetShippingProvidersResult>(
            nameof(GetShippingProviders),
            Arg.Is<GetShippingProvidersRequest>(r => r.Order == Order),
            Arg.Is<WorkflowTaskOptions?>(o => o != null && o.RetryPolicy != null));
    }

    [Fact]
    public async Task GivenInsufficientStock_WhenRunning_ThenOnlyUpdatesInventoryAndReturnsNoShipment()
    {
        var context = CreateContext(new InventoryResult(IsKnownProduct: true, IsSufficientStock: false));

        var result = await new ValidateOrderWorkflow().RunAsync(context, Order);

        Assert.Equal(new InventoryResult(true, false), result.InventoryResult);
        Assert.Null(result.RegisterShipmentResult);
        Assert.Equal([nameof(UpdateInventory)], ActivityNames(context));
    }

    [Fact]
    public async Task GivenUnknownProduct_WhenRunning_ThenReturnsNoShipment()
    {
        var context = CreateContext(new InventoryResult(IsKnownProduct: false, IsSufficientStock: false));

        var result = await new ValidateOrderWorkflow().RunAsync(context, Order);

        Assert.False(result.InventoryResult.IsKnownProduct);
        Assert.Null(result.RegisterShipmentResult);
        Assert.Equal([nameof(UpdateInventory)], ActivityNames(context));
    }

    [Fact]
    public async Task GivenShipmentRegistrationFails_WhenRunning_ThenUndoesInventoryUpdateAsCompensation()
    {
        var context = CreateContext(new InventoryResult(true, true));
        // WorkflowTaskFailureDetails has no public constructor and the workflow only reads ex.Message,
        // so an uninitialized instance is enough to satisfy the exception's null check.
        var details = (WorkflowTaskFailureDetails)RuntimeHelpers.GetUninitializedObject(typeof(WorkflowTaskFailureDetails));
        var failure = new WorkflowTaskFailedException("RegisterShipment failed", details);
        context.CallActivityAsync<RegisterShipmentResult>(
                Arg.Is(nameof(RegisterShipment)),
                Arg.Any<object?>(),
                Arg.Any<WorkflowTaskOptions?>())
            .Throws(failure);

        var result = await new ValidateOrderWorkflow().RunAsync(context, Order);

        // The workflow still completes: the inventory result is returned, without a shipment.
        Assert.Equal(new InventoryResult(true, true), result.InventoryResult);
        Assert.Null(result.RegisterShipmentResult);

        _ = context.Received(1).CallActivityAsync<InventoryResult>(
            nameof(UndoUpdateInventory), Item, Arg.Any<WorkflowTaskOptions?>());
        Assert.Equal(nameof(UndoUpdateInventory), ActivityNames(context).Last());
    }

    [Fact]
    public async Task GivenShipmentRegistrationSucceeds_WhenRunning_ThenDoesNotUndoInventoryUpdate()
    {
        var context = CreateContext(new InventoryResult(true, true));

        await new ValidateOrderWorkflow().RunAsync(context, Order);

        Assert.DoesNotContain(nameof(UndoUpdateInventory), ActivityNames(context));
    }
}
