// Copyright (c) 2026 Phoenix Contact GmbH & Co. KG
// Licensed under the Apache License, Version 2.0

using Moryx.AbstractionLayer.Drivers.Ros2;

namespace Moryx.Drivers.Ros2.Tests;

[TestFixture]
public class TestRos2GraphCache
{
    private Ros2GraphCache _cache = null!;

    [SetUp]
    public void Setup()
    {
        _cache = new Ros2GraphCache();
    }

    [Test(Description = "The first update reports all nodes as appeared")]
    public void Update_EmptyCache_AllNodesAppeared()
    {
        // Act
        var update = _cache.Update([Node("/talker"), Node("/listener")]);

        // Assert
        Assert.That(update.Appeared.Select(n => n.FullyQualifiedName), Is.EquivalentTo(new[] { "/talker", "/listener" }));
        Assert.That(update.Disappeared, Is.Empty);
        Assert.That(_cache.Nodes.Select(n => n.FullyQualifiedName), Is.EqualTo(new[] { "/listener", "/talker" }), "Nodes are sorted by name");
    }

    [Test(Description = "Updates only report the difference to the previous nodes")]
    public void Update_ChangedNodes_ReportsDifference()
    {
        // Arrange
        _cache.Update([Node("/talker"), Node("/listener")]);

        // Act
        var update = _cache.Update([Node("/talker"), Node("/robot/arm")]);

        // Assert
        Assert.That(update.Appeared.Select(n => n.FullyQualifiedName), Is.EqualTo(new[] { "/robot/arm" }));
        Assert.That(update.Disappeared.Select(n => n.FullyQualifiedName), Is.EqualTo(new[] { "/listener" }));
        Assert.That(_cache.Contains("/robot/arm"), Is.True);
        Assert.That(_cache.Contains("/listener"), Is.False);
    }

    [Test(Description = "Several nodes with the same name are cached once")]
    public void Update_DuplicateNodes_CachedOnce()
    {
        // Act
        var update = _cache.Update([Node("/talker"), Node("/talker")]);

        // Assert
        Assert.That(update.Appeared, Has.Count.EqualTo(1));
        Assert.That(_cache.Nodes, Has.Count.EqualTo(1));
    }

    [Test(Description = "Clearing the cache reports all nodes as disappeared")]
    public void Clear_FilledCache_AllNodesDisappeared()
    {
        // Arrange
        _cache.Update([Node("/talker"), Node("/listener")]);

        // Act
        var update = _cache.Clear();

        // Assert
        Assert.That(update.Disappeared, Has.Count.EqualTo(2));
        Assert.That(_cache.Nodes, Is.Empty);
    }

    internal static Ros2NodeInfo Node(string fullyQualifiedName)
    {
        var separator = fullyQualifiedName.LastIndexOf('/');
        var @namespace = separator == 0 ? "/" : fullyQualifiedName[..separator];
        return new Ros2NodeInfo(fullyQualifiedName[(separator + 1)..], @namespace, fullyQualifiedName, [], []);
    }
}
