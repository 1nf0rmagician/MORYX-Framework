# ROS 2 environment with .NET SDK to run the integration tests of the ROS 2 driver.
# rclnet loads the native ROS libraries into the test process, so the tests must run inside it.
FROM ros:jazzy

# Additional CA certificates (*.crt), e.g. of a TLS inspecting proxy, see docker-compose.yml
COPY --from=certs . /usr/local/share/ca-certificates/extra/

RUN apt-get update \
    && apt-get install -y --no-install-recommends \
       ros-jazzy-demo-nodes-cpp \
       rsync \
       wget \
       ca-certificates \
       libicu74 \
    && rm -rf /var/lib/apt/lists/* \
    && update-ca-certificates \
    && wget -q https://dot.net/v1/dotnet-install.sh -O /tmp/dotnet-install.sh \
    && bash /tmp/dotnet-install.sh --channel 10.0 --install-dir /usr/share/dotnet \
    && ln -s /usr/share/dotnet/dotnet /usr/local/bin/dotnet \
    && rm /tmp/dotnet-install.sh

ENV DOTNET_ROOT=/usr/share/dotnet \
    DOTNET_CLI_TELEMETRY_OPTOUT=1 \
    DOTNET_NOLOGO=1
