// Copyright (c) 2026 Phoenix Contact GmbH & Co. KG
// Licensed under the Apache License, Version 2.0

using Moryx.AbstractionLayer.Drivers.Ros2;

namespace Moryx.Drivers.Ros2.Client;

/// <summary>
/// Abstraction of the ROS 2 client library used by the <see cref="Ros2Driver"/>.
/// An instance represents a single ROS node and is used for one connection only.
/// </summary>
internal interface IRos2Client : IAsyncDisposable
{
    /// <summary>
    /// Fully qualified name of the created node
    /// </summary>
    string FullyQualifiedName { get; }

    /// <summary>
    /// Domain id of the created node
    /// </summary>
    int DomainId { get; }

    /// <summary>
    /// Raised when the ROS graph changed. May be raised on a thread of the client library.
    /// </summary>
    event EventHandler GraphChanged;

    /// <summary>
    /// Initializes the client library and creates the ROS node
    /// </summary>
    Task ConnectAsync(string nodeName, string @namespace, CancellationToken cancellationToken);

    /// <summary>
    /// Snapshot of the nodes currently available in the ROS graph
    /// </summary>
    IReadOnlyList<Ros2NodeInfo> GetNodes();

    /// <summary>
    /// Creates a publisher for the given topic
    /// </summary>
    /// <param name="topicName">Name of the topic</param>
    /// <param name="rosMessageType">Generated ROS message type of the topic</param>
    /// <param name="qos">QoS settings of the publisher</param>
    IRos2Publisher CreatePublisher(string topicName, Type rosMessageType, Ros2QosSettings qos);

    /// <summary>
    /// Creates a subscription for the given topic
    /// </summary>
    /// <param name="topicName">Name of the topic</param>
    /// <param name="rosMessageType">Generated ROS message type of the topic</param>
    /// <param name="qos">QoS settings of the subscription</param>
    /// <param name="onMessage">Callback for received messages. May be called on a thread of the client library.</param>
    /// <returns>Handle to dispose the subscription</returns>
    IDisposable CreateSubscription(string topicName, Type rosMessageType, Ros2QosSettings qos, Action<object> onMessage);
}

/// <summary>
/// Publisher of a single topic
/// </summary>
internal interface IRos2Publisher : IDisposable
{
    /// <summary>
    /// Publishes the given ROS message
    /// </summary>
    Task PublishAsync(object rosMessage, CancellationToken cancellationToken);
}
