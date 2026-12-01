// Copyright (c) 2026 Phoenix Contact GmbH & Co. KG
// Licensed under the Apache License, Version 2.0

#nullable enable
using Moryx.AbstractionLayer.Drivers.Message;

namespace Moryx.AbstractionLayer.Drivers.Ros2;

/// <summary>
/// Driver API of a ROS 2 driver. Topics are exposed as <see cref="IMessageChannel"/>s,
/// the ROS graph is exposed as a list of discovered nodes.
/// </summary>
public interface IRos2Driver : IMessageDriver
{
    /// <summary>
    /// Name of the ROS node created by the driver
    /// </summary>
    string NodeName { get; }

    /// <summary>
    /// Fully qualified name of the ROS node created by the driver, e.g. '/moryx/moryx_driver'
    /// </summary>
    string FullyQualifiedName { get; }

    /// <summary>
    /// ROS domain id the driver communicates in
    /// </summary>
    int DomainId { get; }

    /// <summary>
    /// Snapshot of all nodes currently discovered in the ROS graph
    /// </summary>
    IReadOnlyList<Ros2NodeInfo> Nodes { get; }

    /// <summary>
    /// Fully qualified names of the nodes, which are expected to be available in the ROS graph
    /// </summary>
    IReadOnlyList<string> ExpectedNodes { get; }

    /// <summary>
    /// Flag if all <see cref="ExpectedNodes"/> are currently available in the ROS graph
    /// </summary>
    bool AllExpectedNodesAvailable { get; }

    /// <summary>
    /// Checks if a node with the given fully qualified name is currently available in the ROS graph
    /// </summary>
    /// <param name="fullyQualifiedName">Fully qualified name of the node, e.g. '/robot/arm_controller'</param>
    bool IsNodeAvailable(string fullyQualifiedName);

    /// <summary>
    /// Raised when a node appeared in the ROS graph
    /// </summary>
    event EventHandler<Ros2NodeInfo> NodeAppeared;

    /// <summary>
    /// Raised when a node disappeared from the ROS graph
    /// </summary>
    event EventHandler<Ros2NodeInfo> NodeDisappeared;
}
