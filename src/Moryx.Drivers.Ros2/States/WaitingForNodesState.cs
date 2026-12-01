// Copyright (c) 2026 Phoenix Contact GmbH & Co. KG
// Licensed under the Apache License, Version 2.0

using Moryx.AbstractionLayer.Drivers;
using Moryx.StateMachines;

namespace Moryx.Drivers.Ros2.States;

/// <summary>
/// The ROS node of the driver was created, but not all expected nodes are available.
/// Topics can already be used.
/// </summary>
internal class WaitingForNodesState(Ros2Driver context, StateBase.StateMap stateMap)
    : Ros2DriverState(context, stateMap, StateClassification.Initializing)
{
    internal override bool IsConnected => true;

    internal override Task OnGraphChangedAsync()
    {
        return Context.AllExpectedNodesAvailable
            ? NextStateAsync(StateRunning)
            : Task.CompletedTask;
    }

    internal override Task SendAsync(Ros2Topic topic, object message, CancellationToken cancellationToken)
    {
        return Context.PublishAsync(topic, message, cancellationToken);
    }

    public override Task ConnectAsync(CancellationToken cancellationToken = default)
    {
        return Task.CompletedTask;
    }

    public override Task DisconnectAsync(CancellationToken cancellationToken = default)
    {
        return NextStateAsync(StateDisconnected, cancellationToken);
    }
}
