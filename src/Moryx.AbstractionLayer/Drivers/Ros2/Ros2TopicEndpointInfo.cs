// Copyright (c) 2026 Phoenix Contact GmbH & Co. KG
// Licensed under the Apache License, Version 2.0

#nullable enable
using System.Diagnostics;

namespace Moryx.AbstractionLayer.Drivers.Ros2;

/// <summary>
/// A publisher or subscriber of a node in the ROS graph
/// </summary>
/// <param name="TopicName">Fully qualified name of the topic, e.g. '/chatter'</param>
/// <param name="MessageType">ROS message type of the topic, e.g. 'std_msgs/msg/String'</param>
[DebuggerDisplay("{TopicName} [{MessageType}]")]
public record Ros2TopicEndpointInfo(string TopicName, string MessageType);
