# Build stage (.NET 10 SDK)
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore dependencies first for faster rebuilds
COPY RupeeGuide.csproj ./
RUN dotnet restore

# Copy source (excluding bin/obj/global.json via .dockerignore) and publish
COPY . ./
RUN dotnet publish RupeeGuide.csproj -c Release -o /app/publish --no-restore

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

ENV ASPNETCORE_ENVIRONMENT=Production
ENV PORT=8080
EXPOSE 8080

# Bind to the PORT assigned by Render / Railway / Fly.io
CMD ["sh", "-c", "exec dotnet RupeeGuide.dll --urls http://0.0.0.0:${PORT:-8080}"]
