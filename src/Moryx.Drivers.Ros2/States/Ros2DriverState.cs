// Copyright (c) 2026 Phoenix Contact GmbH & Co. KG
// Licensed under the Apache License, Version 2.0

using Moryx.AbstractionLayer.Drivers;
using Moryx.StateMachines;

namespace Moryx.Drivers.Ros2.States;

/// <summary>
/// Base class of the states of the <see cref="Ros2Driver"/>
/// </summary>
internal abstract class Ros2DriverState(Ros2Driver context, StateBase.StateMap stateMap, StateClassification classification)
    : AsyncDriverState<Ros2Driver>(context, stateMap, classification)
{
    /// <summary>
    /// Flag if the driver created its ROS node and publishers and subscriptions are available
    /// </summary>
    internal virtual bool IsConnected => false;

    /// <summary>
    /// A scheduled connection attempt is due
    /// </summary>
    internal virtual Task RetryConnectAsync() => Task.CompletedTask;

    /// <summary>
    /// The ROS graph or the expected nodes changed
    /// </summary>
    internal virtual Task OnGraphChangedAsync() => Task.CompletedTask;

    /// <summary>
    /// Publishes the message on the given topic
    /// </summary>
    internal virtual Task SendAsync(Ros2Topic topic, object message, CancellationToken cancellationToken)
        => throw new DriverStateException(StateClassification.Running);

    [StateDefinition(typeof(DisconnectedState), IsInitial = true)]
    protected const int StateDisconnected = 10;

    [StateDefinition(typeof(ConnectingState))]
    protected const int StateConnecting = 20;

    [StateDefinition(typeof(WaitingForNodesState))]
    protected const int StateWaitingForNodes = 30;

    [StateDefinition(typeof(RunningState))]
    protected const int StateRunning = 40;
}
