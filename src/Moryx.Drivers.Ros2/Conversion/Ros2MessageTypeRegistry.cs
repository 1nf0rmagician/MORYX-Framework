// Copyright (c) 2026 Phoenix Contact GmbH & Co. KG
// Licensed under the Apache License, Version 2.0

using System.Reflection;
using Rosidl.Runtime;

namespace Moryx.Drivers.Ros2.Conversion;

/// <summary>
/// Registry of the ROS message types generated into this assembly,
/// identified by their ROS type name, e.g. 'std_msgs/msg/String'
/// </summary>
internal static class Ros2MessageTypeRegistry
{
    private static readonly Lazy<IReadOnlyDictionary<string, Type>> _types = new(LoadTypes);

    /// <summary>
    /// Sorted names of all available ROS message types
    /// </summary>
    public static IReadOnlyList<string> Names => [.. _types.Value.Keys.Order(StringComparer.Ordinal)];

    /// <summary>
    /// Resolves the generated message type for the given ROS type name
    /// </summary>
    /// <returns>The message type or null, if no message type with the name is available</returns>
    public static Type? Resolve(string? rosMessageType)
    {
        if (string.IsNullOrEmpty(rosMessageType))
        {
            return null;
        }

        return _types.Value.TryGetValue(rosMessageType, out var type) ? type : null;
    }

    private static IReadOnlyDictionary<string, Type> LoadTypes()
    {
        return typeof(Ros2MessageTypeRegistry).Assembly.GetTypes()
            .Where(t => t.IsClass && !t.IsAbstract && typeof(IMessage).IsAssignableFrom(t))
            .Select(t => (Type: t, Attribute: t.GetCustomAttribute<TypeSupportAttribute>()))
            .Where(t => t.Attribute is not null)
            .ToDictionary(t => t.Attribute!.Name, t => t.Type, StringComparer.Ordinal);
    }
}
