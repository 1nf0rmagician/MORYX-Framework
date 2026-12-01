// Copyright (c) 2026 Phoenix Contact GmbH & Co. KG
// Licensed under the Apache License, Version 2.0

using System.Diagnostics;
using System.Text;

namespace Moryx.Drivers.Ros2.Tests.IntegrationTests;

/// <summary>
/// A ROS executable, e.g. the talker of demo_nodes_cpp, running as peer of the driver
/// </summary>
internal sealed class RosProcess : IDisposable
{
    private readonly Process _process;
    private readonly StringBuilder _output = new();

    private RosProcess(Process process)
    {
        _process = process;
        _process.OutputDataReceived += OnData;
        _process.ErrorDataReceived += OnData;
        _process.BeginOutputReadLine();
        _process.BeginErrorReadLine();
    }

    /// <summary>
    /// Console output of the process
    /// </summary>
    public string Output
    {
        get
        {
            lock (_output)
            {
                return _output.ToString();
            }
        }
    }

    /// <summary>
    /// Starts an executable of a ROS package of the sourced distribution
    /// </summary>
    /// <param name="package">Package of the executable, e.g. 'demo_nodes_cpp'</param>
    /// <param name="executable">Name of the executable, e.g. 'talker'</param>
    /// <param name="rosArguments">Arguments passed after '--ros-args', e.g. '-r __ns:=/test'</param>
    public static RosProcess Start(string package, string executable, params string[] rosArguments)
    {
        var distro = Environment.GetEnvironmentVariable("ROS_DISTRO");
        var startInfo = new ProcessStartInfo($"/opt/ros/{distro}/lib/{package}/{executable}")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        startInfo.ArgumentList.Add("--ros-args");
        foreach (var argument in rosArguments.SelectMany(a => a.Split(' ')))
        {
            startInfo.ArgumentList.Add(argument);
        }

        // Write log output unbuffered to make it observable by the tests
        startInfo.Environment["RCUTILS_LOGGING_BUFFERED_STREAM"] = "0";
        startInfo.Environment["RCUTILS_LOGGING_USE_STDOUT"] = "1";

        return new RosProcess(Process.Start(startInfo)!);
    }

    private void OnData(object sender, DataReceivedEventArgs e)
    {
        if (e.Data is null)
        {
            return;
        }

        lock (_output)
        {
            _output.AppendLine(e.Data);
        }
    }

    /// <summary>
    /// Shuts the ROS node down gracefully with SIGINT, so it leaves the ROS graph immediately
    /// </summary>
    public void Interrupt()
    {
        if (_process.HasExited)
        {
            return;
        }

        using var kill = Process.Start("kill", ["-INT", _process.Id.ToString(System.Globalization.CultureInfo.InvariantCulture)]);
        kill.WaitForExit();
        _process.WaitForExit(5000);
    }

    public void Dispose()
    {
        Interrupt();
        if (!_process.HasExited)
        {
            _process.Kill(entireProcessTree: true);
        }

        _process.Dispose();
    }
}
