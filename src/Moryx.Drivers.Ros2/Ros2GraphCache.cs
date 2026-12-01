// Copyright (c) 2026 Phoenix Contact GmbH & Co. KG
// Licensed under the Apache License, Version 2.0

using Moryx.AbstractionLayer.Drivers.Ros2;

namespace Moryx.Drivers.Ros2;

/// <summary>
/// Nodes, which appeared or disappeared with an update of the <see cref="Ros2GraphCache"/>
/// </summary>
internal record Ros2GraphUpdate(IReadOnlyList<Ros2NodeInfo> Appeared, IReadOnlyList<Ros2NodeInfo> Disappeared);

/// <summary>
/// Thread-safe cache of the nodes in the ROS graph
/// </summary>
internal class Ros2GraphCache
{
    private volatile IReadOnlyDictionary<string, Ros2NodeInfo> _nodes = new Dictionary<string, Ros2NodeInfo>();

    /// <summary>
    /// All cached nodes ordered by their fully qualified name
    /// </summary>
    public IReadOnlyList<Ros2NodeInfo> Nodes => [.. _nodes.Values.OrderBy(n => n.FullyQualifiedName, StringComparer.Ordinal)];

    /// <summary>
    /// Checks if a node with the given fully qualified name is cached
    /// </summary>
    public bool Contains(string fullyQualifiedName) => _nodes.ContainsKey(fullyQualifiedName);

    /// <summary>
    /// Replaces the cached nodes and returns the difference to the previous nodes
    /// </summary>
    public Ros2GraphUpdate Update(IEnumerable<Ros2NodeInfo> nodes)
    {
        var previous = _nodes;
        // ROS allows several nodes with the same name, the first one wins
        var current = nodes
            .GroupBy(n => n.FullyQualifiedName, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        _nodes = current;

        var appeared = current.Values.Where(n => !previous.ContainsKey(n.FullyQualifiedName)).ToList();
        var disappeared = previous.Values.Where(n => !current.ContainsKey(n.FullyQualifiedName)).ToList();
        return new Ros2GraphUpdate(appeared, disappeared);
    }

    /// <summary>
    /// Removes all nodes from the cache
    /// </summary>
    public Ros2GraphUpdate Clear() => Update([]);
}
