# Multi-stage build for the SocialPlus Web API.
# Build from the repository root:
#   docker build -f SocialPluse.Web/Dockerfile -t socialplus-api .

# Runtime image
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
USER $APP_UID
WORKDIR /app
EXPOSE 8080


# Build image
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["SocialPluse.Web/SocialPluse.Web.csproj", "SocialPluse.Web/"]
COPY ["SocialPluse.Persistence/SocialPluse.Persistence.csproj", "SocialPluse.Persistence/"]
COPY ["SocialPluse.Domain/SocialPluse.Domain.csproj", "SocialPluse.Domain/"]
COPY ["SocialPluse.Services.Abstraction/SocialPluse.Services.Abstraction.csproj", "SocialPluse.Services.Abstraction/"]
COPY ["SocialPluse.Shared/SocialPluse.Shared.csproj", "SocialPluse.Shared/"]
COPY ["SocialPluse.Services/SocialPluse.Services.csproj", "SocialPluse.Services/"]
RUN dotnet restore "./SocialPluse.Web/SocialPluse.Web.csproj"
COPY . .
WORKDIR "/src/SocialPluse.Web"
RUN dotnet build "./SocialPluse.Web.csproj" -c $BUILD_CONFIGURATION -o /app/build

# Publish stage
FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./SocialPluse.Web.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false


# Final image
FROM base AS final
# Create a writable uploads directory for LocalMediaService, then drop back to the non-root user.
USER root
WORKDIR /app
COPY --from=publish /app/publish .
RUN mkdir -p /app/uploads && chown -R $APP_UID /app/uploads
USER $APP_UID
ENTRYPOINT ["dotnet", "SocialPluse.Web.dll"]
