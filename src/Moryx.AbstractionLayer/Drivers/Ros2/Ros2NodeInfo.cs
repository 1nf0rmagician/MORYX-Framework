// Copyright (c) 2026 Phoenix Contact GmbH & Co. KG
// Licensed under the Apache License, Version 2.0

#nullable enable
using System.Diagnostics;

namespace Moryx.AbstractionLayer.Drivers.Ros2;

/// <summary>
/// Information about a node discovered in the ROS graph
/// </summary>
/// <param name="Name">Name of the node without namespace, e.g. 'talker'</param>
/// <param name="Namespace">Namespace of the node, e.g. '/' or '/robot'</param>
/// <param name="FullyQualifiedName">Fully qualified name of the node, e.g. '/robot/talker'</param>
/// <param name="Publishers">Topics the node publishes</param>
/// <param name="Subscribers">Topics the node subscribed</param>
[DebuggerDisplay("{FullyQualifiedName}")]
public record Ros2NodeInfo(
    string Name,
    string Namespace,
    string FullyQualifiedName,
    IReadOnlyList<Ros2TopicEndpointInfo> Publishers,
    IReadOnlyList<Ros2TopicEndpointInfo> Subscribers);
