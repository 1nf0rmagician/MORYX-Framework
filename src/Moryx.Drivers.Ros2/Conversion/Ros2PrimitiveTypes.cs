// Copyright (c) 2026 Phoenix Contact GmbH & Co. KG
// Licensed under the Apache License, Version 2.0

using System.Globalization;
using System.Reflection;

namespace Moryx.Drivers.Ros2.Conversion;

/// <summary>
/// Maps .NET primitives to the std_msgs messages with a single 'data' field
/// </summary>
internal static class Ros2PrimitiveTypes
{
    private const string DataPropertyName = "Data";

    /// <summary>
    /// Type codes, which can be mapped to a std_msgs message
    /// </summary>
    public static IReadOnlyList<TypeCode> SupportedTypeCodes { get; } =
    [
        TypeCode.Boolean, TypeCode.Char, TypeCode.SByte, TypeCode.Byte,
        TypeCode.Int16, TypeCode.UInt16, TypeCode.Int32, TypeCode.UInt32,
        TypeCode.Int64, TypeCode.UInt64, TypeCode.Single, TypeCode.Double,
        TypeCode.String
    ];

    /// <summary>
    /// Gets the name of the std_msgs message type for the given type code
    /// </summary>
    /// <exception cref="NotSupportedException">The type code can not be mapped</exception>
    public static string GetRosMessageType(TypeCode typeCode)
    {
        return typeCode switch
        {
            TypeCode.Boolean => "std_msgs/msg/Bool",
            TypeCode.Char => "std_msgs/msg/Char",
            TypeCode.SByte => "std_msgs/msg/Int8",
            TypeCode.Byte => "std_msgs/msg/UInt8",
            TypeCode.Int16 => "std_msgs/msg/Int16",
            TypeCode.UInt16 => "std_msgs/msg/UInt16",
            TypeCode.Int32 => "std_msgs/msg/Int32",
            TypeCode.UInt32 => "std_msgs/msg/UInt32",
            TypeCode.Int64 => "std_msgs/msg/Int64",
            TypeCode.UInt64 => "std_msgs/msg/UInt64",
            TypeCode.Single => "std_msgs/msg/Float32",
            TypeCode.Double => "std_msgs/msg/Float64",
            TypeCode.String => "std_msgs/msg/String",
            _ => throw new NotSupportedException($"The TypeCode '{typeCode}' can not be mapped to a ROS message type.")
        };
    }

    /// <summary>
    /// Gets the .NET type for the given type code
    /// </summary>
    public static Type GetType(TypeCode typeCode)
    {
        return typeCode switch
        {
            TypeCode.Boolean => typeof(bool),
            TypeCode.Char => typeof(char),
            TypeCode.SByte => typeof(sbyte),
            TypeCode.Byte => typeof(byte),
            TypeCode.Int16 => typeof(short),
            TypeCode.UInt16 => typeof(ushort),
            TypeCode.Int32 => typeof(int),
            TypeCode.UInt32 => typeof(uint),
            TypeCode.Int64 => typeof(long),
            TypeCode.UInt64 => typeof(ulong),
            TypeCode.Single => typeof(float),
            TypeCode.Double => typeof(double),
            TypeCode.String => typeof(string),
            _ => throw new NotSupportedException($"The TypeCode '{typeCode}' can not be mapped to a ROS message type.")
        };
    }

    /// <summary>
    /// Creates a ROS message of the given type and writes the value into its 'data' field
    /// </summary>
    public static object ToRos(IConvertible value, Type rosMessageType)
    {
        var dataProperty = GetDataProperty(rosMessageType);
        var rosMessage = Activator.CreateInstance(rosMessageType)!;
        dataProperty.SetValue(rosMessage, Convert.ChangeType(value, dataProperty.PropertyType, CultureInfo.InvariantCulture));
        return rosMessage;
    }

    /// <summary>
    /// Reads the 'data' field of the ROS message and converts it to the target type
    /// </summary>
    public static IConvertible FromRos(object rosMessage, Type targetType)
    {
        var dataProperty = GetDataProperty(rosMessage.GetType());
        var value = dataProperty.GetValue(rosMessage);
        if (value is null && targetType == typeof(string))
        {
            return string.Empty;
        }

        return (IConvertible)Convert.ChangeType(value, targetType, CultureInfo.InvariantCulture)!;
    }

    private static PropertyInfo GetDataProperty(Type rosMessageType)
    {
        return rosMessageType.GetProperty(DataPropertyName, BindingFlags.Public | BindingFlags.Instance)
               ?? throw new NotSupportedException($"ROS message type {rosMessageType.Name} has no '{DataPropertyName}' field.");
    }
}
