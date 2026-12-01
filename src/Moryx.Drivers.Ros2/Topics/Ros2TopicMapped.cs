// Copyright (c) 2026 Phoenix Contact GmbH & Co. KG
// Licensed under the Apache License, Version 2.0

using System.ComponentModel.DataAnnotations;
using System.Runtime.Serialization;
using Microsoft.Extensions.Logging;
using Moryx.AbstractionLayer.Resources;
using Moryx.Drivers.Ros2.Conversion;
using Moryx.Serialization;
using Moryx.Tools;

namespace Moryx.Drivers.Ros2.Topics;

/// <summary>
/// ROS 2 topic, where ROS messages are mapped by property name to and from a message type of the application.
/// Nested messages and arrays are mapped recursively, properties missing on either side are ignored.
/// </summary>
[ResourceRegistration]
[Display(Name = "ROS 2 Topic (Mapped)", Description = "ROS 2 topic, where ROS messages are mapped by property name to and from a message type of the application")]
public class Ros2TopicMapped : Ros2Topic<object>
{
    private Type? _rosType;

    /// <summary>
    /// Name of the ROS message type, e.g. 'geometry_msgs/msg/Twist'
    /// </summary>
    [DataMember, EntrySerialize, Ros2MessageTypes]
    [Display(Name = "ROS message type", Description = "ROS message type of the topic, e.g. 'geometry_msgs/msg/Twist'")]
    public string? RosMessageType
    {
        get;
        set
        {
            if (value == field)
            {
                return;
            }

            field = value;
            _rosType = Ros2MessageTypeRegistry.Resolve(value);
            if (_rosType is null && !string.IsNullOrEmpty(value))
            {
                Logger?.LogWarning("ROS message type {rosMessageType} is not supported.", value);
            }

            OnTopicConfigurationChanged();
        }
    }

    /// <summary>
    /// Name of the message type of the application, which is mapped to and from the ROS message
    /// </summary>
    [DataMember, EntrySerialize]
    [Display(Name = "Message name", Description = "Name of the message type of the application, which is mapped to and from the ROS message")]
    public string? MessageName
    {
        get => MessageType?.Name;
        set
        {
            var types = ReflectionTool.GetPublicClasses<object>(t => t.Name == value);
            MessageType = types.Length == 1 ? types[0] : Type.GetType(value ?? string.Empty);
        }
    }

    /// <inheritdoc />
    internal override string? RosMessageTypeName => RosMessageType;

    /// <inheritdoc />
    internal override Type? RosType => _rosType;

    /// <inheritdoc />
    internal override object ToRosMessage(object payload, Type rosType)
        => RosMessageMapper.ToRos(payload, rosType);

    /// <inheritdoc />
    internal override object FromRosMessage(object rosMessage, Type messageType)
        => RosMessageMapper.FromRos(rosMessage, messageType);
}
