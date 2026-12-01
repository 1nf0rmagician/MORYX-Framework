// Copyright (c) 2026 Phoenix Contact GmbH & Co. KG
// Licensed under the Apache License, Version 2.0

using Microsoft.Extensions.Logging.Abstractions;
using Moryx.AbstractionLayer.TestTools;
using Moryx.Logging;
using Moryx.Modules;
using Moryx.TestTools.UnitTest;
using Moryx.Tools;

namespace Moryx.Drivers.Ros2.Tests;

/// <summary>
/// Base class for tests of a <see cref="Ros2Driver"/> using a simulated ROS network
/// </summary>
public abstract class Ros2DriverTestBase
{
    internal Ros2Driver Driver = null!;
    internal FakeRos2Network Network = null!;
    private NotSoParallelOps _parallelOperations = null!;

    [SetUp]
    public async Task SetupDriver()
    {
        ReflectionTool.TestMode = true;

        Network = new FakeRos2Network();
        _parallelOperations = new NotSoParallelOps();
        Driver = new Ros2Driver
        {
            Id = 1,
            Name = "Ros2Driver",
            Logger = new ModuleLogger("Dummy", new NullLoggerFactory()),
            ParallelOperations = _parallelOperations,
            Channels = new ReferenceCollectionMock<Ros2Topic>(),
            ClientFactory = Network.CreateClient,
            ReconnectDelayMs = 10
        };

        await ((IAsyncInitializable)Driver).InitializeAsync();
    }

    [TearDown]
    public async Task TearDownDriver()
    {
        await StopDriverAsync();
        ((IDisposable)Driver).Dispose();
        _parallelOperations.Dispose();
    }

    /// <summary>
    /// Adds the topic as channel to the driver and starts it
    /// </summary>
    internal async Task<TTopic> AddTopicAsync<TTopic>(TTopic topic) where TTopic : Ros2Topic
    {
        topic.Parent = Driver;
        topic.Logger = new ModuleLogger("Dummy", new NullLoggerFactory());
        Driver.Channels.Add(topic);
        await ((IAsyncInitializable)topic).InitializeAsync();
        await ((IAsyncPlugin)topic).StartAsync();
        return topic;
    }

    internal Task StartDriverAsync() => ((IAsyncPlugin)Driver).StartAsync();

    internal Task StopDriverAsync() => ((IAsyncPlugin)Driver).StopAsync();

    /// <summary>
    /// Polls the condition until it is met or the timeout elapsed
    /// </summary>
    internal static async Task WaitUntilAsync(Func<bool> condition, int timeoutMs = 5000)
    {
        using var cts = new CancellationTokenSource(timeoutMs);
        while (!condition())
        {
            await Task.Delay(10, cts.Token);
        }
    }
}
