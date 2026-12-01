using Dapr.Client;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace WorkflowApp.Tests;

public class UpdateInventoryTests
{
    private static readonly OrderItem Item = new("RBD1000", "RubberDuck", 2, 5m);

    private static DaprClient ClientWithStock(int? quantity)
    {
        var daprClient = Substitute.For<DaprClient>();
        daprClient.GetStateAsync<ProductInventory>(
                "inventory", "RBD1000",
                Arg.Any<ConsistencyMode?>(), Arg.Any<IReadOnlyDictionary<string, string>?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(
                quantity is null ? null! : new ProductInventory("RBD1000", quantity.Value)));
        return daprClient;
    }

    [Fact]
    public async Task GivenEnoughStock_WhenRunning_ThenReducesQuantityAndReturnsSufficient()
    {
        var daprClient = ClientWithStock(5);

        var result = await new UpdateInventory(daprClient, NullLoggerFactory.Instance)
            .RunAsync(FakeActivityContext.Create(), Item);

        Assert.Equal(new InventoryResult(true, true), result);
        await daprClient.Received(1).SaveStateAsync(
            "inventory", "RBD1000", new ProductInventory("RBD1000", 3),
            Arg.Any<StateOptions?>(), Arg.Any<IReadOnlyDictionary<string, string>?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GivenExactlyEnoughStock_WhenRunning_ThenReducesQuantityToZero()
    {
        var daprClient = ClientWithStock(2);

        var result = await new UpdateInventory(daprClient, NullLoggerFactory.Instance)
            .RunAsync(FakeActivityContext.Create(), Item);

        Assert.Equal(new InventoryResult(true, true), result);
        await daprClient.Received(1).SaveStateAsync(
            "inventory", "RBD1000", new ProductInventory("RBD1000", 0),
            Arg.Any<StateOptions?>(), Arg.Any<IReadOnlyDictionary<string, string>?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GivenInsufficientStock_WhenRunning_ThenDoesNotSaveAndReturnsInsufficient()
    {
        var daprClient = ClientWithStock(1);

        var result = await new UpdateInventory(daprClient, NullLoggerFactory.Instance)
            .RunAsync(FakeActivityContext.Create(), Item);

        Assert.Equal(new InventoryResult(true, false), result);
        await daprClient.DidNotReceiveWithAnyArgs().SaveStateAsync<ProductInventory>(
            default!, default!, default!, default, default, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task GivenUnknownProduct_WhenRunning_ThenDoesNotSaveAndReturnsUnknown()
    {
        var daprClient = ClientWithStock(null);

        var result = await new UpdateInventory(daprClient, NullLoggerFactory.Instance)
            .RunAsync(FakeActivityContext.Create(), Item);

        Assert.Equal(new InventoryResult(false, false), result);
        await daprClient.DidNotReceiveWithAnyArgs().SaveStateAsync<ProductInventory>(
            default!, default!, default!, default, default, TestContext.Current.CancellationToken);
    }
}

public class UndoUpdateInventoryTests
{
    private static readonly OrderItem Item = new("RBD1000", "RubberDuck", 2, 5m);

    [Fact]
    public async Task GivenKnownProduct_WhenRunning_ThenAddsTheQuantityBack()
    {
        var daprClient = Substitute.For<DaprClient>();
        daprClient.GetStateAsync<ProductInventory>(
                "inventory", "RBD1000",
                Arg.Any<ConsistencyMode?>(), Arg.Any<IReadOnlyDictionary<string, string>?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ProductInventory("RBD1000", 3)));

        var result = await new UndoUpdateInventory(daprClient, NullLoggerFactory.Instance)
            .RunAsync(FakeActivityContext.Create(), Item);

        Assert.Equal(new InventoryResult(true, true), result);
        await daprClient.Received(1).SaveStateAsync(
            "inventory", "RBD1000", new ProductInventory("RBD1000", 5),
            Arg.Any<StateOptions?>(), Arg.Any<IReadOnlyDictionary<string, string>?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GivenUnknownProduct_WhenRunning_ThenDoesNotSaveAndReturnsUnknown()
    {
        var daprClient = Substitute.For<DaprClient>();
        daprClient.GetStateAsync<ProductInventory>(
                "inventory", "RBD1000",
                Arg.Any<ConsistencyMode?>(), Arg.Any<IReadOnlyDictionary<string, string>?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<ProductInventory>(null!));

        var result = await new UndoUpdateInventory(daprClient, NullLoggerFactory.Instance)
            .RunAsync(FakeActivityContext.Create(), Item);

        Assert.Equal(new InventoryResult(false, false), result);
        await daprClient.DidNotReceiveWithAnyArgs().SaveStateAsync<ProductInventory>(
            default!, default!, default!, default, default, TestContext.Current.CancellationToken);
    }
}
