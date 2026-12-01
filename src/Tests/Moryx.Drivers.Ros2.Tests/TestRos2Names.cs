// Copyright (c) 2026 Phoenix Contact GmbH & Co. KG
// Licensed under the Apache License, Version 2.0

namespace Moryx.Drivers.Ros2.Tests;

[TestFixture]
public class TestRos2Names
{
    [TestCase(null, "talker", "/talker", Description = "Missing namespace is the root namespace")]
    [TestCase("/", "talker", "/talker", Description = "Root namespace")]
    [TestCase("/robot", "talker", "/robot/talker", Description = "Namespace without trailing slash")]
    [TestCase("/robot/", "talker", "/robot/talker", Description = "Namespace with trailing slash")]
    [TestCase("robot/arm", "controller", "/robot/arm/controller", Description = "Namespace without leading slash")]
    public void GetFullyQualifiedName_CombinesNamespaceAndName(string? @namespace, string name, string expected)
    {
        // Act
        var result = Ros2Names.GetFullyQualifiedName(@namespace, name);

        // Assert
        Assert.That(result, Is.EqualTo(expected));
    }

    [TestCase("/chatter", "/robot", "moryx", "/chatter", Description = "Absolute names are not changed")]
    [TestCase("chatter", "/", "moryx", "/chatter", Description = "Relative name in root namespace")]
    [TestCase("chatter", "/robot", "moryx", "/robot/chatter", Description = "Relative name in namespace")]
    [TestCase("~/status", "/robot", "moryx", "/robot/moryx/status", Description = "Private name")]
    public void ResolveTopicName_ResolvesAgainstNode(string topic, string @namespace, string node, string expected)
    {
        // Act
        var result = Ros2Names.ResolveTopicName(topic, @namespace, node);

        // Assert
        Assert.That(result, Is.EqualTo(expected));
    }

    [TestCase("/chatter", true)]
    [TestCase("chatter", true)]
    [TestCase("~/status", true)]
    [TestCase("/robot/cmd_vel", true)]
    [TestCase("", false)]
    [TestCase(null, false)]
    [TestCase("/robot/", false, Description = "Trailing slash")]
    [TestCase("/1robot", false, Description = "Token starting with a digit")]
    [TestCase("/robot//cmd", false, Description = "Empty token")]
    [TestCase("/robot/cmd vel", false, Description = "Whitespace")]
    [TestCase("/robot/+", false, Description = "Wildcards are not supported")]
    public void IsValidTopicName_ValidatesRosNamingRules(string? topic, bool expected)
    {
        // Act
        var result = Ros2Names.IsValidTopicName(topic);

        // Assert
        Assert.That(result, Is.EqualTo(expected));
    }
}
