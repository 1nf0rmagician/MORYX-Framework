// Copyright (c) 2026 Phoenix Contact GmbH & Co. KG
// Licensed under the Apache License, Version 2.0

using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Runtime.Serialization;
using Microsoft.Extensions.Logging;
using Moryx.AbstractionLayer.Resources;
using Moryx.Drivers.Ros2.Conversion;
using Moryx.Serialization;

namespace Moryx.Drivers.Ros2.Topics;

/// <summary>
/// ROS 2 topic, where primitive values are published and received using the std_msgs
/// message types with a single 'data' field, e.g. <see cref="int"/> as 'std_msgs/msg/Int32'
/// </summary>
[ResourceRegistration]
[Display(Name = "ROS 2 Topic (Primitive)", Description = "ROS 2 topic, where primitive values are published and received as std_msgs messages, e.g. int as 'std_msgs/msg/Int32'")]
public class Ros2TopicPrimitive : Ros2Topic<IConvertible>
{
    private Type? _rosType;

    /// <summary>
    /// This enum is used to have a dropdown menu on the client ui including all supported primitive types
    /// </summary>
    [DataMember, EntrySerialize]
    [DisplayName("MessageName")]
    [DeniedValues(TypeCode.DateTime, TypeCode.DBNull, TypeCode.Decimal, TypeCode.Empty, TypeCode.Object)]
    public TypeCode MessageNameEnum
    {
        get => MessageType is null ? TypeCode.Empty : Type.GetTypeCode(MessageType);
        set
        {
            if (!Ros2PrimitiveTypes.SupportedTypeCodes.Contains(value))
            {
                if (value != TypeCode.Empty)
                {
                    Logger?.LogWarning("The TypeCode {typeCode} is not supported.", value);
                }

                MessageType = null;
                _rosType = null;
            }
            else
            {
                MessageType = Ros2PrimitiveTypes.GetType(value);
                _rosType = Ros2MessageTypeRegistry.Resolve(Ros2PrimitiveTypes.GetRosMessageType(value));
            }

            OnTopicConfigurationChanged();
        }
    }

    /// <summary>
    /// Name of the ROS message type derived from <see cref="MessageNameEnum"/>, e.g. 'std_msgs/msg/Int32'
    /// </summary>
    [EntrySerialize]
    [Display(Name = "ROS message type", Description = "ROS message type derived from the selected primitive type")]
    public string? RosMessageType => MessageType is null
        ? null
        : Ros2PrimitiveTypes.GetRosMessageType(Type.GetTypeCode(MessageType));

    /// <inheritdoc />
    internal override string? RosMessageTypeName => RosMessageType;

    /// <inheritdoc />
    internal override Type? RosType => _rosType;

    /// <inheritdoc />
    internal override object ToRosMessage(IConvertible payload, Type rosType)
        => Ros2PrimitiveTypes.ToRos(payload, rosType);

    /// <inheritdoc />
    internal override IConvertible FromRosMessage(object rosMessage, Type messageType)
        => Ros2PrimitiveTypes.FromRos(rosMessage, messageType);
}
