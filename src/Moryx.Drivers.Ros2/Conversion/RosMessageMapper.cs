// Copyright (c) 2026 Phoenix Contact GmbH & Co. KG
// Licensed under the Apache License, Version 2.0

using System.Text.Json;
using System.Text.Json.Serialization;

namespace Moryx.Drivers.Ros2.Conversion;

/// <summary>
/// Maps between ROS messages and client library independent message objects.
/// Properties are mapped by name (case-insensitive), including nested messages and arrays.
/// Properties missing on the source keep the default value of the target.
/// </summary>
internal static class RosMessageMapper
{
    private static readonly JsonSerializerOptions _options = new()
    {
        PropertyNameCaseInsensitive = true,
        // ROS messages frequently carry NaN or infinity, e.g. ranges of sensor_msgs/msg/LaserScan
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
        // Keep the defaults of the target for unset values to not write null into ROS messages
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>
    /// Maps the payload onto a new instance of the ROS message type
    /// </summary>
    public static object ToRos(object payload, Type rosMessageType)
        => Map(payload, rosMessageType);

    /// <summary>
    /// Maps a received ROS message onto a new instance of the target type
    /// </summary>
    public static object FromRos(object rosMessage, Type targetType)
        => Map(rosMessage, targetType);

    private static object Map(object source, Type targetType)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(targetType);

        if (targetType.IsInstanceOfType(source))
        {
            return source;
        }

        var element = JsonSerializer.SerializeToElement(source, source.GetType(), _options);
        return element.Deserialize(targetType, _options)
               ?? throw new InvalidOperationException($"Mapping {source.GetType().Name} to {targetType.Name} returned null");
    }
}
