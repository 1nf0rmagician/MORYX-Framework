// Copyright (c) 2026 Phoenix Contact GmbH & Co. KG
// Licensed under the Apache License, Version 2.0

using Moryx.Container;
using Moryx.Serialization;

namespace Moryx.Drivers.Ros2.Conversion;

/// <summary>
/// Provides the names of all ROS message types supported by the driver as possible values
/// </summary>
internal class Ros2MessageTypesAttribute : PossibleValuesAttribute
{
    /// <inheritdoc />
    public override bool OverridesConversion => false;

    /// <inheritdoc />
    public override bool UpdateFromPredecessor => false;

    /// <inheritdoc />
    public override IEnumerable<string> GetValues(IContainer container, IServiceProvider serviceProvider)
    {
        return Ros2MessageTypeRegistry.Names;
    }
}
