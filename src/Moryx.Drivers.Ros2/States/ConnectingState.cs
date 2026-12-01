// Copyright (c) 2026 Phoenix Contact GmbH & Co. KG
// Licensed under the Apache License, Version 2.0

using Moryx.AbstractionLayer.Drivers;
using Moryx.StateMachines;

namespace Moryx.Drivers.Ros2.States;

/// <summary>
/// The driver tries to create its ROS node. Failed attempts are retried after a delay.
/// </summary>
internal class ConnectingState(Ros2Driver context, StateBase.StateMap stateMap)
    : Ros2DriverState(context, stateMap, StateClassification.Initializing)
{
    public override Task OnEnterAsync(CancellationToken cancellationToken)
    {
        return TryConnectAsync(cancellationToken);
    }

    internal override Task RetryConnectAsync()
    {
        return TryConnectAsync(CancellationToken.None);
    }

    private async Task TryConnectAsync(CancellationToken cancellationToken)
    {
        if (await Context.TryConnectAsync(cancellationToken))
        {
            await NextStateAsync(Context.AllExpectedNodesAvailable ? StateRunning : StateWaitingForNodes, cancellationToken);
        }
        else
        {
            Context.ScheduleReconnect();
        }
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
