# Build stage
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY src/Focal.Web/Focal.Web.csproj src/Focal.Web/
RUN dotnet restore src/Focal.Web/Focal.Web.csproj

COPY src/Focal.Web/ src/Focal.Web/
RUN dotnet publish src/Focal.Web/Focal.Web.csproj -c Release -o /app/publish /p:UseAppHost=false

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

COPY --from=build /app/publish .

ENV ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080

ENTRYPOINT ["sh", "-c", "dotnet Focal.Web.dll --urls http://0.0.0.0:${PORT:-8080}"]
