// Copyright (c) 2026 Phoenix Contact GmbH & Co. KG
// Licensed under the Apache License, Version 2.0

using System.Text.RegularExpressions;

namespace Moryx.Drivers.Ros2;

/// <summary>
/// Helper for ROS 2 node and topic names
/// </summary>
internal static partial class Ros2Names
{
    /// <summary>
    /// Valid ROS 2 topic names: absolute ('/a/b'), relative ('a/b') or private ('~/a') names
    /// consisting of tokens of alphanumerics and underscores, which must not start with a digit.
    /// </summary>
    [GeneratedRegex(@"^(~/|/)?[A-Za-z_][A-Za-z0-9_]*(/[A-Za-z_][A-Za-z0-9_]*)*$")]
    private static partial Regex TopicNameRegex();

    /// <summary>
    /// Valid ROS 2 node names
    /// </summary>
    [GeneratedRegex(@"^[A-Za-z_][A-Za-z0-9_]*$")]
    private static partial Regex NodeNameRegex();

    /// <summary>
    /// Valid ROS 2 namespaces
    /// </summary>
    [GeneratedRegex(@"^/([A-Za-z_][A-Za-z0-9_]*(/[A-Za-z_][A-Za-z0-9_]*)*)?$")]
    private static partial Regex NamespaceRegex();

    /// <summary>
    /// Checks if the given name is a valid ROS 2 topic name
    /// </summary>
    public static bool IsValidTopicName(string? topicName)
        => topicName is not null && TopicNameRegex().IsMatch(topicName);

    /// <summary>
    /// Checks if the given name is a valid ROS 2 node name
    /// </summary>
    public static bool IsValidNodeName(string? nodeName)
        => nodeName is not null && NodeNameRegex().IsMatch(nodeName);

    /// <summary>
    /// Checks if the given namespace is a valid ROS 2 namespace
    /// </summary>
    public static bool IsValidNamespace(string? @namespace)
        => @namespace is not null && NamespaceRegex().IsMatch(@namespace);

    /// <summary>
    /// Normalizes a namespace to the form '/' or '/a/b'
    /// </summary>
    public static string NormalizeNamespace(string? @namespace)
    {
        if (string.IsNullOrWhiteSpace(@namespace))
        {
            return "/";
        }

        var trimmed = @namespace.Trim().Trim('/');
        return "/" + trimmed;
    }

    /// <summary>
    /// Combines namespace and node name to the fully qualified node name
    /// </summary>
    public static string GetFullyQualifiedName(string? @namespace, string name)
    {
        var normalized = NormalizeNamespace(@namespace);
        return normalized == "/" ? "/" + name : normalized + "/" + name;
    }

    /// <summary>
    /// Resolves a topic name relative to the namespace and name of a node
    /// </summary>
    public static string ResolveTopicName(string topicName, string? nodeNamespace, string nodeName)
    {
        if (topicName.StartsWith('/'))
        {
            return topicName;
        }

        if (topicName.StartsWith("~/"))
        {
            return GetFullyQualifiedName(nodeNamespace, nodeName) + topicName[1..];
        }

        var normalized = NormalizeNamespace(nodeNamespace);
        return normalized == "/" ? "/" + topicName : normalized + "/" + topicName;
    }
}
