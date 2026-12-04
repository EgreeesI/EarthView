# syntax=docker/dockerfile:1
# EarthView (Avalonia) pre Linux v Dockeri.
# Build z koreňa repozitára (potrebuje src/ so zdieľaným kódom a data/ s textúrami z build.ps1):
#   docker build -f Avalonia/docker/Dockerfile -t earthview .

# ---------- 1) preklad ----------
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY src/EarthView/Core ./src/EarthView/Core
COPY src/EarthView/Rendering ./src/EarthView/Rendering
COPY src/EarthView/Services/Log.cs ./src/EarthView/Services/Log.cs
COPY src/EarthView/Assets ./src/EarthView/Assets
COPY Avalonia/EarthView.Avalonia ./Avalonia/EarthView.Avalonia
RUN dotnet publish Avalonia/EarthView.Avalonia/EarthView.Avalonia.csproj -c Release -r linux-x64 \
        --self-contained true -p:DebugType=none -o /out

# ---------- 2) spúšťací obraz ----------
FROM ubuntu:24.04
ARG DEBIAN_FRONTEND=noninteractive
RUN apt-get update && apt-get install -y --no-install-recommends \
        ca-certificates tzdata libicu74 libfontconfig1 fonts-dejavu-core \
        libx11-6 libx11-xcb1 libxext6 libxrandr2 libxi6 libxcursor1 libice6 libsm6 \
        libgl1 libglx-mesa0 libgl1-mesa-dri libegl1 \
        xvfb x11vnc novnc websockify openbox \
    && rm -rf /var/lib/apt/lists/*

COPY --from=build /out /opt/earthview
COPY data /opt/earthview/data
COPY Avalonia/docker/entrypoint.sh /usr/local/bin/earthview-entrypoint
COPY Avalonia/docker/novnc-index.html /usr/share/novnc/index.html
RUN chmod +x /usr/local/bin/earthview-entrypoint /opt/earthview/EarthView \
    && useradd --create-home --shell /bin/bash earthview

USER earthview
WORKDIR /home/earthview
# softvérové OpenGL (Mesa llvmpipe) – kontajner nemá prístup ku grafickej karte
ENV LIBGL_ALWAYS_SOFTWARE=1 \
    TZ=Europe/Bratislava \
    EARTHVIEW_MODE=browser \
    SCREEN_WIDTH=1600 \
    SCREEN_HEIGHT=900
EXPOSE 6080
VOLUME ["/home/earthview"]
ENTRYPOINT ["earthview-entrypoint"]
