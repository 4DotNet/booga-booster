# Dev container image for BoogaBooster. Built by devcontainer.json with the repository root as
# the build context, so global.json can be read here.
#
# The distro is pinned in the tag: the floating `11.0` tag moved from noble to resolute once,
# and features that ship distro packages (docker-in-docker) broke with it.
FROM mcr.microsoft.com/devcontainers/dotnet:11.0-resolute

# The base image ships whichever 11.0 SDK was current when it was published, which can be older
# than the one global.json pins (rollForward never goes to a lower patch). Install exactly the
# pinned SDK next to it, so global.json stays the single source of truth: changing it changes
# this layer's input and the next rebuild picks the new SDK up.
COPY global.json /tmp/global.json
RUN curl -fsSL https://dot.net/v1/dotnet-install.sh -o /tmp/dotnet-install.sh \
    && bash /tmp/dotnet-install.sh --jsonfile /tmp/global.json --install-dir /usr/share/dotnet --no-path \
    && rm /tmp/dotnet-install.sh /tmp/global.json \
    && dotnet --list-sdks
