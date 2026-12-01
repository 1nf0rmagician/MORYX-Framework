// Copyright (c) 2026 Phoenix Contact GmbH & Co. KG
// Licensed under the Apache License, Version 2.0

using Moryx.AbstractionLayer.Drivers;
using Moryx.StateMachines;

namespace Moryx.Drivers.Ros2.States;

/// <summary>
/// The driver has no ROS node
/// </summary>
internal class DisconnectedState(Ros2Driver context, StateBase.StateMap stateMap)
    : Ros2DriverState(context, stateMap, StateClassification.Offline)
{
    public override Task OnEnterAsync(CancellationToken cancellationToken)
    {
        return Context.ReleaseConnectionAsync();
    }

    public override Task ConnectAsync(CancellationToken cancellationToken = default)
    {
        return NextStateAsync(StateConnecting, cancellationToken);
    }

    public override Task DisconnectAsync(CancellationToken cancellationToken = default)
    {
        return Task.CompletedTask;
    }
}
