// Copyright (c) 2026 Phoenix Contact GmbH & Co. KG
// Licensed under the Apache License, Version 2.0

using Moryx.AbstractionLayer.Drivers.Ros2;
using Rcl.Graph;

namespace Moryx.Drivers.Ros2.Client;

/// <summary>
/// Maps the rclnet graph types to the client library independent DTOs
/// </summary>
internal static class RosGraphMapper
{
    public static Ros2NodeInfo ToNodeInfo(RosNode node)
    {
        // rclnet's NodeName.FullyQualifiedName concatenates namespace and name without separator
        var fullyQualifiedName = Ros2Names.GetFullyQualifiedName(node.Name.Namespace, node.Name.Name);
        return new Ros2NodeInfo(
            node.Name.Name,
            Ros2Names.NormalizeNamespace(node.Name.Namespace),
            fullyQualifiedName,
            ToEndpoints(node.Publishers),
            ToEndpoints(node.Subscribers));
    }

    private static IReadOnlyList<Ros2TopicEndpointInfo> ToEndpoints(IEnumerable<RosTopicEndPoint> endpoints)
    {
        return [.. endpoints
            .Select(e => new Ros2TopicEndpointInfo(e.Topic.Name, e.Type))
            .Distinct()
            .OrderBy(e => e.TopicName, StringComparer.Ordinal)];
    }
}
