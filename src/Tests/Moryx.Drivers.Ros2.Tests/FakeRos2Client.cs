// Copyright (c) 2026 Phoenix Contact GmbH & Co. KG
// Licensed under the Apache License, Version 2.0

using Moryx.AbstractionLayer.Drivers.Ros2;
using Moryx.Drivers.Ros2.Client;

namespace Moryx.Drivers.Ros2.Tests;

/// <summary>
/// Simulated ROS network shared by all <see cref="FakeRos2Client"/>s created for a driver
/// </summary>
internal sealed class FakeRos2Network
{
    public List<FakeRos2Client> Clients { get; } = [];

    public List<Ros2NodeInfo> Nodes { get; } = [];

    /// <summary>
    /// Flag if connection attempts should fail, e.g. because the ROS environment is not sourced
    /// </summary>
    public bool FailConnect { get; set; }

    public FakeRos2Client? Current => Clients.LastOrDefault();

    public IRos2Client CreateClient()
    {
        var client = new FakeRos2Client(this);
        Clients.Add(client);
        return client;
    }

    /// <summary>
    /// Adds or removes nodes and notifies the connected client
    /// </summary>
    public void SetNodes(params string[] fullyQualifiedNames)
    {
        Nodes.Clear();
        Nodes.AddRange(fullyQualifiedNames.Select(TestRos2GraphCache.Node));
        Current?.RaiseGraphChanged();
    }
}

internal sealed class FakeRos2Client(FakeRos2Network network) : IRos2Client
{
    public bool Connected { get; private set; }

    public bool Disposed { get; private set; }

    public List<FakePublisher> Publishers { get; } = [];

    public List<FakeSubscription> Subscriptions { get; } = [];

    public string FullyQualifiedName { get; private set; } = string.Empty;

    public int DomainId => 42;

    public event EventHandler? GraphChanged;

    public Task ConnectAsync(string nodeName, string @namespace, CancellationToken cancellationToken)
    {
        if (network.FailConnect)
        {
            throw new DllNotFoundException("Unable to load shared library 'rcl'");
        }

        FullyQualifiedName = Ros2Names.GetFullyQualifiedName(@namespace, nodeName);
        Connected = true;
        return Task.CompletedTask;
    }

    public IReadOnlyList<Ros2NodeInfo> GetNodes() => [.. network.Nodes];

    public IRos2Publisher CreatePublisher(string topicName, Type rosMessageType, Ros2QosSettings qos)
    {
        var publisher = new FakePublisher(topicName, rosMessageType, qos);
        Publishers.Add(publisher);
        return publisher;
    }

    public IDisposable CreateSubscription(string topicName, Type rosMessageType, Ros2QosSettings qos, Action<object> onMessage)
    {
        var subscription = new FakeSubscription(topicName, rosMessageType, qos, onMessage);
        Subscriptions.Add(subscription);
        return subscription;
    }

    public void RaiseGraphChanged() => GraphChanged?.Invoke(this, EventArgs.Empty);

    public ValueTask DisposeAsync()
    {
        Disposed = true;
        Connected = false;
        return ValueTask.CompletedTask;
    }
}

internal sealed class FakePublisher(string topicName, Type rosMessageType, Ros2QosSettings qos) : IRos2Publisher
{
    public string TopicName { get; } = topicName;

    public Type RosMessageType { get; } = rosMessageType;

    public Ros2QosSettings Qos { get; } = qos;

    public List<object> Published { get; } = [];

    public bool Disposed { get; private set; }

    public Task PublishAsync(object rosMessage, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(Disposed, this);
        Published.Add(rosMessage);
        return Task.CompletedTask;
    }

    public void Dispose() => Disposed = true;
}

internal sealed class FakeSubscription(string topicName, Type rosMessageType, Ros2QosSettings qos, Action<object> onMessage) : IDisposable
{
    public string TopicName { get; } = topicName;

    public Type RosMessageType { get; } = rosMessageType;

    public Ros2QosSettings Qos { get; } = qos;

    public bool Disposed { get; private set; }

    /// <summary>
    /// Simulates a message received from the ROS network
    /// </summary>
    public void Receive(object rosMessage) => onMessage(rosMessage);

    public void Dispose() => Disposed = true;
}
