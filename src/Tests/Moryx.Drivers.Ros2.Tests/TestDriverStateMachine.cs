// Copyright (c) 2026 Phoenix Contact GmbH & Co. KG
// Licensed under the Apache License, Version 2.0

using Moryx.AbstractionLayer.Drivers;
using Moryx.AbstractionLayer.Drivers.Ros2;
using Moryx.Drivers.Ros2.States;
using Moryx.Drivers.Ros2.Topics;

namespace Moryx.Drivers.Ros2.Tests;

[TestFixture]
public class TestDriverStateMachine : Ros2DriverTestBase
{
    [Test(Description = "An initialized driver is offline and has no ROS node")]
    public void Initialize_DriverIsDisconnected()
    {
        // Assert
        Assert.That(Driver.CurrentState, Is.InstanceOf<DisconnectedState>());
        Assert.That(Driver.CurrentState.Classification, Is.EqualTo(StateClassification.Offline));
        Assert.That(Network.Clients, Is.Empty);
    }

    [Test(Description = "Without expected nodes the driver is running after start")]
    public async Task Start_NoExpectedNodes_Running()
    {
        // Act
        await StartDriverAsync();

        // Assert
        Assert.That(Driver.CurrentState, Is.InstanceOf<RunningState>());
        Assert.That(Driver.CurrentState.Classification, Is.EqualTo(StateClassification.Running));
        Assert.That(Network.Current!.Connected, Is.True);
        Assert.That(Driver.FullyQualifiedName, Is.EqualTo("/moryx_driver"));
        Assert.That(Driver.DomainId, Is.EqualTo(42));
    }

    [Test(Description = "The driver waits for missing expected nodes")]
    public async Task Start_ExpectedNodeMissing_WaitingForNodes()
    {
        // Arrange
        Driver.ExpectedNodes = ["/robot/arm_controller"];
        Network.SetNodes("/talker");

        // Act
        await StartDriverAsync();

        // Assert
        Assert.That(Driver.CurrentState, Is.InstanceOf<WaitingForNodesState>());
        Assert.That(Driver.CurrentState.Classification, Is.EqualTo(StateClassification.Initializing));
        Assert.That(Driver.AllExpectedNodesAvailable, Is.False);
        Assert.That(Driver.ExpectedNodeStatus, Is.EqualTo(new[] { "/robot/arm_controller: missing" }));
    }

    [Test(Description = "The driver is running as soon as all expected nodes are available")]
    public async Task Start_ExpectedNodesAvailable_Running()
    {
        // Arrange
        Driver.ExpectedNodes = ["/talker", "listener"];
        Network.SetNodes("/talker", "/listener");

        // Act
        await StartDriverAsync();

        // Assert
        Assert.That(Driver.CurrentState, Is.InstanceOf<RunningState>());
        Assert.That(Driver.IsNodeAvailable("/listener"), Is.True);
        Assert.That(((IRos2Driver)Driver).ExpectedNodes, Is.EqualTo(new[] { "/talker", "/listener" }), "Names are normalized");
    }

    [Test(Description = "Appearing and disappearing expected nodes switch between running and waiting")]
    public async Task GraphChanged_ExpectedNode_SwitchesState()
    {
        // Arrange
        Driver.ExpectedNodes = ["/robot/arm_controller"];
        await StartDriverAsync();
        var appeared = new List<string>();
        var disappeared = new List<string>();
        Driver.NodeAppeared += (_, node) => appeared.Add(node.FullyQualifiedName);
        Driver.NodeDisappeared += (_, node) => disappeared.Add(node.FullyQualifiedName);

        // Act
        Network.SetNodes("/robot/arm_controller", "/talker");
        var stateAfterAppear = Driver.CurrentState;
        Network.SetNodes("/talker");
        var stateAfterDisappear = Driver.CurrentState;

        // Assert
        Assert.That(stateAfterAppear, Is.InstanceOf<RunningState>());
        Assert.That(stateAfterDisappear, Is.InstanceOf<WaitingForNodesState>());
        Assert.That(appeared, Is.EquivalentTo(new[] { "/robot/arm_controller", "/talker" }));
        Assert.That(disappeared, Is.EqualTo(new[] { "/robot/arm_controller" }));
        Assert.That(Driver.DiscoveredNodes, Is.EqualTo(new[] { "/talker" }));
    }

    [Test(Description = "Changing the expected nodes at runtime re-evaluates the state")]
    public async Task ExpectedNodesChanged_WhileRunning_WaitingForNodes()
    {
        // Arrange
        await StartDriverAsync();

        // Act
        Driver.ExpectedNodes = ["/missing"];

        // Assert
        Assert.That(Driver.CurrentState, Is.InstanceOf<WaitingForNodesState>());
    }

    [Test(Description = "Failed connection attempts are retried until they succeed")]
    public async Task Start_ConnectFails_RetriesUntilConnected()
    {
        // Arrange
        Network.FailConnect = true;

        // Act
        await StartDriverAsync();
        var stateAfterFailure = Driver.CurrentState;
        await WaitUntilAsync(() => Network.Clients.Count >= 2);
        Network.FailConnect = false;
        await WaitUntilAsync(() => Driver.CurrentState is RunningState);

        // Assert
        Assert.That(stateAfterFailure, Is.InstanceOf<ConnectingState>());
        Assert.That(stateAfterFailure.Classification, Is.EqualTo(StateClassification.Initializing));
        Assert.That(Network.Clients.Take(Network.Clients.Count - 1).All(c => c.Disposed), Is.True, "Failed clients are released");
    }

    [Test(Description = "Stopping the driver while retrying cancels further attempts")]
    public async Task Stop_WhileConnecting_StopsRetrying()
    {
        // Arrange
        Network.FailConnect = true;
        Driver.ReconnectDelayMs = 50;
        await StartDriverAsync();

        // Act
        await StopDriverAsync();
        var attempts = Network.Clients.Count;
        await Task.Delay(200);

        // Assert
        Assert.That(Driver.CurrentState, Is.InstanceOf<DisconnectedState>());
        Assert.That(Network.Clients, Has.Count.EqualTo(attempts));
    }

    [Test(Description = "Stopping the driver releases the ROS node and all topics")]
    public async Task Stop_WhileRunning_ReleasesConnection()
    {
        // Arrange
        Network.SetNodes("/talker");
        var topic = await AddTopicAsync(new Ros2TopicPrimitive { Identifier = "/chatter", MessageNameEnum = TypeCode.String });
        await StartDriverAsync();
        var client = Network.Current!;
        var disappeared = new List<string>();
        Driver.NodeDisappeared += (_, node) => disappeared.Add(node.FullyQualifiedName);

        // Act
        await StopDriverAsync();

        // Assert
        Assert.That(Driver.CurrentState.Classification, Is.EqualTo(StateClassification.Offline));
        Assert.That(client.Disposed, Is.True);
        Assert.That(client.Publishers.Single().Disposed, Is.True);
        Assert.That(client.Subscriptions.Single().Disposed, Is.True);
        Assert.That(Driver.Nodes, Is.Empty);
        Assert.That(disappeared, Is.EqualTo(new[] { "/talker" }));
        await Assert.ThrowsAsync<DriverStateException>(() => topic.SendAsync("hello"));
    }

    [Test(Description = "A restart after stop creates a new ROS node")]
    public async Task Start_AfterStop_CreatesNewClient()
    {
        // Arrange
        await StartDriverAsync();
        await StopDriverAsync();

        // Act
        await StartDriverAsync();

        // Assert
        Assert.That(Driver.CurrentState, Is.InstanceOf<RunningState>());
        Assert.That(Network.Clients, Has.Count.EqualTo(2));
        Assert.That(Network.Clients[0].Disposed, Is.True);
    }

    [Test(Description = "A reconnect recreates the ROS node")]
    public async Task Reconnect_WhileRunning_CreatesNewClient()
    {
        // Arrange
        await StartDriverAsync();

        // Act
        Driver.Reconnect();

        // Assert
        Assert.That(Driver.CurrentState, Is.InstanceOf<RunningState>());
        Assert.That(Network.Clients, Has.Count.EqualTo(2));
        Assert.That(Network.Clients[0].Disposed, Is.True);
    }

    [Test(Description = "Changing the node name of a running driver recreates the ROS node")]
    public async Task NodeNameChanged_WhileRunning_Reconnects()
    {
        // Arrange
        await StartDriverAsync();

        // Act
        Driver.NodeName = "other";
        Driver.Namespace = "/cell";

        // Assert
        Assert.That(Network.Current!.FullyQualifiedName, Is.EqualTo("/cell/other"));
        Assert.That(Driver.FullyQualifiedName, Is.EqualTo("/cell/other"));
    }
}
