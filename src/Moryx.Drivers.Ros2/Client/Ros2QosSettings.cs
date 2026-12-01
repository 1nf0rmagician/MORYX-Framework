// Copyright (c) 2026 Phoenix Contact GmbH & Co. KG
// Licensed under the Apache License, Version 2.0

namespace Moryx.Drivers.Ros2.Client;

/// <summary>
/// Client library independent QoS settings of a publisher or subscription
/// </summary>
/// <param name="Reliability">Reliability policy</param>
/// <param name="Durability">Durability policy</param>
/// <param name="Depth">Size of the message queue (history policy keep last)</param>
internal record Ros2QosSettings(Ros2Reliability Reliability, Ros2Durability Durability, int Depth);
